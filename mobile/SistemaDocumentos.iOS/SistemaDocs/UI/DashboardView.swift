import SwiftUI

struct DashboardView: View {
    @Environment(AppModel.self) private var model
    let stats: Bool
    @State private var year = ""
    @State private var data: Dashboard?

    var body: some View {
        List {
            Intro(eyebrow: "Tu espacio institucional", title: stats ? "Actividad en cifras" : "Todo en orden.",
                  text: model.profile?.institutionalScope ?? "", icon: "house")

            Section {
                HStack {
                    TextField("Año (opcional)", text: $year).keyboardType(.numberPad)
                    Button("Actualizar") { Task { await load() } }.disabled(model.busy)
                }
            }

            if let data {
                Section {
                    HStack(spacing: 12) {
                        Metric(label: "Generados", total: data.generados, icon: "doc.text", color: Brand.primary)
                        Metric(label: "Vigentes", total: data.vigentes, icon: "checkmark.seal", color: Brand.secondary)
                    }
                    .listRowInsets(EdgeInsets()).listRowBackground(Color.clear)
                }
                Section("Resumen del servidor") {
                    ForEach(summary(data), id: \.0) { InfoRow(label: $0.0, value: String($0.1)) }
                    if let constancias = data.constancias {
                        InfoRow(label: "Constancias generadas", value: String(constancias))
                    } else {
                        Text("Constancias generadas: dato no disponible en la API.").font(.footnote)
                    }
                }
                if stats {
                    ForEach(groups(data), id: \.0) { item in
                        let values = item.1
                        let top = max(values.map(\.total).max() ?? 1, 1)
                        Section(item.0) {
                            if values.isEmpty { EmptyNote() }
                            ForEach(values, id: \.self) { group in
                                VStack(alignment: .leading, spacing: 4) {
                                    HStack { Text(group.etiqueta); Spacer(); Text(String(group.total)).bold() }
                                    ProgressView(value: Double(group.total), total: Double(top))
                                }
                            }
                        }
                    }
                }
                Section("Últimos documentos") {
                    let rows = data.ultimosDocumentos ?? []
                    if rows.isEmpty { EmptyNote() }
                    ForEach(rows) { row in
                        NavigationLink(value: DocumentRef(id: row.id)) { SearchRowView(row: row) }
                    }
                }
                Section("Actividad reciente") {
                    ForEach(data.actividad ?? [], id: \.self) { item in
                        VStack(alignment: .leading) {
                            Text("\(item.modulo) · \(item.accion)").font(.subheadline)
                            Text("\(String(item.fechaUtc.prefix(19)).replacingOccurrences(of: "T", with: " ")) · \(item.resultado)")
                                .font(.caption).foregroundStyle(.secondary)
                        }
                    }
                }
            } else {
                EmptyNote(text: "Actualiza para obtener el resumen autorizado de la API.")
            }
        }
        .navigationTitle(stats ? "Estadísticas" : "Inicio")
        .refreshable { await load() }
        .task { if data == nil { await load() } }
    }

    private func load() async {
        guard let repo = model.repo else { return }
        let filter = year.trimmingCharacters(in: .whitespaces)
        await model.perform {
            data = try await repo.dashboard(try SearchFilters.normalize(filter.isEmpty ? [:] : ["anio": filter]))
        }
    }

    private func summary(_ d: Dashboard) -> [(String, Int)] {
        [("Generados", d.generados), ("Vigentes", d.vigentes), ("Vencidos", d.vencidos), ("Cancelados", d.cancelados),
         ("Revocados", d.revocados), ("Validados QR", d.documentosValidadosQr), ("Intentos QR", d.intentosQr),
         ("Consultas QR exitosas", d.validacionesQrExitosas)]
    }

    private func groups(_ d: Dashboard) -> [(String, [StatGroup])] {
        [("Por tipo", d.porTipo ?? []), ("Por curso", d.porCurso ?? []), ("Por evento", d.porEvento ?? []),
         ("Por año", d.porAnio ?? []), ("Por firmante", d.porFirmante ?? [])]
    }
}

private struct Metric: View {
    let label: String
    let total: Int
    let icon: String
    let color: Color
    var body: some View {
        VStack(alignment: .leading, spacing: 10) {
            Image(systemName: icon).font(.title3)
            Text(String(total)).font(.largeTitle.bold())
            Text(label).font(.subheadline.weight(.medium))
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .padding(18)
        .background(color.opacity(0.14), in: RoundedRectangle(cornerRadius: 20))
        .foregroundStyle(color)
    }
}
