import Foundation

// Contratos JSON equivalentes a data/dto/Contracts.kt de Android (misma API).

struct LoginRequest: Encodable { let email: String; let password: String }
struct RefreshRequest: Encodable { let refreshToken: String }
struct TokenResponse: Decodable { let accessToken: String; let refreshToken: String; let expiresIn: Int64 }
struct PasswordRequest: Encodable { let actual: String; let nueva: String; let confirmacion: String }

struct Profile: Decodable, Equatable, Sendable {
    let email: String
    let roles: [String]
    let debeCambiarPassword: Bool?
    let id: String?
    let institucionId: Int64?
    let accesoGlobalInstitucional: Bool?

    var mustChangePassword: Bool { debeCambiarPassword == true }
    var admin: Bool { roles.contains("Administrador") }
    /// Un dato ausente de una API antigua es desconocido, nunca evidencia de autorización global.
    var institutionalAccess: Bool {
        accesoGlobalInstitucional == nil || institucionId != nil || (admin && accesoGlobalInstitucional == true)
    }
    var canIssue: Bool { institutionalAccess && (admin || roles.contains("Emisor")) }
    var canRead: Bool { institutionalAccess && (canIssue || roles.contains("Consulta")) }
    var canManageSigners: Bool { admin && institutionalAccess }
    var institutionalScope: String {
        if accesoGlobalInstitucional == nil { return "La API no informa la asignación institucional." }
        if admin && accesoGlobalInstitucional == true { return "Acceso global institucional autorizado." }
        if let institucionId { return "Institución asignada: \(institucionId)." }
        return "Sin institución asignada: solicita la asignación a un administrador."
    }

    enum CodingKeys: String, CodingKey { case email, roles, debeCambiarPassword, id, institucionId, accesoGlobalInstitucional }
    init(email: String, roles: [String], debeCambiarPassword: Bool? = false, id: String? = nil,
         institucionId: Int64? = nil, accesoGlobalInstitucional: Bool? = nil) {
        self.email = email; self.roles = roles; self.debeCambiarPassword = debeCambiarPassword
        self.id = id; self.institucionId = institucionId; self.accesoGlobalInstitucional = accesoGlobalInstitucional
    }
    init(from decoder: Decoder) throws {
        let c = try decoder.container(keyedBy: CodingKeys.self)
        email = try c.decode(String.self, forKey: .email)
        roles = try c.decodeIfPresent([String].self, forKey: .roles) ?? []
        debeCambiarPassword = try c.decodeIfPresent(Bool.self, forKey: .debeCambiarPassword)
        // El id puede llegar como texto (GUID) o como número según la versión de la API.
        if let text = try? c.decodeIfPresent(String.self, forKey: .id) { id = text }
        else if let number = try? c.decodeIfPresent(Int64.self, forKey: .id) { id = String(number) }
        else { id = nil }
        institucionId = try c.decodeIfPresent(Int64.self, forKey: .institucionId)
        accesoGlobalInstitucional = try c.decodeIfPresent(Bool.self, forKey: .accesoGlobalInstitucional)
    }
}

struct StoredSession: Codable, Equatable, Sendable {
    let origin: String
    let access: String
    let refresh: String
    let expiresAt: Date
}

struct StatGroup: Decodable, Hashable, Sendable { let etiqueta: String; let total: Int }
struct Activity: Decodable, Hashable, Sendable { let fechaUtc: String; let accion: String; let modulo: String; let resultado: String }

struct Dashboard: Decodable, Sendable {
    let generados: Int
    let constancias: Int?
    let vigentes: Int
    let vencidos: Int
    let cancelados: Int
    let revocados: Int
    let documentosValidadosQr: Int
    let intentosQr: Int
    let validacionesQrExitosas: Int
    let porTipo: [StatGroup]?
    let porCurso: [StatGroup]?
    let porEvento: [StatGroup]?
    let porAnio: [StatGroup]?
    let porFirmante: [StatGroup]?
    let actividad: [Activity]?
    let ultimosDocumentos: [SearchRow]?
}

struct SearchRow: Decodable, Hashable, Identifiable, Sendable {
    let id: Int64; let folio: String; let nombre: String?; let tipo: String
    let institucion: String; let fechaUtc: String; let estado: String
}
struct SearchPage: Decodable, Sendable { let elementos: [SearchRow]; let total: Int; let pagina: Int; let tamano: Int }

struct DocumentData: Decodable, Hashable, Sendable { let clave: String; let tipo: String; let valor: String? }
struct Document: Decodable, Hashable, Identifiable, Sendable {
    let id: Int64; let folio: String; let tipoDocumento: String; let plantilla: String; let versionPlantilla: Int
    let propietario: String; let emitidoEn: String; let venceEl: String?; let estado: String
    let codigoValidacion: String; let datos: [DocumentData]?
}
struct SignatureHistory: Decodable, Hashable, Sendable {
    let marcador: String; let nombre: String; let cargo: String; let institucion: String; let versionFirma: Int
}
struct Validation: Decodable, Sendable {
    let esValido: Bool; let resultado: String; let folio: String?; let estado: String?
    let tipoDocumento: String?; let institucion: String?; let emitidoEn: String?; let venceEl: String?
}

struct Variable: Decodable, Hashable, Sendable {
    let clave: String; let tipo: String; let descripcion: String?; let obligatoria: Bool
    let valorPredeterminado: String?; let automatica: Bool
}
struct Publication: Decodable, Hashable, Identifiable, Sendable {
    let id: Int64; let plantilla: String; let version: Int; let tipoDocumento: String; let variables: [Variable]
}

/// Valor JSON tipado para `valores` de la preparación (texto, número, booleano o nulo).
enum JSONValue: Encodable, Equatable, Sendable {
    case string(String), number(Decimal), bool(Bool), null
    func encode(to encoder: Encoder) throws {
        var c = encoder.singleValueContainer()
        switch self {
        case .string(let v): try c.encode(v)
        case .number(let v): try c.encode(v)
        case .bool(let v): try c.encode(v)
        case .null: try c.encodeNil()
        }
    }
}
struct PrepareRequest: Encodable { let publicacionPlantillaId: Int64; let valores: [String: JSONValue] }
struct Preparation: Decodable, Equatable, Sendable { let preparacionId: String }
struct ConfirmRequest: Encodable { let preparacionId: String }
struct EmissionOperation: Decodable, Sendable {
    let preparacionId: String; let estado: String; let documentoId: Int64?
    let puedeReintentarMismaPreparacion: Bool; let sinEmisionDefinitiva: Bool
}

struct LotRow: Decodable, Hashable, Sendable {
    let fila: Int; let nombre: String; let estado: String; let error: String?; let documentoId: Int64?; let folio: String?
}
struct Lot: Decodable, Hashable, Identifiable, Sendable {
    let id: String; let plantilla: String; let version: Int; let estado: String; let total: Int; let exitosas: Int; let fallidas: Int
    let canceladas: Int; let pendientes: Int; let procesando: Int; let reintentables: Int; let porcentaje: Double
    let pagina: Int; let paginas: Int; let filas: [LotRow]
}

struct Signature: Decodable, Hashable, Identifiable, Sendable { let id: Int64; let numero: Int; let tieneSello: Bool }
struct Signer: Decodable, Hashable, Identifiable, Sendable {
    let id: Int64; let nombreCompleto: String; let cargo: String; let institucion: String
    let activo: Bool; let vigente: Bool; let firmas: [Signature]
}
struct SignerState: Encodable { let activo: Bool }
