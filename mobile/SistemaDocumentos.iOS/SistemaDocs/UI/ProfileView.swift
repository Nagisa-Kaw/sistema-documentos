import SwiftUI

struct ProfileView: View {
    @Environment(AppModel.self) private var model
    let forced: Bool
    @State private var actual = ""
    @State private var nueva = ""
    @State private var confirmacion = ""
    @State private var confirmingLogout = false

    var body: some View {
        List {
            if let profile = model.profile {
                Section("Cuenta") {
                    HStack(spacing: 14) {
                        Circle().fill(Brand.primary.opacity(0.15)).frame(width: 52, height: 52)
                            .overlay(Text(profile.email.prefix(1).uppercased()).font(.title2.bold()).foregroundStyle(Brand.primary))
                        VStack(alignment: .leading) {
                            Text(profile.email).font(.headline)
                            Text(profile.roles.joined(separator: " · ")).font(.caption).foregroundStyle(.secondary)
                        }
                    }
                    Text(profile.institutionalScope).font(.footnote)
                }
                Section {
                    SecureField("Contraseña actual", text: $actual).textContentType(.password)
                    SecureField("Nueva contraseña", text: $nueva).textContentType(.newPassword)
                    SecureField("Confirmar contraseña", text: $confirmacion).textContentType(.newPassword)
                    Button("Actualizar contraseña") {
                        let (a, n, c) = (actual, nueva, confirmacion)
                        actual = ""; nueva = ""; confirmacion = ""
                        Task { await model.changePassword(actual: a, nueva: n, confirmacion: c) }
                    }
                    .disabled(model.busy || actual.isEmpty || nueva.isEmpty || confirmacion.isEmpty)
                } header: {
                    Text(forced ? "Cambio obligatorio" : "Cambiar contraseña")
                } footer: {
                    Text("Usa al menos 12 caracteres, mayúsculas, minúsculas, un número y un símbolo. La API confirma las reglas vigentes.")
                }
                Section {
                    Button("Cerrar sesión", role: .destructive) { confirmingLogout = true }.disabled(model.busy)
                }
            } else {
                EmptyNote(text: "Sin sesión. Vuelve a Inicio para ingresar.")
            }
        }
        .navigationTitle(forced ? "Actualizar contraseña" : "Perfil")
        .alert("Cerrar sesión", isPresented: $confirmingLogout) {
            Button("Volver", role: .cancel) {}
            Button("Confirmar", role: .destructive) { Task { await model.logout() } }
        } message: {
            Text("Se revocarán las sesiones de esta cuenta, también en otros dispositivos y Web. Se limpia la sesión local y la caché privada.")
        }
    }
}

struct SettingsView: View {
    @Environment(AppModel.self) private var model
    @AppStorage("apariencia") private var appearance = Appearance.system.rawValue
    @State private var connection: String?

    var body: some View {
        List {
            Section("Apariencia") {
                Picker("Tema", selection: $appearance) {
                    ForEach(Appearance.allCases) { Text($0.label).tag($0.rawValue) }
                }
                .pickerStyle(.inline).labelsHidden()
            }
            Section("Servicio institucional") {
                StatusBadge(text: model.repo == nil ? "Pendiente de activación" : "Servicio integrado")
                if let origin = AppConfiguration.apiOrigin { InfoRow(label: "Servidor", value: origin.host ?? "") }
                Text("No necesitas introducir direcciones ni instalar certificados para usar la versión institucional.")
                    .font(.footnote).foregroundStyle(.secondary)
                if let connection, !connection.isEmpty { Text(connection) }
                Button("Comprobar conexión") {
                    connection = nil
                    Task { connection = await model.checkConnection() }
                }
                .disabled(model.busy)
            }
            Section("Acerca de SistemaDocs") {
                InfoRow(label: "Versión", value: "iOS \(AppConfiguration.version)")
                Text("Tus permisos y tu institución determinan los documentos disponibles. Para recuperar tu cuenta, contacta con tu administrador.")
                    .font(.footnote).foregroundStyle(.secondary)
            }
        }
        .navigationTitle("Ajustes")
    }
}
