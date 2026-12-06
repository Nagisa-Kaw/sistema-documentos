import XCTest
@testable import SistemaDocs

final class InputSafetyTests: XCTestCase {
    func testApiOriginAcceptsOnlyCleanHttpsOrigins() throws {
        XCTAssertEqual(try InputSafety.apiOrigin("https://sistemadocs.com").absoluteString, "https://sistemadocs.com/")
        XCTAssertEqual(try InputSafety.apiOrigin(" https://SistemaDocs.com/ ").absoluteString, "https://sistemadocs.com/")
        for bad in ["http://sistemadocs.com", "https://sistemadocs.com/api", "https://u:p@sistemadocs.com",
                    "https://sistemadocs.com/?a=1", "https://sistemadocs.com/#x", "ftp://sistemadocs.com", ""] {
            XCTAssertThrowsError(try InputSafety.apiOrigin(bad), bad)
        }
    }

    func testQrTokenRequiresSameHostAndValidationPath() throws {
        let api = try InputSafety.apiOrigin("https://sistemadocs.com/")
        let token = String(repeating: "aB3_-", count: 5)
        XCTAssertEqual(try InputSafety.qrToken("https://sistemadocs.com/Validacion/Documento/\(token)", api: api), token)
        XCTAssertEqual(try InputSafety.qrToken("https://SISTEMADOCS.com/Validacion/Documento/\(token)", api: api), token)
        for bad in ["https://otro.com/Validacion/Documento/\(token)",
                    "http://sistemadocs.com/Validacion/Documento/\(token)",
                    "https://sistemadocs.com/Validacion/Documento/corto",
                    "https://sistemadocs.com/Validacion/Documento/\(token)?x=1",
                    "https://sistemadocs.com/Otra/Documento/\(token)",
                    "https://sistemadocs.com/Validacion/Documento/\(token)/extra",
                    "texto cualquiera"] {
            XCTAssertThrowsError(try InputSafety.qrToken(bad, api: api), bad)
        }
    }

    func testValidationCode() throws {
        XCTAssertEqual(try InputSafety.code("  ABC-123 "), "ABC-123")
        XCTAssertThrowsError(try InputSafety.code("abc"))
        XCTAssertThrowsError(try InputSafety.code("ABC/123"))
        XCTAssertThrowsError(try InputSafety.code("ÁBC1234"))
    }
}

final class FormTests: XCTestCase {
    private func variable(_ clave: String, _ tipo: String, obligatoria: Bool = false, automatica: Bool = false) -> Variable {
        Variable(clave: clave, tipo: tipo, descripcion: nil, obligatoria: obligatoria, valorPredeterminado: nil, automatica: automatica)
    }

    func testGenerationValuesAreTyped() throws {
        let vars = [variable("nombre", "Texto", obligatoria: true), variable("horas", "Numero"), variable("fecha", "Fecha"),
                    variable("aprobado", "Booleano"), variable("folio", "Texto", automatica: true), variable("nota", "Texto")]
        let parsed = try GenerationValues.parse(vars, values: ["nombre": " Ana ", "horas": "12.5", "fecha": "2026-12-06",
                                                               "aprobado": "sí", "folio": "X", "nota": " "])
        XCTAssertEqual(parsed["nombre"], .string("Ana"))
        XCTAssertEqual(parsed["horas"], .number(Decimal(string: "12.5")!))
        XCTAssertEqual(parsed["fecha"], .string("2026-12-06"))
        XCTAssertEqual(parsed["aprobado"], .bool(true))
        XCTAssertNil(parsed["folio"], "las automáticas no se envían")
        XCTAssertNil(parsed["nota"], "un opcional vacío no se envía")
    }

    func testGenerationValuesRejectInvalidInput() {
        XCTAssertThrowsError(try GenerationValues.parse([variable("nombre", "Texto", obligatoria: true)], values: [:]))
        XCTAssertThrowsError(try GenerationValues.parse([variable("horas", "Numero")], values: ["horas": "doce"]))
        XCTAssertThrowsError(try GenerationValues.parse([variable("fecha", "Fecha")], values: ["fecha": "2026-02-30"]))
        XCTAssertThrowsError(try GenerationValues.parse([variable("ok", "Booleano")], values: ["ok": "quizá"]))
    }

    func testSearchFilters() throws {
        XCTAssertEqual(try SearchFilters.normalize(["nombre": " Ana ", "folio": " "]), ["nombre": "Ana"])
        XCTAssertThrowsError(try SearchFilters.normalize(["fecha": "06/12/2026"]))
        XCTAssertThrowsError(try SearchFilters.normalize(["lote": "123"]))
        XCTAssertNoThrow(try SearchFilters.normalize(["lote": UUID().uuidString]))
    }
}

