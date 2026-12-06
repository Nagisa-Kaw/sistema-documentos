import SwiftUI

struct SignersView: View {
    @Environment(AppModel.self) private var model
    @State private var signers: [Signer] = []
    @State private var loaded = false
    @State private var filter = ""

    private var visible: [Signer] {
        filter.isEmpty ? signers : signers.filter {
            "\($0.nombreCompleto) \($0.cargo) \($0.institucion)".localizedCaseInsensitiveContains(filter)
        }
    }

    var body: some View {
        List {
            if loaded && visible.isEmpty { EmptyNote() }
            ForEach(visible) { signer in
                NavigationLink {
                    SignerDetailView(signer: signer) { updated in
                        if let index = signers.firstIndex(where: { $0.id == updated.id }) { signers[index] = updated }
                    }
                } label: {
                    VStack(alignment: .leading, spacing: 2) {
                        Text(signer.nombreCompleto).font(.headline)
                        Text("\(signer.cargo) · \(signer.institucion)").font(.caption).foregroundStyle(.secondary)
                        Text(signer.activo ? "Activo" : "Inactivo").font(.caption2).foregroundStyle(signer.activo ? Brand.secondary : .secondary)
                    }
                }
            }
        }
        .searchable(text: $filter, prompt: "Firmante, cargo o institución")
        .navigationTitle("Firmantes")
        .refreshable { await load() }
        .task { if !loaded { await load() } }
    }

    private func load() async {
        guard let repo = model.repo else { return }
        await model.perform { signers = try await repo.signers(); loaded = true }
    }
}

struct SignerDetailView: View {
    @Environment(AppModel.self) private var model
    @State var signer: Signer
    let onChange: (Signer) -> Void
    @State private var confirming = false
    @State private var image: UIImage?

    init(signer: Signer, onChange: @escaping (Signer) -> Void) {
        _signer = State(initialValue: signer)
        self.onChange = onChange
    }

    var body: some View {
        List {
            Section(signer.nombreCompleto) {
                InfoRow(label: "Cargo", value: signer.cargo)
                InfoRow(label: "Institución", value: signer.institucion)
                InfoRow(label: "Estado", value: "\(signer.activo ? "Activo" : "Inactivo") · \(signer.vigente ? "Vigente" : "No vigente")")
                Button(signer.activo ? "Desactivar firmante" : "Activar firmante", role: signer.activo ? .destructive : nil) { confirming = true }
                    .disabled(model.busy)
            }
            Section {
                if signer.firmas.isEmpty { EmptyNote(text: "Sin imágenes registradas.") }
                ForEach(signer.firmas) { firma in
                    Button("Ver firma v\(firma.numero)") { Task { await show(firma.id, seal: false) } }
                    if firma.tieneSello { Button("Ver sello v\(firma.numero)") { Task { await show(firma.id, seal: true) } } }
                }
                if let image {
                    Image(uiImage: image).resizable().scaledToFit().frame(maxHeight: 300)
                        .accessibilityLabel("Recurso privado del firmante")
                }
            } header: {
                Text("Firma / sello privados")
            } footer: {
                Text("Esta gestión no modifica las firmas aplicadas a documentos históricos. Versiones y reemplazos avanzados permanecen en Web.")
            }
            .disabled(model.busy)
        }
        .navigationTitle("Detalle del firmante")
        .navigationBarTitleDisplayMode(.inline)
        .alert("Cambiar estado", isPresented: $confirming) {
            Button("Volver", role: .cancel) {}
            Button("Confirmar") { Task { await toggle() } }
        } message: {
            Text("La API aplicará las reglas del firmante. No modifica los documentos históricos.")
        }
    }

    private func toggle() async {
        guard let repo = model.repo else { return }
        await model.perform(exclusive: true) {
            signer = try await repo.signerState(signer.id, active: !signer.activo)
            onChange(signer)
        }
    }

    private func show(_ id: Int64, seal: Bool) async {
        guard let repo = model.repo else { return }
        await model.perform {
            let data = try await repo.signatureImage(id, seal: seal)
            guard let decoded = UIImage(data: data), decoded.size.width * decoded.scale <= 8000,
                  decoded.size.height * decoded.scale <= 8000 else { throw InputError("Dimensiones no admitidas.") }
            image = decoded
        }
    }
}
