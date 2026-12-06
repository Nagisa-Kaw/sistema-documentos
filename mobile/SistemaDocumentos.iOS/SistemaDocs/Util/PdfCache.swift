import Foundation

/// Caché privada de PDFs oficiales. Se borra al cerrar o cambiar la sesión y al iniciar la app.
enum PdfCache {
    static let maxBytes = 32 * 1024 * 1024

    static var directory: URL {
        FileManager.default.urls(for: .cachesDirectory, in: .userDomainMask)[0].appendingPathComponent("pdf-privados", isDirectory: true)
    }

    static func store(_ data: Data, id: Int64) throws -> URL {
        guard data.count <= maxBytes else { throw InputError("PDF demasiado grande para la caché móvil (32 MB).") }
        guard data.count > 5, data.prefix(5) == Data("%PDF-".utf8) else { throw InputError("El archivo no es un PDF válido.") }
        let folder = directory
        try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true,
                                                attributes: [.protectionKey: FileProtectionType.complete])
        var url = folder.appendingPathComponent("documento-\(id).pdf")
        try data.write(to: url, options: [.atomic, .completeFileProtection])
        var values = URLResourceValues()
        values.isExcludedFromBackup = true
        try? url.setResourceValues(values)
        return url
    }

    static func clear() {
        try? FileManager.default.removeItem(at: directory)
    }
}
