import SwiftUI

@main
struct SistemaDocsApp: App {
    @State private var model = AppModel()
    @AppStorage("apariencia") private var appearance = Appearance.system.rawValue

    var body: some Scene {
        WindowGroup {
            RootView()
                .environment(model)
                .tint(Brand.primary)
                .preferredColorScheme(Appearance(rawValue: appearance)?.scheme)
                .task { await model.start() }
        }
    }
}

enum Appearance: String, CaseIterable, Identifiable {
    case system, light, dark
    var id: String { rawValue }
    var label: String {
        switch self { case .system: "Según el sistema"; case .light: "Claro"; case .dark: "Oscuro" }
    }
    var scheme: ColorScheme? {
        switch self { case .system: nil; case .light: .light; case .dark: .dark }
    }
}

struct RootView: View {
    @Environment(AppModel.self) private var model

    var body: some View {
        content
            .id(model.sessionKey)
            .safeAreaInset(edge: .top, spacing: 0) { MessageBanner() }
            .overlay(alignment: .top) {
                if model.busy { ProgressView().progressViewStyle(.linear).tint(Brand.primary) }
            }
            .animation(.default, value: model.message)
    }

    @ViewBuilder private var content: some View {
        if !model.ready {
            VStack(spacing: 16) { BrandMark(); ProgressView() }
        } else if model.repo == nil {
            NotConfiguredView()
        } else if let profile = model.profile {
            if profile.mustChangePassword {
                NavigationStack { ProfileView(forced: true) }
            } else {
                MainTabs(profile: profile)
            }
        } else {
            NavigationStack { LoginView() }
        }
    }
}

struct MainTabs: View {
    let profile: Profile
    var body: some View {
        TabView {
            if profile.canRead {
                NavigationStack { DashboardView(stats: false).sharedDestinations() }
                    .tabItem { Label("Inicio", systemImage: "house") }
                NavigationStack { SearchView().sharedDestinations() }
                    .tabItem { Label("Documentos", systemImage: "doc.text.magnifyingglass") }
            }
            NavigationStack { ValidationView().sharedDestinations() }
                .tabItem { Label("Validar", systemImage: "qrcode.viewfinder") }
            NavigationStack { MoreView(profile: profile).sharedDestinations() }
                .tabItem { Label("Más", systemImage: "ellipsis.circle") }
        }
    }
}

struct MoreView: View {
    let profile: Profile
    var body: some View {
        List {
            if profile.canIssue {
                Section("Emisión") {
                    NavigationLink { GenerationView() } label: { Label("Generar documento", systemImage: "plus.square.on.square") }
                    NavigationLink { LotsView() } label: { Label("Lotes", systemImage: "square.stack.3d.up") }
                }
            }
            if profile.canRead || profile.canManageSigners {
                Section("Institución") {
                    if profile.canRead {
                        NavigationLink { DashboardView(stats: true) } label: { Label("Estadísticas", systemImage: "chart.bar") }
                    }
                    if profile.canManageSigners {
                        NavigationLink { SignersView() } label: { Label("Firmantes", systemImage: "signature") }
                    }
                }
            }
            Section("Cuenta") {
                NavigationLink { ProfileView(forced: false) } label: { Label("Perfil", systemImage: "person.crop.circle") }
                NavigationLink { SettingsView() } label: { Label("Ajustes", systemImage: "gearshape") }
            }
        }
        .navigationTitle("Más")
    }
}

struct NotConfiguredView: View {
    var body: some View {
        VStack(spacing: 16) {
            BrandMark()
            Text("Servicio pendiente de activación").font(.title3.bold())
            Text("Esta versión se compiló sin la dirección del servidor institucional (API_ORIGIN). Solicita a tu institución la versión habilitada de SistemaDocs.")
                .multilineTextAlignment(.center).foregroundStyle(.secondary)
        }
        .padding(32)
    }
}
