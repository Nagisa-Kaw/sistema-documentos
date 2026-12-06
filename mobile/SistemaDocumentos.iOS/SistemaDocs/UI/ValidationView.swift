import SwiftUI
import PhotosUI
import AVFoundation
import CoreImage

struct ValidationView: View {
    @Environment(AppModel.self) private var model
    @State private var value = ""
    @State private var kind = Kind.code
    @State private var scanning = false
    @State private var photo: PhotosPickerItem?
    @State private var result: Validation?

    enum Kind: String, CaseIterable, Identifiable {
        case code, qr, folio
        var id: String { rawValue }
        var label: String { switch self { case .code: "Código"; case .qr: "URL QR"; case .folio: "Folio" } }
        var placeholder: String {
            switch self { case .code: "Código de validación"; case .qr: "URL completa del QR"; case .folio: "Folio (consulta autorizada)" }
        }
    }

    private var kinds: [Kind] { model.profile?.canRead == true ? Kind.allCases : [.code, .qr] }

    var body: some View {
        List {
            Intro(eyebrow: "Confianza verificable", title: "Valida un documento",
                  text: "Escanea el QR o escribe su código para consultar el estado oficial.", icon: "qrcode.viewfinder")
            Section {
                Button { scanning = true } label: { Label("Escanear QR con la cámara", systemImage: "camera.viewfinder") }
                PhotosPicker(selection: $photo, matching: .images) { Label("Leer QR desde una foto", systemImage: "photo") }
            } footer: {
                Text("El QR solo identifica el documento. La API confirma su estado; no se abren enlaces externos.")
            }
            .disabled(model.busy)

            Section {
                Picker("Tipo", selection: $kind) { ForEach(kinds) { Text($0.label).tag($0) } }
                    .pickerStyle(.segmented)
                TextField(kind.placeholder, text: $value)
                    .textInputAutocapitalization(.never).autocorrectionDisabled()
                Button { Task { await validate(value, kind) } } label: { Text("Consultar").frame(maxWidth: .infinity).bold() }
                    .disabled(model.busy || value.trimmingCharacters(in: .whitespaces).isEmpty)
            } header: {
                Text("Consulta manual")
            } footer: {
                if model.profile == nil {
                    Text("Sin sesión se admiten código y QR seguro. El folio no se ofrece como búsqueda pública.")
                }
            }

            if let result { ValidationResultSection(result: result) }
        }
        .navigationTitle("Validar")
        .sheet(isPresented: $scanning) {
            QrScannerSheet { text in
                scanning = false
                value = text; kind = .qr
                Task { await validate(text, .qr) }
            }
        }
        .onChange(of: photo) { _, item in
            guard let item else { return }
            Task { await readPhoto(item) }
        }
    }

    private func validate(_ text: String, _ kind: Kind) async {
        guard let repo = model.repo else { return }
        result = nil
        await model.perform {
            switch kind {
            case .qr: result = try await repo.validationQr(text)
            case .folio: result = try await repo.validationFolio(text)
            case .code: result = try await repo.validationCode(text)
            }
        }
    }

    private func readPhoto(_ item: PhotosPickerItem) async {
        defer { photo = nil }
        guard let data = try? await item.loadTransferable(type: Data.self), data.count <= 20 * 1024 * 1024,
              let image = CIImage(data: data),
              let detector = CIDetector(ofType: CIDetectorTypeQRCode, context: nil, options: [CIDetectorAccuracy: CIDetectorAccuracyHigh]),
              let text = detector.features(in: image).compactMap({ ($0 as? CIQRCodeFeature)?.messageString }).first else {
            model.message = "No se encontró un código QR legible en la imagen."
            return
        }
        value = text; kind = .qr
        await validate(text, .qr)
    }
}

struct ValidationResultSection: View {
    let result: Validation
    var body: some View {
        Section {
            HStack(spacing: 12) {
                Image(systemName: result.esValido ? "checkmark.seal.fill" : "xmark.octagon.fill")
                    .font(.largeTitle).foregroundStyle(result.esValido ? Brand.secondary : .red)
                VStack(alignment: .leading) {
                    Text(result.esValido ? "Documento válido" : "Documento no válido").font(.headline)
                    Text(result.resultado).font(.subheadline).foregroundStyle(.secondary)
                }
            }
            if let v = result.folio { InfoRow(label: "Folio", value: v) }
            if let v = result.estado { InfoRow(label: "Estado", value: v) }
            if let v = result.institucion { InfoRow(label: "Institución", value: v) }
            if let v = result.tipoDocumento { InfoRow(label: "Tipo", value: v) }
            if let v = result.emitidoEn { InfoRow(label: "Emisión", value: DocumentDetailView.date(v)) }
            if let v = result.venceEl { InfoRow(label: "Vigencia", value: DocumentDetailView.date(v)) }
        } header: {
            Text("Resultado")
        } footer: {
            Text("Solo se muestra la información pública que permite la API.")
        }
    }
}

