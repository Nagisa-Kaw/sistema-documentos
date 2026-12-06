import SwiftUI

struct GenerationView: View {
    @Environment(AppModel.self) private var model
    @State private var publications: [Publication] = []
    @State private var loaded = false
    @State private var publication: Publication?
    @State private var values: [String: String] = [:]
    @State private var preparation: Preparation?
    @State private var confirming = false
    @State private var issued: Document?

    var body: some View {
        List {
            if model.emission != .available {
                pendingSection
            } else {
                Intro(eyebrow: "Nueva emisión", title: "De plantilla a documento",
                      text: "Selecciona una plantilla, completa los datos y revisa antes de confirmar.", icon: "plus.square.on.square")
                Section {
                    StatusBadge(text: preparation != nil ? "3 · Confirmar emisión" : publication != nil ? "2 · Completar datos" : "1 · Elegir plantilla")
                    Text("Emisión oficial desde plantilla publicada. La app no calcula folio, QR, firma ni PDF: los genera el servidor.")
                        .font(.footnote).foregroundStyle(.secondary)
                }
                Section("Plantillas publicadas") {
                    if loaded && publications.isEmpty { EmptyNote(text: "No hay publicaciones disponibles para tu cuenta.") }
                    ForEach(publications) { pub in
                        Button { select(pub) } label: {
                            HStack {
                                VStack(alignment: .leading) {
                                    Text(pub.tipoDocumento).font(.headline).foregroundStyle(.primary)
                                    Text("\(pub.plantilla) · v\(pub.version)").font(.caption).foregroundStyle(.secondary)
                                }
                                Spacer()
                                if publication?.id == pub.id { Image(systemName: "checkmark.circle.fill").foregroundStyle(Brand.primary) }
                            }
                        }
                        .disabled(model.busy)
                    }
                }
                if let pub = publication { form(pub) }
            }
        }
        .navigationTitle("Generar")
        .task { if !loaded { await load() } }
        .refreshable { await load() }
        .alert("Emitir documento", isPresented: $confirming) {
            Button("Volver", role: .cancel) {}
            Button("Confirmar") { Task { await issue() } }
        } message: {
            Text("Esta acción crea un documento real. Si se interrumpe, la app consultará al servidor para recuperar esta operación sin preparar otro documento.")
        }
        .navigationDestination(item: $issued) { DocumentDetailView(id: $0.id, initial: $0) }
        .interactiveDismissDisabled(model.busy)
        .navigationBarBackButtonHidden(model.busy) // No abandonar una emisión con respuesta incierta.
    }

    private var pendingSection: some View {
        Section("Emisión pendiente de confirmación") {
            Text(model.emission == .sending ? "Esperando confirmación del servidor."
                 : "La operación anterior puede haberse completado. No se puede preparar ni emitir otro documento hasta revisarla.")
            Text("El bloqueo se conserva al cerrar sesión y al reiniciar la aplicación. Puedes consultar documentos y solicitar la revisión de la emisión anterior.")
                .font(.footnote).foregroundStyle(.secondary)
            Button("Consultar emisión pendiente") {
                Task {
                    if let document = await model.recoverIfPending() { issued = document }
                    if model.emission == .available { await load() }
                }
            }
            .disabled(model.busy || model.emission != .unresolved)
        }
    }

    @ViewBuilder private func form(_ pub: Publication) -> some View {
        Section("\(pub.tipoDocumento) · datos") {
            ForEach(pub.variables.filter { !$0.automatica }, id: \.clave) { variable in
                VStack(alignment: .leading, spacing: 4) {
                    Text("\(variable.clave)\(variable.obligatoria ? " *" : "") · \(variable.tipo)").font(.caption).foregroundStyle(.secondary)
                    TextField(placeholder(variable), text: binding(variable.clave))
                        .keyboardType(variable.tipo.lowercased().hasPrefix("n") ? .decimalPad : .default)
                        .textInputAutocapitalization(variable.tipo.lowercased() == "texto" ? .sentences : .never)
                    if let d = variable.descripcion, !d.isEmpty { Text(d).font(.caption2).foregroundStyle(.secondary) }
                }
                .disabled(model.busy)
            }
            let automatic = pub.variables.filter(\.automatica).map(\.clave)
            if !automatic.isEmpty {
                Text("Automáticas: \(automatic.joined(separator: ", "))").font(.footnote).foregroundStyle(.secondary)
            }
            Button { Task { await prepare(pub) } } label: { Text("Revisar y preparar datos").frame(maxWidth: .infinity).bold() }
                .disabled(model.busy)
        }
        if preparation != nil {
            Section {
                ForEach(values.keys.sorted(), id: \.self) { key in InfoRow(label: key, value: values[key] ?? "") }
                Button { confirming = true } label: { Text("Confirmar emisión").frame(maxWidth: .infinity).bold() }
                    .buttonStyle(.borderedProminent)
                    .disabled(model.busy)
            } header: {
                Text("Revisión antes de emitir")
            } footer: {
                Text("Revisión de datos, no PDF oficial. El servidor valida la preparación y genera el PDF al confirmar.")
            }
        }
    }

    private func placeholder(_ v: Variable) -> String {
        switch v.tipo.lowercased() {
        case "fecha": "AAAA-MM-DD"
        case "booleano": "sí / no"
        case "numero", "número": "0"
        default: v.clave
        }
    }

    private func binding(_ key: String) -> Binding<String> {
        Binding(get: { values[key] ?? "" }, set: { values[key] = $0; preparation = nil })
    }

    private func select(_ pub: Publication) {
        guard !model.busy, model.emission == .available else { return }
        publication = pub
        preparation = nil
        values = Dictionary(uniqueKeysWithValues: pub.variables.filter { !$0.automatica }.map { ($0.clave, $0.valorPredeterminado ?? "") })
    }

    private func load() async {
        guard let repo = model.repo, model.emission == .available else { return }
        await model.perform {
            publications = try await repo.publications()
            loaded = true
        }
    }

    private func prepare(_ pub: Publication) async {
        guard let repo = model.repo else { return }
        await model.perform(exclusive: true) {
            let parsed = try GenerationValues.parse(pub.variables, values: values)
            preparation = try await repo.prepare(PrepareRequest(publicacionPlantillaId: pub.id, valores: parsed))
        }
    }

    private func issue() async {
        guard let repo = model.repo, let current = preparation else { return }
        await model.perform(exclusive: true) {
            let document = try await repo.confirm(ConfirmRequest(preparacionId: current.preparacionId))
            preparation = nil
            publication = nil
            values = [:]
            issued = document
        }
    }
}
