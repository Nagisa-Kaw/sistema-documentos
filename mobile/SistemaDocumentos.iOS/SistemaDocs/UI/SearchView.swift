import SwiftUI

struct SearchView: View {
    @Environment(AppModel.self) private var model
    @State private var filters: [String: String] = [:]
    @State private var applied: [String: String] = [:]
    @State private var expanded = false
    @State private var page: SearchPage?

    private let extra: [(String, String)] = [
        ("curso", "Curso"), ("evento", "Evento"), ("anio", "Año"), ("firmante", "Firmante"),
        ("lote", "Lote (UUID)"), ("fecha", "Fecha (AAAA-MM-DD)"), ("tipo", "Tipo"),
        ("institucion", "Institución"), ("estado", "Estado: Vigente / Vencido / Cancelado / Revocado")
    ]

    var body: some View {
        List {
            Intro(eyebrow: "Archivo institucional", title: "Encuentra tu documento",
                  text: "Busca por nombre o folio. Puedes afinar los resultados con más filtros.")
            Section {
                field("nombre", "Nombre")
                field("folio", "Folio")
                DisclosureGroup("Más filtros", isExpanded: $expanded) {
                    ForEach(extra, id: \.0) { field($0.0, $0.1) }
                }
                Button { Task { await search(filters, 1) } } label: { Text("Buscar").frame(maxWidth: .infinity).bold() }
                    .disabled(model.busy)
                Button("Limpiar filtros", role: .destructive) {
                    filters = [:]
                    Task { await search([:], 1) }
                }
                .disabled(model.busy)
            }
            if let page {
                Section {
                    if page.elementos.isEmpty { EmptyNote() }
                    ForEach(page.elementos) { row in
                        NavigationLink(value: DocumentRef(id: row.id)) { SearchRowView(row: row) }
                    }
                } header: {
                    Text("\(page.total) resultados · página \(page.pagina)")
                } footer: {
                    HStack {
                        Button("Anterior") { Task { await search(applied, page.pagina - 1) } }
                            .disabled(model.busy || page.pagina <= 1)
                        Spacer()
                        Button("Siguiente") { Task { await search(applied, page.pagina + 1) } }
                            .disabled(model.busy || page.pagina * max(page.tamano, 1) >= page.total)
                    }
                    .buttonStyle(.bordered)
                }
            } else {
                EmptyNote(text: "Busca un documento para ver los resultados de tu institución.")
            }
        }
        .navigationTitle("Documentos")
        .refreshable { await search(applied, page?.pagina ?? 1) }
        .task { if page == nil { await search([:], 1) } }
    }

    private func field(_ key: String, _ label: String) -> some View {
        TextField(label, text: Binding(get: { filters[key] ?? "" }, set: { filters[key] = $0 }))
            .textInputAutocapitalization(.never).autocorrectionDisabled()
    }

    private func search(_ values: [String: String], _ number: Int) async {
        guard let repo = model.repo, number > 0 else { return }
        await model.perform {
            let checked = try SearchFilters.normalize(values)
            page = try await repo.search(checked, page: number)
            applied = checked
        }
    }
}
