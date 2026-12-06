import SwiftUI

struct LotsView: View {
    @Environment(AppModel.self) private var model
    @State private var lots: [Lot] = []
    @State private var loaded = false

    var body: some View {
        List {
            Intro(eyebrow: "Procesos de emisión", title: "Lotes",
                  text: "Sigue el progreso y consulta cada documento generado por el servidor.", icon: "square.stack.3d.up")
            Section {
                if loaded && lots.isEmpty { EmptyNote() }
                ForEach(lots) { lot in
                    NavigationLink(value: LotRef(id: lot.id)) {
                        VStack(alignment: .leading, spacing: 4) {
                            Text("\(lot.plantilla) · v\(lot.version)").font(.headline)
                            Text("\(lot.estado) · \(lot.exitosas)/\(lot.total) generados").font(.caption).foregroundStyle(.secondary)
                            ProgressView(value: min(max(lot.porcentaje / 100, 0), 1))
                        }
                    }
                }
            }
        }
        .navigationTitle("Lotes")
        .refreshable { await load() }
        .task { await load() }
    }

    private func load() async {
        guard let repo = model.repo else { return }
        await model.perform { lots = try await repo.lots(); loaded = true }
    }
}

struct LotDetailView: View {
    @Environment(AppModel.self) private var model
    let id: String
    @State private var lot: Lot?
    @State private var page = 1
    @State private var action: String?

    var body: some View {
        List {
            if let lot {
                Section("\(lot.plantilla) · \(lot.estado)") {
                    ProgressView(value: min(max(lot.porcentaje / 100, 0), 1)) {
                        Text(String(format: "%.0f%% · %d generados / %d", lot.porcentaje, lot.exitosas, lot.total))
                    }
                    InfoRow(label: "Pendientes", value: String(lot.pendientes))
                    InfoRow(label: "Procesando", value: String(lot.procesando))
                    InfoRow(label: "Fallidas", value: String(lot.fallidas))
                    InfoRow(label: "Canceladas", value: String(lot.canceladas))
                    Text("El servidor procesa el lote. Se actualiza cada 4 segundos.").font(.footnote).foregroundStyle(.secondary)
                }
                Section("Acciones") {
                    if lot.estado == "Procesando" { Button("Pausar lote") { action = "pausar" } }
                    if ["Preparado", "Pausado"].contains(lot.estado) { Button("Reanudar lote") { action = "reanudar" } }
                    if ["Preparado", "Procesando", "Pausado"].contains(lot.estado) { Button("Cancelar lote", role: .destructive) { action = "cancelar" } }
                    if lot.reintentables > 0 { Button("Reintentar errores") { action = "reintentar" } }
                }
                .disabled(model.busy)
                Section {
                    ForEach(lot.filas, id: \.fila) { row in
                        let content = VStack(alignment: .leading, spacing: 2) {
                            Text("Fila \(row.fila) · \(row.estado)").font(.subheadline.bold())
                            Text(row.nombre)
                            if let folio = row.folio { Text(folio).font(.caption) }
                            if let error = row.error { Text(error).font(.caption).foregroundStyle(.red) }
                        }
                        if let documentId = row.documentoId {
                            NavigationLink(value: DocumentRef(id: documentId)) { content }
                        } else {
                            content
                        }
                    }
                } header: {
                    Text("Filas")
                } footer: {
                    HStack {
                        Button("Anterior") { page -= 1; Task { await load() } }.disabled(model.busy || lot.pagina <= 1)
                        Spacer()
                        Text("\(lot.pagina)/\(max(lot.paginas, 1))")
                        Spacer()
                        Button("Siguiente") { page += 1; Task { await load() } }.disabled(model.busy || lot.pagina >= lot.paginas)
                    }
                    .buttonStyle(.bordered)
                }
            } else {
                EmptyNote(text: "Cargando lote…")
            }
        }
        .navigationTitle("Detalle del lote")
        .navigationBarTitleDisplayMode(.inline)
        .refreshable { await load() }
        .task(id: page) {
            await load()
            // Seguimiento periódico mientras la pantalla está visible; se detiene al salir.
            while !Task.isCancelled {
                try? await Task.sleep(nanoseconds: 4_000_000_000)
                if Task.isCancelled { break }
                if !model.busy {
                    let alive = await poll()
                    if !alive { break }
                }
            }
        }
        .alert(action.map { "\($0.prefix(1).uppercased())\($0.dropFirst()) lote" } ?? "",
               isPresented: Binding(get: { action != nil }, set: { if !$0 { action = nil } })) {
            Button("Volver", role: .cancel) { action = nil }
            Button("Confirmar") {
                let current = action
                action = nil
                if let current { Task { await run(current) } }
            }
        } message: {
            Text("La API confirma permisos y estado. Los documentos ya emitidos no se borran ni se cancelan por cancelar el lote.")
        }
    }

    private func load() async {
        guard let repo = model.repo else { return }
        await model.perform { lot = try await repo.lot(id, page: max(page, 1)) }
    }

    private func poll() async -> Bool {
        guard let repo = model.repo else { return false }
        do { lot = try await repo.lot(id, page: max(page, 1)); return true }
        catch is CancellationError { return false }
        catch { model.message = AppModel.userError(error); return false }
    }

    private func run(_ action: String) async {
        guard let repo = model.repo else { return }
        await model.perform(exclusive: true) { lot = try await repo.lotAction(id, action: action) }
    }
}
