import Foundation

/// El origen de la API se fija al compilar (clave SDApiOrigin del Info.plist, ajuste API_ORIGIN de project.yml).
/// Igual que el build Release de Android, el usuario no escribe direcciones ni instala certificados.
enum AppConfiguration {
    static var apiOrigin: URL? {
        guard let raw = Bundle.main.object(forInfoDictionaryKey: "SDApiOrigin") as? String, !raw.isEmpty else { return nil }
        return try? InputSafety.apiOrigin(raw)
    }

    static var version: String {
        let short = Bundle.main.object(forInfoDictionaryKey: "CFBundleShortVersionString") as? String ?? "?"
        let build = Bundle.main.object(forInfoDictionaryKey: "CFBundleVersion") as? String ?? "?"
        return "\(short) (\(build))"
    }

    /// El Llavero de iOS sobrevive a la desinstalación: una instalación nueva no hereda la sesión anterior.
    /// La operación de emisión pendiente sí se conserva, porque su resultado puede ser incierto.
    static func resetSessionOnFreshInstall(_ store: SessionStore) {
        let key = "instalacion-inicializada"
        if !UserDefaults.standard.bool(forKey: key) {
            store.clear()
            UserDefaults.standard.set(true, forKey: key)
        }
        PdfCache.clear()
    }
}
