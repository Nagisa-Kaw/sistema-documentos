import Foundation

/// Error de validación local con un mensaje listo para mostrar.
struct InputError: LocalizedError, Equatable {
    let message: String
    init(_ message: String) { self.message = message }
    var errorDescription: String? { message }
}

/// Equivalente a util/InputSafety.kt: origen HTTPS, token de QR y código de validación.
enum InputSafety {
    static func apiOrigin(_ value: String) throws -> URL {
        let text = value.trimmingCharacters(in: .whitespacesAndNewlines)
        guard let c = URLComponents(string: text), c.scheme?.lowercased() == "https",
              let host = c.host, !host.isEmpty, c.user == nil, c.password == nil,
              c.query == nil, c.fragment == nil, c.percentEncodedPath == "" || c.percentEncodedPath == "/",
              c.port == nil || (1...65535).contains(c.port!) else {
            throw InputError("Usa el origen HTTPS de la API, sin ruta, credenciales ni parámetros.")
        }
        var clean = URLComponents()
        clean.scheme = "https"; clean.host = host.lowercased(); clean.port = c.port; clean.path = "/"
        guard let url = clean.url else { throw InputError("Origen HTTPS inválido.") }
        return url
    }

    /// Solo acepta `https://<mismo host>/Validacion/Documento/<token>`; nunca se abre la URL.
    static func qrToken(_ value: String, api: URL) throws -> String {
        let text = value.trimmingCharacters(in: .whitespacesAndNewlines)
        guard let u = URLComponents(string: text), u.scheme?.lowercased() == "https",
              let host = u.host, host.caseInsensitiveCompare(api.host ?? "") == .orderedSame,
              u.user == nil, u.password == nil, u.query == nil, u.fragment == nil,
              u.port == nil || (1...65535).contains(u.port!) else {
            throw InputError("El QR no pertenece al servidor configurado.")
        }
        let path = u.percentEncodedPath
        let prefix = "/Validacion/Documento/"
        guard path.hasPrefix(prefix) else { throw InputError("Estructura de QR no admitida.") }
        let token = String(path.dropFirst(prefix.count))
        guard (20...128).contains(token.count), token.allSatisfy({ $0.isASCII && ($0.isLetter || $0.isNumber || $0 == "-" || $0 == "_") }) else {
            throw InputError("Estructura de QR no admitida.")
        }
        return token
    }

    static func code(_ value: String) throws -> String {
        let text = value.trimmingCharacters(in: .whitespacesAndNewlines)
        guard (6...100).contains(text.count), text.allSatisfy({ $0.isASCII && ($0.isLetter || $0.isNumber || $0 == "-") }) else {
            throw InputError("Código inválido.")
        }
        return text
    }
}

/// Equivalente a ui/SearchFilters.kt.
enum SearchFilters {
    static func normalize(_ values: [String: String]) throws -> [String: String] {
        var result: [String: String] = [:]
        for (key, value) in values {
            let trimmed = value.trimmingCharacters(in: .whitespacesAndNewlines)
            if !trimmed.isEmpty { result[key] = trimmed }
        }
        if let raw = result["fecha"], !GenerationValues.isISODate(raw) {
            throw InputError("Fecha: usa AAAA-MM-DD y una fecha válida.")
        }
        if let raw = result["lote"], UUID(uuidString: raw) == nil {
            throw InputError("Lote: utiliza su identificador UUID completo.")
        }
        return result
    }
}

/// Equivalente a ui/GenerationValues.kt: convierte el formulario en valores tipados.
enum GenerationValues {
    static func parse(_ variables: [Variable], values: [String: String]) throws -> [String: JSONValue] {
        var result: [String: JSONValue] = [:]
        for variable in variables where !variable.automatica {
            let raw = (values[variable.clave] ?? "").trimmingCharacters(in: .whitespacesAndNewlines)
            if variable.obligatoria && raw.isEmpty { throw InputError("Completa \(variable.clave).") }
            if raw.count > 4000 { throw InputError("\(variable.clave): valor demasiado largo.") }
            // Igual que Android (Gson omite nulos): un opcional vacío no se envía.
            if raw.isEmpty { continue }
            switch variable.tipo.lowercased() {
            case "numero", "número":
                guard raw.range(of: #"^-?\d+(\.\d+)?$"#, options: .regularExpression) != nil,
                      let number = Decimal(string: raw, locale: Locale(identifier: "en_US_POSIX")) else {
                    throw InputError("\(variable.clave): número inválido.")
                }
                result[variable.clave] = .number(number)
            case "fecha":
                guard isISODate(raw) else { throw InputError("\(variable.clave): usa fecha AAAA-MM-DD.") }
                result[variable.clave] = .string(raw)
            case "booleano":
                switch raw.lowercased() {
                case "true", "sí", "si": result[variable.clave] = .bool(true)
                case "false", "no": result[variable.clave] = .bool(false)
                default: throw InputError("\(variable.clave): utiliza true o false.")
                }
            default:
                result[variable.clave] = .string(raw)
            }
        }
        return result
    }

    static func isISODate(_ raw: String) -> Bool {
        guard raw.range(of: #"^\d{4}-\d{2}-\d{2}$"#, options: .regularExpression) != nil else { return false }
        let f = DateFormatter()
        f.calendar = Calendar(identifier: .iso8601)
        f.locale = Locale(identifier: "en_US_POSIX")
        f.timeZone = TimeZone(identifier: "UTC")
        f.dateFormat = "yyyy-MM-dd"
        guard let date = f.date(from: raw) else { return false }
        return f.string(from: date) == raw
    }
}
