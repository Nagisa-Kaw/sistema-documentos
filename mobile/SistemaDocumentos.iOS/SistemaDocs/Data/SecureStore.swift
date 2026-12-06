import Foundation
import Security

/// Elemento del Llavero (Keychain) solo de este dispositivo, sin copia en iCloud ni respaldos.
struct KeychainItem {
    let account: String
    private let service = "org.sistemadocumentos.ios"

    private var query: [String: Any] {
        [kSecClass as String: kSecClassGenericPassword,
         kSecAttrService as String: service,
         kSecAttrAccount as String: account]
    }

    func read() -> Data? {
        var q = query
        q[kSecReturnData as String] = true
        q[kSecMatchLimit as String] = kSecMatchLimitOne
        var result: AnyObject?
        guard SecItemCopyMatching(q as CFDictionary, &result) == errSecSuccess else { return nil }
        return result as? Data
    }

    func exists() -> Bool {
        var q = query
        q[kSecReturnAttributes as String] = true
        return SecItemCopyMatching(q as CFDictionary, nil) == errSecSuccess
    }

    func write(_ data: Data) throws {
        let attributes: [String: Any] = [kSecValueData as String: data,
                                         kSecAttrAccessible as String: kSecAttrAccessibleAfterFirstUnlockThisDeviceOnly]
        var status = SecItemUpdate(query as CFDictionary, attributes as CFDictionary)
        if status == errSecItemNotFound {
            var q = query
            q.merge(attributes) { $1 }
            status = SecItemAdd(q as CFDictionary, nil)
        }
        guard status == errSecSuccess else { throw InputError("No se pudo guardar en el Llavero (\(status)).") }
    }

    func delete() throws {
        let status = SecItemDelete(query as CFDictionary)
        guard status == errSecSuccess || status == errSecItemNotFound else {
            throw InputError("No se pudo limpiar el Llavero (\(status)).")
        }
    }
}

protocol SessionStore: AnyObject {
    func read() -> StoredSession?
    func write(_ session: StoredSession) throws
    func clear()
}

final class KeychainSessionStore: SessionStore {
    private let item = KeychainItem(account: "session.v1")
    func read() -> StoredSession? {
        guard let data = item.read() else { return nil }
        return try? JSONDecoder().decode(StoredSession.self, from: data)
    }
    func write(_ session: StoredSession) throws { try item.write(JSONEncoder().encode(session)) }
    func clear() { try? item.delete() }
}

/// Almacén separado de la sesión: cerrar sesión nunca destruye la reconciliación pendiente.
final class KeychainEmissionLockStore: EmissionLockStore {
    private let item = KeychainItem(account: "emission-pending.v1")
    func locked() -> Bool { item.exists() }
    func pending() -> PendingEmission? {
        guard let data = item.read(), let value = try? JSONDecoder().decode(PendingEmission.self, from: data),
              !value.preparationId.isEmpty, !value.origin.isEmpty, !value.owner.isEmpty, (1...3).contains(value.attempts) else {
            return nil // El bloqueo se conserva; un fallo de lectura nunca autoriza emitir.
        }
        return value
    }
    func acquire(_ pending: PendingEmission) throws {
        guard !locked() else { throw EmissionUnresolved() }
        try write(pending)
    }
    func update(_ pending: PendingEmission) throws {
        guard self.pending()?.sameOperation(pending) == true else { throw EmissionUnresolved() }
        try write(pending)
    }
    func release() throws { try item.delete() }
    private func write(_ pending: PendingEmission) throws {
        guard (1...128).contains(pending.preparationId.count), (1...2048).contains(pending.origin.count),
              (1...320).contains(pending.owner.count), (1...3).contains(pending.attempts) else {
            throw InputError("Operación pendiente inválida.")
        }
        try item.write(JSONEncoder().encode(pending))
    }
}
