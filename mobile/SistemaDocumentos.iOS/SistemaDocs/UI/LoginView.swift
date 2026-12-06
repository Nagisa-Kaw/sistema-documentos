import SwiftUI

struct LoginView: View {
    @Environment(AppModel.self) private var model
    // La contraseña nunca se guarda en el estado restaurable de la escena.
    @State private var email = ""
    @State private var password = ""
    @FocusState private var focus: Field?
    private enum Field { case email, password }

    var body: some View {
        Form {
            Section {
                VStack(alignment: .leading, spacing: 16) {
                    BrandMark()
                    Intro(eyebrow: "SistemaDocs · iOS", title: "Tus documentos.\nSiempre a tu alcance.",
                          text: "Consulta, genera y valida documentos con el respaldo de tu institución.")
                }
            }
            .listRowBackground(Color.clear)

            Section {
                TextField("Correo", text: $email)
                    .textContentType(.username).keyboardType(.emailAddress)
                    .textInputAutocapitalization(.never).autocorrectionDisabled()
                    .focused($focus, equals: .email).submitLabel(.next)
                    .onSubmit { focus = .password }
                SecureField("Contraseña", text: $password)
                    .textContentType(.password)
                    .focused($focus, equals: .password).submitLabel(.go)
                    .onSubmit(signIn)
                Button(action: signIn) {
                    Text("Entrar").frame(maxWidth: .infinity).bold()
                }
                .disabled(model.busy || email.isEmpty || password.isEmpty)
            } header: {
                Text("Iniciar sesión")
            } footer: {
                Text("Usa la cuenta que te proporcionó tu institución.")
            }

            Section {
                NavigationLink {
                    ValidationView()
                } label: {
                    Label("Consultar documento sin iniciar sesión", systemImage: "qrcode.viewfinder")
                }
                NavigationLink { SettingsView() } label: { Label("Ajustes", systemImage: "gearshape") }
            } footer: {
                Label("Conexión segura · Acceso institucional", systemImage: "lock.fill").font(.caption)
            }
        }
        .navigationTitle("SistemaDocs")
        .navigationBarTitleDisplayMode(.inline)
    }

    private func signIn() {
        guard !model.busy, !email.isEmpty, !password.isEmpty else { return }
        let (e, p) = (email, password)
        password = ""
        focus = nil
        Task { await model.login(email: e, password: p) }
    }
}
