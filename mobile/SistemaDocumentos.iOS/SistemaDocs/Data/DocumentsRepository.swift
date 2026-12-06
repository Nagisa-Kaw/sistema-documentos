import Foundation

struct ApiFailure: LocalizedError {
    let status: Int
    let message: String
    var errorDescription: String? { message }
}

struct SessionChanged: LocalizedError {
    var errorDescription: String? { "La sesión cambió. Vuelve a consultar con tu cuenta actual." }
}

enum SessionEnd: Sendable { case unauthorized, logout, passwordChanged, replaced, cleared }

/// Eventos que el repositorio publica hacia la interfaz.
enum RepositoryEvent: Sendable {
    case sessionEnded(SessionEnd)
    case emission(EmissionStatus)
}

/// Bloquea redirecciones: ninguna respuesta puede llevar credenciales a otro destino.
private final class NoRedirect: NSObject, URLSessionTaskDelegate {
    func urlSession(_ session: URLSession, task: URLSessionTask, willPerformHTTPRedirection response: HTTPURLResponse,
                    newRequest request: URLRequest, completionHandler: @escaping (URLRequest?) -> Void) {
        completionHandler(nil)
    }
}

/// Equivalente a data/repository/DocumentsRepository.kt. Toda la lógica de sesión vive en este actor.
actor DocumentsRepository {
    let origin: URL
    private let store: SessionStore
    private let emissionSafety: EmissionSafety
    private let http: URLSession
    private var session: StoredSession?
    private var revision = 0
    private var refreshing: Task<Void, Error>?
    private(set) var profile: Profile?
    private var onEvent: (@Sendable (RepositoryEvent) -> Void)?
    private let encoder = JSONEncoder()
    private let decoder = JSONDecoder()

    init(origin: URL, store: SessionStore, emissionStore: EmissionLockStore) {
        self.origin = origin
        self.store = store
        self.emissionSafety = EmissionSafety(store: emissionStore)
        let config = URLSessionConfiguration.ephemeral
        config.timeoutIntervalForRequest = 60
        config.timeoutIntervalForResource = 150
        config.httpCookieStorage = nil
        config.urlCache = nil
        config.requestCachePolicy = .reloadIgnoringLocalCacheData
        config.httpAdditionalHeaders = ["X-SistemaDocs-Request": "1", "Accept": "application/json"]
        http = URLSession(configuration: config, delegate: NoRedirect(), delegateQueue: nil)
    }

    func setListener(_ listener: @escaping @Sendable (RepositoryEvent) -> Void) {
        onEvent = listener
        listener(.emission(emissionSafety.status))
    }

    var emissionStatus: EmissionStatus { emissionSafety.status }
    private var originKey: String { origin.absoluteString }

    // MARK: - Transporte

    private func url(_ path: String, query: [String: String] = [:]) throws -> URL {
        var c = URLComponents(url: origin, resolvingAgainstBaseURL: false)!
        c.percentEncodedPath = "/" + path
        if !query.isEmpty {
            c.queryItems = query.sorted { $0.key < $1.key }.map { URLQueryItem(name: $0.key, value: $0.value) }
            // URLComponents no codifica "+", que el servidor interpretaría como espacio.
            c.percentEncodedQuery = c.percentEncodedQuery?.replacingOccurrences(of: "+", with: "%2B")
        }
        guard let url = c.url else { throw ApiFailure(status: 400, message: "Solicitud inválida.") }
        return url
    }

    private func send(_ method: String, _ path: String, query: [String: String] = [:], body: Data? = nil,
                      auth: String? = nil, timeout: TimeInterval? = nil) async throws -> (Data, HTTPURLResponse) {
        var request = URLRequest(url: try url(path, query: query))
        request.httpMethod = method
        if let timeout { request.timeoutInterval = timeout }
        if let auth { request.setValue("Bearer " + auth, forHTTPHeaderField: "Authorization") }
        if let body {
            request.httpBody = body
            request.setValue("application/json", forHTTPHeaderField: "Content-Type")
        }
        let (data, response) = try await http.data(for: request)
        guard let http = response as? HTTPURLResponse else { throw ApiFailure(status: 502, message: "Respuesta del servidor incompleta.") }
        return (data, http)
    }

    private func ok(_ data: Data, _ response: HTTPURLResponse) throws -> Data {
        guard (200..<300).contains(response.statusCode) else {
            let message: String
            switch response.statusCode {
            case 400: message = "Datos inválidos. Revisa los campos y la configuración."
            case 401: message = "Credenciales incorrectas o sesión no vigente."
            case 403: message = "Tu cuenta no tiene permiso para esta operación."
            case 404: message = "Recurso no encontrado o no disponible para tu cuenta."
            case 409: message = "La operación cambió de estado. Actualiza antes de reintentar."
            case 429: message = "Demasiadas solicitudes. Espera antes de reintentar."
            default: message = "El servidor no completó la operación. Intenta consultar nuevamente."
            }
            throw ApiFailure(status: response.statusCode, message: message)
        }
        return data
    }

    private func decode<T: Decodable>(_ type: T.Type, _ data: Data) throws -> T {
        do { return try decoder.decode(type, from: data) }
        catch { throw ApiFailure(status: 502, message: "Respuesta del servidor incompleta.") }
    }

    private func check(_ expected: Int) throws { if expected != revision { throw SessionChanged() } }

    // MARK: - Sesión

    private func invalidate(_ reason: SessionEnd) {
        revision += 1
        session = nil
        profile = nil
        store.clear()
        PdfCache.clear()
        onEvent?(.sessionEnded(reason))
    }

    func clearSession() { invalidate(.cleared) }

    private func save(_ tokens: TokenResponse, _ rev: Int) throws {
        try check(rev)
        guard !tokens.accessToken.isEmpty, !tokens.refreshToken.isEmpty, (1...86400).contains(tokens.expiresIn) else {
            throw ApiFailure(status: 502, message: "Respuesta de sesión inválida.")
        }
        let value = StoredSession(origin: originKey, access: tokens.accessToken, refresh: tokens.refreshToken,
                                  expiresAt: Date().addingTimeInterval(TimeInterval(tokens.expiresIn)))
        try store.write(value)
        session = value
    }

    /// Solo disponibilidad pública. Ninguna credencial ni operación se reintenta automáticamente.
    func health() async throws {
        for attempt in 0...2 {
            do {
                let (data, response) = try await send("GET", "health/ready", timeout: 6)
                if (200..<300).contains(response.statusCode) {
                    let json = try? JSONSerialization.jsonObject(with: data) as? [String: Any]
                    if data.count <= 4096, json?["status"] as? String == "Healthy" { return }
                    throw ApiFailure(status: 502, message: "El servicio institucional no respondió como se esperaba. Contacta con soporte.")
                }
                if ![502, 503, 504].contains(response.statusCode) || attempt == 2 {
                    throw ApiFailure(status: response.statusCode, message: "El servicio institucional está temporalmente indisponible. Inténtalo más tarde.")
                }
            } catch let error as URLError where attempt < 2 && !Self.isTLS(error) {
                _ = error
            }
            try await Task.sleep(nanoseconds: UInt64(attempt + 1) * 600_000_000)
        }
    }

    func login(email: String, password: String) async throws -> Profile {
        let email = email.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !email.isEmpty, !password.isEmpty else { throw InputError("Completa correo y contraseña.") }
        invalidate(.replaced)
        let rev = revision
        let (data, response) = try await send("POST", "api/mobile/auth/login", body: try encoder.encode(LoginRequest(email: email, password: password)))
        try save(decode(TokenResponse.self, ok(data, response)), rev)
        do {
            let (meData, meResponse) = try await send("GET", "api/mobile/auth/me", auth: session?.access)
            try check(rev)
            let value = try decode(Profile.self, ok(meData, meResponse))
            profile = value
            return value
        } catch {
            if rev == revision { invalidate(.unauthorized) }
            throw error
        }
    }

    func restore() async throws -> Profile? {
        let rev = revision
        guard let saved = store.read() else { return nil }
        guard saved.origin == originKey else { invalidate(.cleared); return nil }
        session = saved
        let value = try decode(Profile.self, try await authorized("GET", "api/mobile/auth/me"))
        try check(rev)
        profile = value
        return value
    }

    private func refresh(access: String, _ rev: Int) async throws {
        if let running = refreshing { try await running.value; return }
        try check(rev)
        guard let current = session else { throw ApiFailure(status: 401, message: "Inicia sesión nuevamente.") }
        if current.access != access { return }
        let task = Task { try await self.performRefresh(current, rev) }
        refreshing = task
        defer { refreshing = nil }
        try await task.value
    }

    private func performRefresh(_ current: StoredSession, _ rev: Int) async throws {
        let (data, response) = try await send("POST", "api/mobile/auth/refresh", body: try encoder.encode(RefreshRequest(refreshToken: current.refresh)))
        try check(rev)
        if response.statusCode == 401 {
            invalidate(.unauthorized)
            throw ApiFailure(status: 401, message: "Sesión vencida o revocada. Inicia sesión nuevamente.")
        }
        try save(decode(TokenResponse.self, ok(data, response)), rev)
    }

    /// Solicitud autenticada: renueva una vez ante 401 y descarta respuestas de una sesión anterior.
    private func authorized(_ method: String, _ path: String, query: [String: String] = [:], body: Data? = nil) async throws -> Data {
        let (data, response) = try await authorizedRaw(method, path, query: query, body: body)
        return try ok(data, response)
    }

    private func authorizedRaw(_ method: String, _ path: String, query: [String: String] = [:], body: Data? = nil) async throws -> (Data, HTTPURLResponse) {
        let rev = revision
        guard let current = session else { throw ApiFailure(status: 401, message: "Inicia sesión.") }
        if current.expiresAt <= Date() { try await refresh(access: current.access, rev) }
        try check(rev)
        guard var access = session?.access else { throw SessionChanged() }
        var (data, response) = try await send(method, path, query: query, body: body, auth: access)
        try check(rev)
        if response.statusCode == 401 {
            try await refresh(access: access, rev)
            try check(rev)
            guard let renewed = session?.access else { throw SessionChanged() }
            access = renewed
            (data, response) = try await send(method, path, query: query, body: body, auth: access)
            try check(rev)
        }
        if response.statusCode == 401 { invalidate(.unauthorized) }
        return (data, response)
    }

    /// Devuelve true si la revocación remota se confirmó; la sesión local se limpia siempre.
    func logout() async -> Bool {
        defer { invalidate(.logout) }
        guard session != nil else { return true }
        do {
            let (_, response) = try await authorizedRaw("POST", "api/mobile/auth/logout")
            return (200..<300).contains(response.statusCode)
        } catch { return false }
    }

    func changePassword(_ request: PasswordRequest) async throws {
        guard request.nueva == request.confirmacion else { throw InputError("La confirmación no coincide.") }
        let (_, response) = try await authorizedRaw("POST", "api/mobile/auth/cambiar-password", body: try encoder.encode(request))
        guard (200..<300).contains(response.statusCode) else {
            throw ApiFailure(status: response.statusCode, message: "No se pudo cambiar la contraseña. Revisa las reglas y la contraseña actual.")
        }
        invalidate(.passwordChanged)
    }

    // MARK: - Consultas

    func dashboard(_ filters: [String: String] = [:]) async throws -> Dashboard {
        try decode(Dashboard.self, try await authorized("GET", "api/estadisticas/dashboard", query: filters))
    }

    func search(_ filters: [String: String], page: Int) async throws -> SearchPage {
        var query = filters.filter { !$0.value.trimmingCharacters(in: .whitespaces).isEmpty }
        query["pagina"] = String(page); query["tamano"] = "25"
        return try decode(SearchPage.self, try await authorized("GET", "api/documentos/buscar", query: query))
    }

    func document(_ id: Int64) async throws -> Document {
        try decode(Document.self, try await authorized("GET", "api/documentos/\(id)"))
    }

    func signatures(_ id: Int64) async throws -> [SignatureHistory] {
        try decode([SignatureHistory].self, try await authorized("GET", "api/documentos/\(id)/firmas"))
    }

    func institution(of document: Document) async throws -> String? {
        try await search(["folio": document.folio, "folioExacto": "true"], page: 1).elementos.first { $0.id == document.id }?.institucion
    }

    /// Descarga el PDF oficial a la caché privada de la sesión.
    func pdf(_ id: Int64) async throws -> URL {
        let rev = revision
        let data = try await authorized("GET", "api/documentos/\(id)/pdf")
        try check(rev)
        return try PdfCache.store(data, id: id)
    }

    func validationCode(_ code: String) async throws -> Validation {
        let checked = try InputSafety.code(code)
        let (data, response) = try await send("GET", "api/validacion/codigos/\(checked)")
        return try decode(Validation.self, ok(data, response))
    }

    func validationQr(_ qr: String) async throws -> Validation {
        let token = try InputSafety.qrToken(qr, api: origin)
        let (data, response) = try await send("GET", "api/validacion/documentos/\(token)")
        return try decode(Validation.self, ok(data, response))
    }

    /// Lee el código canónico autorizado y consulta la validación pública; nunca sigue redirecciones.
    func documentValidation(_ id: Int64) async throws -> Validation {
        let rev = revision
        let code = try await document(id).codigoValidacion
        try check(rev)
        return try await validationCode(code)
    }

    func validationFolio(_ folio: String) async throws -> Validation {
        guard profile?.canRead == true else {
            throw InputError("Por folio se requiere una sesión autorizada. Sin sesión utiliza código o QR seguro.")
        }
        let result = try await search(["folio": folio.trimmingCharacters(in: .whitespaces), "folioExacto": "true"], page: 1)
        guard let id = result.elementos.first?.id else { throw ApiFailure(status: 404, message: "Documento no encontrado.") }
        return try await documentValidation(id)
    }

    // MARK: - Emisión

    func publications() async throws -> [Publication] {
        try emissionSafety.requireAvailable()
        return try decode([Publication].self, try await authorized("GET", "api/documentos/publicaciones"))
    }

    func prepare(_ request: PrepareRequest) async throws -> Preparation {
        try emissionSafety.requireAvailable()
        return try decode(Preparation.self, try await authorized("POST", "api/documentos/preparar", body: try encoder.encode(request)))
    }

    private func pendingOwner() throws -> String {
        guard let account = profile else { throw ApiFailure(status: 401, message: "Inicia sesión para consultar la emisión pendiente.") }
        if let id = account.id, !id.isEmpty { return "id:" + id }
        return "email:" + account.email.trimmingCharacters(in: .whitespaces).lowercased()
    }

    private func publishEmission() { onEvent?(.emission(emissionSafety.status)) }

    func confirm(_ request: ConfirmRequest) async throws -> Document {
        guard profile?.canIssue == true else { throw InputError("Inicia sesión con una cuenta autorizada para emitir.") }
        let rev = revision
        let ticket = try emissionSafety.begin(PendingEmission(preparationId: request.preparacionId, origin: originKey, owner: try pendingOwner()))
        publishEmission()
        defer { publishEmission() }
        do {
            let document = try decode(Document.self, try await authorized("POST", "api/documentos/generar", body: try encoder.encode(request)))
            guard document.id > 0, !document.folio.isEmpty else { throw ApiFailure(status: 502, message: "El servidor no confirmó la identidad del documento.") }
            try check(rev)
            emissionSafety.confirmed(ticket)
            return document
        } catch {
            // Incluye tiempos de espera y cancelación: ninguno prueba que la API haya revertido.
            emissionSafety.uncertain(ticket)
            throw error
        }
    }

    private var reconciling = false

    /// Consulta la operación pendiente con su identificador original; nunca prepara otra.
    func recoverPending() async throws -> Document? {
        guard !reconciling else { throw InputError("La revisión de la emisión ya está en curso.") }
        reconciling = true
        defer { reconciling = false; publishEmission() }
        let pending = try emissionSafety.pendingFor(origin: originKey, owner: try pendingOwner())
        for wait in [0, 1, 3] {
            if wait > 0 { try await Task.sleep(nanoseconds: UInt64(wait) * 1_000_000_000) }
            do {
                let state = try decode(EmissionOperation.self, try await authorized("POST", "api/documentos/operaciones/\(pending.preparationId)/reconciliar"))
                guard state.preparacionId == pending.preparationId else { throw InputError("La respuesta no corresponde a la operación pendiente.") }
                switch state.estado {
                case "Confirmada":
                    guard let id = state.documentoId, id > 0 else { throw EmissionUnresolved() }
                    let document = try await self.document(id)
                    guard document.id == id, !document.folio.isEmpty else { throw EmissionUnresolved() }
                    try emissionSafety.reconciled(pending)
                    return document
                case "ExpiradaSinEmision":
                    guard state.sinEmisionDefinitiva, state.documentoId == nil else { throw EmissionUnresolved() }
                    try emissionSafety.reconciled(pending)
                    return nil
                case "Preparada":
                    guard state.puedeReintentarMismaPreparacion, !state.sinEmisionDefinitiva, state.documentoId == nil else { throw EmissionUnresolved() }
                    let current = try emissionSafety.pendingFor(origin: originKey, owner: try pendingOwner())
                    if current.attempts >= 3 { continue }
                    let ticket = try emissionSafety.retry(current)
                    do {
                        let document = try decode(Document.self, try await authorized("POST", "api/documentos/generar",
                                                                                     body: try encoder.encode(ConfirmRequest(preparacionId: pending.preparationId))))
                        guard document.id > 0, !document.folio.isEmpty else { throw EmissionUnresolved() }
                        emissionSafety.confirmed(ticket)
                        return document
                    } catch { emissionSafety.uncertain(ticket); throw error }
                case "EnProceso":
                    continue
                default:
                    throw EmissionUnresolved()
                }
            } catch is CancellationError { throw CancellationError() }
            catch let error as SessionChanged { throw error }
            catch let error as ApiFailure where [400, 401, 403, 404].contains(error.status) { throw error }
            catch { /* Se conserva la identidad durable y el estado no resuelto. */ }
        }
        throw EmissionUnresolved()
    }

    // MARK: - Lotes y firmantes

    func lots() async throws -> [Lot] { try decode([Lot].self, try await authorized("GET", "api/documentos/lotes")) }

    func lot(_ id: String, page: Int = 1) async throws -> Lot {
        try decode(Lot.self, try await authorized("GET", "api/documentos/lotes/\(try Self.uuid(id))/estado", query: ["pagina": String(page)]))
    }

    func lotAction(_ id: String, action: String) async throws -> Lot {
        guard ["pausar", "reanudar", "cancelar", "reintentar"].contains(action) else { throw InputError("Acción no admitida.") }
        return try decode(Lot.self, try await authorized("POST", "api/documentos/lotes/\(try Self.uuid(id))/\(action)"))
    }

    func signers() async throws -> [Signer] { try decode([Signer].self, try await authorized("GET", "api/firmantes")) }

    func signerState(_ id: Int64, active: Bool) async throws -> Signer {
        try decode(Signer.self, try await authorized("PUT", "api/firmantes/\(id)/estado", body: try encoder.encode(SignerState(activo: active))))
    }

    func signatureImage(_ id: Int64, seal: Bool) async throws -> Data {
        let (data, response) = try await authorizedRaw("GET", "api/firmantes/firmas/\(id)/imagen", query: ["sello": seal ? "true" : "false"])
        let body = try ok(data, response)
        let type = (response.value(forHTTPHeaderField: "Content-Type") ?? "").lowercased()
        guard type.hasPrefix("image/"), (1...(5 * 1024 * 1024)).contains(body.count) else { throw InputError("Imagen no admitida.") }
        return body
    }

    private static func uuid(_ value: String) throws -> String {
        guard let id = UUID(uuidString: value) else { throw InputError("Identificador de lote inválido.") }
        return id.uuidString.lowercased()
    }

    static func isTLS(_ error: URLError) -> Bool {
        [.secureConnectionFailed, .serverCertificateUntrusted, .serverCertificateHasBadDate,
         .serverCertificateNotYetValid, .serverCertificateHasUnknownRoot, .clientCertificateRejected].contains(error.code)
    }
}
