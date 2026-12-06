import Foundation
import Observation

/// Estado global de la app: cuenta, emisión pendiente, avisos y operaciones en curso.
/// Cada pantalla guarda sus propios datos; al cambiar de sesión se reconstruye toda la interfaz.
@MainActor @Observable
final class AppModel {
    let repo: DocumentsRepository?
    var profile: Profile?
    var emission: EmissionStatus = .available
    var ready = false
    var message: String?
    /// Cambia cuando termina o cambia la sesión: descarta pantallas con datos de la cuenta anterior.
    var sessionKey = UUID()
    private var running = 0
    var busy: Bool { running > 0 }

    init() {
        guard let origin = AppConfiguration.apiOrigin else { repo = nil; return }
        let sessions = KeychainSessionStore()
        AppConfiguration.resetSessionOnFreshInstall(sessions)
        repo = DocumentsRepository(origin: origin, store: sessions, emissionStore: KeychainEmissionLockStore())
    }

    func start() async {
        guard !ready else { return }
        defer { ready = true }
        guard let repo else { return }
        await repo.setListener { [weak self] event in
            Task { @MainActor in await self?.handle(event) }
        }
        await perform {
            if let restored = try await repo.restore() { self.setProfile(restored) }
        }
        await recoverIfPending()
    }

    private func handle(_ event: RepositoryEvent) async {
        guard let repo else { return }
        switch event {
        case .emission(let status):
            emission = status
        case .sessionEnded(let reason):
            let current = await repo.profile
            if current != profile { setProfile(current) }
            if reason == .unauthorized && current == nil {
                message = "La sesión dejó de ser válida. Inicia sesión nuevamente."
            }
        }
    }

    private func setProfile(_ value: Profile?) {
        profile = value
        sessionKey = UUID()
    }

    /// Ejecuta una operación mostrando progreso. Las exclusivas (cambios en el servidor) no se
    /// inician mientras haya otra en curso, como en Android. Devuelve true si terminó sin error.
    @discardableResult
    func perform(exclusive: Bool = false, _ work: () async throws -> Void) async -> Bool {
        if exclusive && busy { return false }
        running += 1
        defer { running -= 1 }
        do {
            try await work()
            return true
        } catch is CancellationError {
            return false
        } catch {
            message = Self.userError(error)
            return false
        }
    }

    func login(email: String, password: String) async {
        guard let repo else { return }
        await perform(exclusive: true) {
            let value = try await repo.login(email: email, password: password)
            self.setProfile(value)
        }
        await recoverIfPending()
    }

    func logout() async {
        guard let repo else { return }
        await perform(exclusive: true) {
            let revoked = await repo.logout()
            self.setProfile(nil)
            self.message = revoked ? "Sesiones de esta cuenta revocadas."
                : "Sesión local eliminada. Sin conexión no se confirmó la revocación remota."
        }
    }

    func changePassword(actual: String, nueva: String, confirmacion: String) async {
        guard let repo else { return }
        let ok = await perform(exclusive: true) {
            try await repo.changePassword(PasswordRequest(actual: actual, nueva: nueva, confirmacion: confirmacion))
        }
        if ok {
            setProfile(nil)
            message = "Contraseña actualizada. Inicia sesión nuevamente."
        }
    }

    func checkConnection() async -> String {
        guard let repo else { return "Servicio pendiente de activación institucional." }
        var result = ""
        let ok = await perform { try await repo.health() }
        if ok { result = "Servicio disponible. Conexión segura verificada." }
        return result
    }

    /// Consulta al servidor la emisión cuyo resultado quedó incierto. Devuelve el documento si se confirmó.
    @discardableResult
    func recoverIfPending() async -> Document? {
        guard let repo, let profile, profile.canIssue, !profile.mustChangePassword else { return nil }
        guard await repo.emissionStatus == .unresolved else { return nil }
        var recovered: Document?
        await perform(exclusive: true) {
            if let document = try await repo.recoverPending() {
                recovered = document
                self.message = "El servidor confirmó el documento de la operación pendiente (folio \(document.folio))."
            } else {
                self.message = "El servidor confirmó que la operación expiró sin emitir un documento."
            }
        }
        emission = await repo.emissionStatus
        return recovered
    }

    static func userError(_ error: Error) -> String {
        switch error {
        case let e as EmissionUnresolved: return e.errorDescription ?? ""
        case let e as SessionChanged: return e.errorDescription ?? ""
        case let e as ApiFailure: return e.message
        case let e as InputError: return e.message
        case let e as URLError:
            if DocumentsRepository.isTLS(e) {
                return "No se pudo verificar la conexión segura con la institución. Inténtalo más tarde o avisa a soporte."
            }
            return "Sin conexión con la institución. Comprueba Internet y vuelve a intentarlo. Tus operaciones pendientes se conservan."
        default: return "No se pudo completar la operación. Actualiza o reintenta."
        }
    }
}