final class ProfileTests: XCTestCase {
    func testPermissionsFollowRolesAndInstitution() {
        let emisor = Profile(email: "a@b.c", roles: ["Emisor"], institucionId: 1, accesoGlobalInstitucional: false)
        XCTAssertTrue(emisor.canIssue); XCTAssertTrue(emisor.canRead); XCTAssertFalse(emisor.canManageSigners)
        let consulta = Profile(email: "a@b.c", roles: ["Consulta"], institucionId: 1, accesoGlobalInstitucional: false)
        XCTAssertFalse(consulta.canIssue); XCTAssertTrue(consulta.canRead)
        let sinInstitucion = Profile(email: "a@b.c", roles: ["Emisor"], institucionId: nil, accesoGlobalInstitucional: false)
        XCTAssertFalse(sinInstitucion.canIssue); XCTAssertFalse(sinInstitucion.canRead)
        let adminGlobal = Profile(email: "a@b.c", roles: ["Administrador"], institucionId: nil, accesoGlobalInstitucional: true)
        XCTAssertTrue(adminGlobal.canManageSigners)
    }

    func testDecodesProfileWithNumericOrTextId() throws {
        let text = try JSONDecoder().decode(Profile.self, from: Data(#"{"email":"a@b.c","roles":["Consulta"],"id":"abc"}"#.utf8))
        XCTAssertEqual(text.id, "abc")
        let number = try JSONDecoder().decode(Profile.self, from: Data(#"{"email":"a@b.c","roles":[],"id":7,"debeCambiarPassword":true}"#.utf8))
        XCTAssertEqual(number.id, "7"); XCTAssertTrue(number.mustChangePassword)
    }
}

final class EmissionSafetyTests: XCTestCase {
    private let pending = PendingEmission(preparationId: "p1", origin: "https://sistemadocs.com/", owner: "id:1")

    func testConfirmedEmissionReleasesLock() throws {
        let safety = EmissionSafety(store: MemoryEmissionLockStore())
        let ticket = try safety.begin(pending)
        XCTAssertEqual(safety.status, .sending)
        XCTAssertThrowsError(try safety.begin(pending))
        safety.confirmed(ticket)
        XCTAssertEqual(safety.status, .available)
    }

    func testUncertainEmissionBlocksUntilReconciled() throws {
        let store = MemoryEmissionLockStore()
        let safety = EmissionSafety(store: store)
        let ticket = try safety.begin(pending)
        safety.uncertain(ticket)
        XCTAssertEqual(safety.status, .unresolved)
        XCTAssertThrowsError(try safety.requireAvailable())
        // Otra cuenta u otro servidor no pueden reclamar la operación.
        XCTAssertThrowsError(try safety.pendingFor(origin: pending.origin, owner: "id:2"))
        let found = try safety.pendingFor(origin: pending.origin, owner: pending.owner)
        try safety.reconciled(found)
        XCTAssertEqual(safety.status, .available)
    }

    func testRetriesAreBounded() throws {
        let store = MemoryEmissionLockStore()
        let safety = EmissionSafety(store: store)
        safety.uncertain(try safety.begin(pending))
        safety.uncertain(try safety.retry(pending))
        safety.uncertain(try safety.retry(pending))
        XCTAssertEqual(store.pending()?.attempts, 3)
        XCTAssertThrowsError(try safety.retry(pending))
    }

    func testLockSurvivesNewInstance() throws {
        let store = MemoryEmissionLockStore()
        let first = EmissionSafety(store: store)
        first.uncertain(try first.begin(pending))
        XCTAssertEqual(EmissionSafety(store: store).status, .unresolved)
    }
}

final class ContractTests: XCTestCase {
    func testPrepareRequestEncodesTypedValues() throws {
        let request = PrepareRequest(publicacionPlantillaId: 3, valores: ["a": .string("x"), "b": .number(5), "c": .bool(false)])
        let json = try JSONSerialization.jsonObject(with: JSONEncoder().encode(request)) as! [String: Any]
        XCTAssertEqual(json["publicacionPlantillaId"] as? Int, 3)
        let valores = json["valores"] as! [String: Any]
        XCTAssertEqual(valores["a"] as? String, "x")
        XCTAssertEqual(valores["b"] as? Int, 5)
        XCTAssertEqual(valores["c"] as? Bool, false)
    }

    func testDecodesDashboardWithoutOptionalLists() throws {
        let json = #"{"generados":1,"constancias":null,"vigentes":1,"vencidos":0,"cancelados":0,"revocados":0,"documentosValidadosQr":0,"intentosQr":0,"validacionesQrExitosas":0,"calculadoEnUtc":"2026-12-06T00:00:00Z"}"#
        let dashboard = try JSONDecoder().decode(Dashboard.self, from: Data(json.utf8))
        XCTAssertEqual(dashboard.generados, 1)
        XCTAssertNil(dashboard.constancias)
    }
}
