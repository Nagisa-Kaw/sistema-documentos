import SwiftUI
import PDFKit

struct DocumentDetailView: View {
    @Environment(AppModel.self) private var model
    let id: Int64
    var initial: Document?
    @State private var document: Document?
    @State private var institution: String?
    @State private var signatures: [SignatureHistory] = []
    @State private var signaturesLoaded = false
    @State private var pdf: URL?
    @State private var validation: Validation?

    var body: some View {
        List {
            if let doc = document ?? initial {
                Intro(eyebrow: "Documento oficial", title: doc.folio, text: doc.propietario)
                Section("Información documental") {
                    HStack { Text(doc.tipoDocumento); Spacer(); StatusBadge(text: doc.estado) }
                    if let institution { InfoRow(label: "Institución", value: institution) }
                    InfoRow(label: "Emisión", value: Self.date(doc.emitidoEn))
                    InfoRow(label: "Vigencia", value: doc.venceEl.map(Self.date) ?? "Sin vencimiento")
                    InfoRow(label: "Plantilla", value: "\(doc.plantilla) · v\(doc.versionPlantilla)")
                    InfoRow(label: "Código de validación", value: doc.codigoValidacion)
                    ForEach(doc.datos ?? [], id: \.self) { InfoRow(label: $0.clave, value: $0.valor ?? "") }
                }
                Section("Firmas aplicadas") {
                    if !signaturesLoaded {
                        EmptyNote(text: "Las firmas aún no se han consultado. Actualiza el detalle para comprobarlas.")
                    } else if signatures.isEmpty {
                        EmptyNote(text: "Este documento no tiene firmantes asociados.")
                    }
                    ForEach(signatures, id: \.self) { s in
                        VStack(alignment: .leading) {
                            Text("\(s.nombre) · \(s.cargo)").font(.subheadline.bold())
                            Text("\(s.institucion) · firma v\(s.versionFirma)").font(.caption).foregroundStyle(.secondary)
                        }
                    }
                }
                Section {
                    Button { Task { await downloadPdf(doc.id) } } label: { Label("Ver / descargar PDF", systemImage: "doc.richtext") }
                    Button { Task { await validate(doc.id) } } label: { Label("Validar documento", systemImage: "checkmark.shield") }
                } footer: {
                    Text("El PDF es el archivo oficial generado por el servidor; se descarga a una caché privada que se borra al cerrar sesión.")
                }
                .disabled(model.busy)
            } else {
                EmptyNote(text: "Cargando documento…")
            }
        }
        .navigationTitle("Detalle documental")
        .navigationBarTitleDisplayMode(.inline)
        .refreshable { await load() }
        .task { if document == nil { await load() } }
        .navigationDestination(item: $pdf) { PdfScreen(url: $0, title: (document ?? initial)?.folio ?? "PDF oficial") }
        .sheet(isPresented: Binding(get: { validation != nil }, set: { if !$0 { validation = nil } })) {
            if let validation { NavigationStack { ValidationResultView(result: validation).toolbar { Button("Cerrar") { self.validation = nil } } } }
        }
    }

    private func load() async {
        guard let repo = model.repo else { return }
        // Un fallo de metadatos auxiliares no oculta un documento que el servidor ya autorizó.
        await model.perform {
            let doc = try await repo.document(id)
            document = doc
            signatures = try await repo.signatures(id)
            signaturesLoaded = true
            institution = try await repo.institution(of: doc)
        }
    }

    private func downloadPdf(_ id: Int64) async {
        guard let repo = model.repo else { return }
        await model.perform { pdf = try await repo.pdf(id) }
    }

    private func validate(_ id: Int64) async {
        guard let repo = model.repo else { return }
        await model.perform { validation = try await repo.documentValidation(id) }
    }

    /// Muestra fechas ISO de la API como "2026-12-06 14:30".
    static func date(_ raw: String) -> String {
        String(raw.prefix(16)).replacingOccurrences(of: "T", with: " ")
    }
}

struct PdfScreen: View {
    let url: URL
    let title: String
    var body: some View {
        PdfKitView(url: url)
            .ignoresSafeArea(edges: .bottom)
            .navigationTitle(title)
            .navigationBarTitleDisplayMode(.inline)
            .toolbar {
                ShareLink(item: url) { Label("Compartir o guardar", systemImage: "square.and.arrow.up") }
            }
    }
}

private struct PdfKitView: UIViewRepresentable {
    let url: URL
    func makeUIView(context: Context) -> PDFView {
        let view = PDFView()
        view.autoScales = true
        view.displayMode = .singlePageContinuous
        view.document = PDFDocument(url: url)
        return view
    }
    func updateUIView(_ view: PDFView, context: Context) {
        if view.document?.documentURL != url { view.document = PDFDocument(url: url) }
    }
}