struct ValidationResultView: View {
    let result: Validation
    var body: some View {
        List { ValidationResultSection(result: result) }.navigationTitle("Validación")
    }
}

// MARK: - Cámara

struct QrScannerSheet: View {
    let onCode: (String) -> Void
    @Environment(\.dismiss) private var dismiss
    @State private var access = AVCaptureDevice.authorizationStatus(for: .video)

    var body: some View {
        NavigationStack {
            ZStack {
                Color.black.ignoresSafeArea()
                switch access {
                case .authorized:
                    QrCameraView(onCode: onCode).ignoresSafeArea()
                    RoundedRectangle(cornerRadius: 24).stroke(.white, lineWidth: 3).frame(width: 250, height: 250)
                case .notDetermined:
                    ProgressView().tint(.white)
                default:
                    VStack(spacing: 12) {
                        Image(systemName: "camera.fill").font(.largeTitle)
                        Text("Permite el acceso a la cámara en Ajustes › SistemaDocs para escanear el QR.")
                            .multilineTextAlignment(.center)
                        Button("Abrir Ajustes") {
                            if let url = URL(string: UIApplication.openSettingsURLString) { UIApplication.shared.open(url) }
                        }
                        .buttonStyle(.borderedProminent)
                    }
                    .foregroundStyle(.white).padding(32)
                }
            }
            .navigationTitle("Escanear QR")
            .navigationBarTitleDisplayMode(.inline)
            .toolbarColorScheme(.dark, for: .navigationBar)
            .toolbar { Button("Cerrar") { dismiss() } }
            .task {
                if access == .notDetermined {
                    _ = await AVCaptureDevice.requestAccess(for: .video)
                    access = AVCaptureDevice.authorizationStatus(for: .video)
                }
            }
        }
    }
}

private struct QrCameraView: UIViewControllerRepresentable {
    let onCode: (String) -> Void
    func makeUIViewController(context: Context) -> QrCameraController {
        let controller = QrCameraController()
        controller.onCode = onCode
        return controller
    }
    func updateUIViewController(_ controller: QrCameraController, context: Context) {}
}

final class QrCameraController: UIViewController, AVCaptureMetadataOutputObjectsDelegate {
    var onCode: ((String) -> Void)?
    private let session = AVCaptureSession()
    private let queue = DispatchQueue(label: "sistemadocs.camera")
    private var preview: AVCaptureVideoPreviewLayer?
    private var delivered = false

    override func viewDidLoad() {
        super.viewDidLoad()
        view.backgroundColor = .black
        guard let device = AVCaptureDevice.default(for: .video),
              let input = try? AVCaptureDeviceInput(device: device), session.canAddInput(input) else { return }
        session.addInput(input)
        let output = AVCaptureMetadataOutput()
        guard session.canAddOutput(output) else { return }
        session.addOutput(output)
        output.setMetadataObjectsDelegate(self, queue: .main)
        output.metadataObjectTypes = output.availableMetadataObjectTypes.contains(.qr) ? [.qr] : []
        let layer = AVCaptureVideoPreviewLayer(session: session)
        layer.videoGravity = .resizeAspectFill
        view.layer.addSublayer(layer)
        preview = layer
    }

    override func viewDidLayoutSubviews() {
        super.viewDidLayoutSubviews()
        preview?.frame = view.bounds
    }

    override func viewWillAppear(_ animated: Bool) {
        super.viewWillAppear(animated)
        let session = session
        queue.async { if !session.isRunning { session.startRunning() } }
    }

    override func viewWillDisappear(_ animated: Bool) {
        super.viewWillDisappear(animated)
        let session = session
        queue.async { if session.isRunning { session.stopRunning() } }
    }

    nonisolated func metadataOutput(_ output: AVCaptureMetadataOutput, didOutput metadataObjects: [AVMetadataObject],
                                    from connection: AVCaptureConnection) {
        let text = metadataObjects.compactMap { ($0 as? AVMetadataMachineReadableCodeObject)?.stringValue }.first
        // El delegado se registró en la cola principal.
        MainActor.assumeIsolated {
            guard !delivered, let text, !text.isEmpty else { return }
            delivered = true
            UINotificationFeedbackGenerator().notificationOccurred(.success)
            onCode?(text)
        }
    }
}
