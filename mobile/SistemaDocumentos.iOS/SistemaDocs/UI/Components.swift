import SwiftUI

enum Brand {
    static let primary = Color(red: 0x25 / 255, green: 0x55 / 255, blue: 0xA3 / 255)
    static let secondary = Color(red: 0x00 / 255, green: 0x6B / 255, blue: 0x61 / 255)
}

/// Referencias de navegación compartidas por todas las pestañas.
struct DocumentRef: Hashable { let id: Int64 }
struct LotRef: Hashable { let id: String }

extension View {
    /// Destinos comunes: detalle documental y detalle de lote desde cualquier lista.
    func sharedDestinations() -> some View {
        navigationDestination(for: DocumentRef.self) { DocumentDetailView(id: $0.id) }
            .navigationDestination(for: LotRef.self) { LotDetailView(id: $0.id) }
    }
}

struct BrandMark: View {
    var size: CGFloat = 64
    var body: some View {
        RoundedRectangle(cornerRadius: size * 0.3)
            .fill(Brand.primary)
            .frame(width: size, height: size)
            .overlay(Image(systemName: "doc.text.fill").font(.system(size: size * 0.45)).foregroundStyle(.white))
            .accessibilityHidden(true)
    }
}

struct Intro: View {
    let eyebrow: String
    let title: String
    let text: String
    var icon = "doc.text"
    var body: some View {
        VStack(alignment: .leading, spacing: 8) {
            Label(eyebrow.uppercased(), systemImage: icon).font(.caption.weight(.semibold)).foregroundStyle(Brand.secondary)
            Text(title).font(.title2.bold())
            Text(text).font(.subheadline).foregroundStyle(.secondary)
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .listRowBackground(Color.clear)
        .listRowInsets(EdgeInsets(top: 8, leading: 4, bottom: 8, trailing: 4))
    }
}

struct StatusBadge: View {
    let text: String
    var body: some View {
        Text(text).font(.caption.weight(.semibold))
            .padding(.horizontal, 10).padding(.vertical, 4)
            .background(Capsule().fill(Brand.secondary.opacity(0.15)))
            .foregroundStyle(Brand.secondary)
    }
}

struct EmptyNote: View {
    var text = "Sin resultados. Actualiza o revisa los filtros."
    var body: some View {
        VStack(spacing: 10) {
            Image(systemName: "doc.text").font(.largeTitle).foregroundStyle(.tertiary)
            Text(text).font(.subheadline).foregroundStyle(.secondary).multilineTextAlignment(.center)
        }
        .frame(maxWidth: .infinity).padding(.vertical, 16)
    }
}

struct InfoRow: View {
    let label: String
    let value: String
    var body: some View {
        LabeledContent(label) { Text(value).multilineTextAlignment(.trailing).textSelection(.enabled) }
    }
}

struct SearchRowView: View {
    let row: SearchRow
    var body: some View {
        VStack(alignment: .leading, spacing: 4) {
            HStack { Text(row.folio).font(.headline); Spacer(); StatusBadge(text: row.estado) }
            if let nombre = row.nombre, !nombre.isEmpty { Text(nombre) }
            Text("\(row.tipo) · \(row.institucion)").font(.caption).foregroundStyle(.secondary)
            Text(String(row.fechaUtc.prefix(10))).font(.caption2).foregroundStyle(.secondary)
        }
        .padding(.vertical, 2)
    }
}

/// Aviso superior con el último mensaje de la app (errores y confirmaciones).
struct MessageBanner: View {
    @Environment(AppModel.self) private var model
    var body: some View {
        if let message = model.message {
            HStack(alignment: .top, spacing: 12) {
                Image(systemName: "info.circle.fill").foregroundStyle(Brand.primary)
                Text(message).font(.subheadline).frame(maxWidth: .infinity, alignment: .leading)
                Button("Entendido") { model.message = nil }.font(.subheadline.bold())
            }
            .padding(12)
            .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 14))
            .padding(.horizontal).padding(.top, 4)
            .accessibilityElement(children: .combine)
            .transition(.move(edge: .top).combined(with: .opacity))
        }
    }
}
