import SwiftUI

struct AppearancePicker: View {
    @EnvironmentObject var library: Library
    @Environment(\.dismiss) private var dismiss
    private let columns = [GridItem(.adaptive(minimum: 135), spacing: 12)]
    var body: some View {
        NavigationStack {
            ScrollView {
                LazyVGrid(columns: columns, spacing: 12) {
                    ForEach(LauncherTheme.presets, id: \.rawValue) { theme in
                        Button {
                            library.theme = theme.rawValue
                        } label: {
                            VStack(alignment: .leading, spacing: 6) {
                                let thumbnail = theme.image.replacingOccurrences(of: ".webp", with: "-thumb.webp")
                                if let image = UIImage(named: thumbnail) ?? UIImage(named: theme.image) {
                                    Image(uiImage: image).resizable().scaledToFill()
                                        .frame(height: 84).clipped()
                                }
                                HStack {
                                    Text(theme.rawValue).font(.caption)
                                    Spacer()
                                    if library.theme == theme.rawValue { Image(systemName: "checkmark.circle.fill") }
                                }.padding(.horizontal, 8).padding(.bottom, 8)
                            }
                            .background(.thinMaterial, in: RoundedRectangle(cornerRadius: 10))
                            .clipShape(RoundedRectangle(cornerRadius: 10))
                        }.buttonStyle(.plain)
                    }
                }.padding()
            }
            .navigationTitle("主题与颜色")
            .toolbar { ToolbarItem(placement: .confirmationAction) { Button("完成") { dismiss() } } }
        }
    }
}

struct DiagnosticsView: View {
    @EnvironmentObject var library: Library
    @Environment(\.dismiss) private var dismiss
    let launch: () -> Void
    @State private var checks: [(String, Bool)] = []
    private func inspect() {
        let fm = FileManager.default
        var result: [(String, Bool)] = []
        let jvm = Bundle.main.bundleURL.appendingPathComponent(
            "java_runtimes/java-8-openjdk/lib/server/libjvm.dylib")
        result.append(("Java 8 运行库存在", fm.fileExists(atPath: jvm.path)))
        if let profile = library.profiles.first(where: { $0.id == library.selected }) {
            result.append(("已选择实例", true))
            if let root = getenv("GAME_DIR") {
                let version = URL(fileURLWithPath: String(cString: root)).appendingPathComponent("versions")
                    .appendingPathComponent(profile.version).appendingPathComponent(profile.version + ".json")
                result.append(("版本配置已下载", fm.fileExists(atPath: version.path)))
            }
        } else { result.append(("已选择实例", false)) }
        checks = result
    }
    var body: some View {
        NavigationStack {
            Form {
                ForEach(Array(checks.enumerated()), id: \.offset) { _, item in
                    Label(item.0, systemImage: item.1 ? "checkmark.circle" : "exclamationmark.circle")
                        .foregroundStyle(item.1 ? Color.green : Color.orange)
                }
                Button("重新检测") { inspect() }
                Button("启动并检查游戏下载") { launch(); dismiss() }.disabled(library.selected == nil)
                Text("文件存在性检查无法验证运行库签名或游戏兼容性。")
                    .font(.caption).foregroundStyle(.secondary)
            }
            .navigationTitle("检测与修复")
            .toolbar { ToolbarItem(placement: .cancellationAction) { Button("关闭") { dismiss() } } }
            .onAppear { inspect() }
        }
    }
}
