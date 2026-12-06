import Foundation

/// Identidad de una emisión cuyo resultado puede ser incierto. Sin datos del documento ni del usuario.
struct PendingEmission: Codable, Equatable, Sendable {
    let preparationId: String
    let origin: String
    let owner: String
    var attempts: Int = 1

    func sameOperation(_ other: PendingEmission) -> Bool {
        preparationId == other.preparationId && origin == other.origin && owner == other.owner
    }
}

protocol EmissionLockStore: AnyObject {
    func locked() -> Bool
    func pending() -> PendingEmission?
    func acquire(_ pending: PendingEmission) throws
    func update(_ pending: PendingEmission) throws
    func release() throws
}

final class MemoryEmissionLockStore: EmissionLockStore {
    private var operation: PendingEmission?
    private var isLocked = false
    func locked() -> Bool { isLocked }
    func pending() -> PendingEmission? { operation }
    func acquire(_ pending: PendingEmission) throws {
        guard !isLocked else { throw EmissionUnresolved() }
        isLocked = true; operation = pending
    }
    func update(_ pending: PendingEmission) throws {
        guard isLocked, operation?.sameOperation(pending) == true else { throw EmissionUnresolved() }
        operation = pending
    }
    func release() throws { isLocked = false; operation = nil }
}

struct EmissionUnresolved: LocalizedError {
    var errorDescription: String? {
        "Hay una emisión sin reconciliar. Un error de conexión no confirma que haya fallado. " +
        "No se permite preparar ni emitir otro documento; solicita la revisión de la operación anterior."
    }
}

enum EmissionStatus: Sendable { case available, sending, unresolved }

/// Equivalente a data/security/EmissionSafety.kt. Se usa solo dentro del actor del repositorio.
final class EmissionSafety {
    private let store: EmissionLockStore
    private(set) var status: EmissionStatus
    private var attempt: UUID?

    init(store: EmissionLockStore) {
        self.store = store
        status = store.locked() ? .unresolved : .available
    }

    func requireAvailable() throws {
        if status != .available || store.locked() { throw EmissionUnresolved() }
    }

    func begin(_ pending: PendingEmission) throws -> UUID {
        try requireAvailable()
        do { try store.acquire(pending) } catch { status = .unresolved; throw error }
        let ticket = UUID(); attempt = ticket; status = .sending
        return ticket
    }

    func pendingFor(origin: String, owner: String) throws -> PendingEmission {
        if status == .sending { throw InputError("La emisión todavía está en curso.") }
        guard let pending = store.pending(), pending.origin == origin, pending.owner == owner else { throw EmissionUnresolved() }
        return pending
    }

    func retry(_ expected: PendingEmission) throws -> UUID {
        guard status == .unresolved, var current = store.pending(), current.sameOperation(expected),
              (1...2).contains(current.attempts) else { throw EmissionUnresolved() }
        current.attempts += 1
        try store.update(current)
        let ticket = UUID(); attempt = ticket; status = .sending
        return ticket
    }

    func reconciled(_ expected: PendingEmission) throws {
        guard let current = store.pending(), current.sameOperation(expected) else { throw EmissionUnresolved() }
        attempt = nil
        status = (try? store.release()) != nil ? .available : .unresolved
    }

    func confirmed(_ ticket: UUID) {
        guard attempt == ticket, status == .sending else { return }
        attempt = nil
        // Un documento confirmado se muestra aunque falle la limpieza del bloqueo local.
        status = (try? store.release()) != nil ? .available : .unresolved
    }

    func uncertain(_ ticket: UUID) {
        if attempt == ticket { attempt = nil; status = .unresolved }
    }
}
