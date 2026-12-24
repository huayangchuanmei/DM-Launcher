import SwiftUI
import ImageIO
import UniformTypeIdentifiers

struct WardrobeItem: Codable, Identifiable {
    let id: UUID
    let name: String
    let cape: Bool
}

@MainActor final class WardrobeStore: ObservableObject {
    @Published private(set) var items: [WardrobeItem] = []
    private let folder = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
        .appendingPathComponent("DM/wardrobe", isDirectory: true)
    private var index: URL { folder.appendingPathComponent("index.json") }
    func file(_ item: WardrobeItem) -> URL { folder.appendingPathComponent(item.id.uuidString + ".png") }
    func load() {
        if let data = try? Data(contentsOf: index), let saved = try? JSONDecoder().decode([WardrobeItem].self, from: data) {
            items = saved
        }
    }
    func add(_ source: URL, cape: Bool) throws {
        let access = source.startAccessingSecurityScopedResource()
        defer { if access { source.stopAccessingSecurityScopedResource() } }
        let size = try source.resourceValues(forKeys: [.fileSizeKey]).fileSize ?? Int.max
        guard size <= 4 * 1024 * 1024, let image = CGImageSourceCreateWithURL(source as CFURL, nil),
              CGImageSourceGetType(image) as String? == "public.png",
              let properties = CGImageSourceCopyPropertiesAtIndex(image, 0, nil) as? [CFString: Any],
              let width = properties[kCGImagePropertyPixelWidth] as? Int,
              let height = properties[kCGImagePropertyPixelHeight] as? Int,
              width == 64, (cape ? height == 32 : (height == 32 || height == 64)),
              CGImageSourceCreateImageAtIndex(image, 0, nil) != nil else { throw CocoaError(.fileReadCorruptFile) }
        let item = WardrobeItem(id: UUID(), name: source.deletingPathExtension().lastPathComponent, cape: cape)
        try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
        try Data(contentsOf: source).write(to: file(item), options: .withoutOverwriting)
        do {
            let next = [item] + items
            try JSONEncoder().encode(next).write(to: index, options: .atomic)
            items = next
        } catch { try? FileManager.default.removeItem(at: file(item)); throw error }
    }
    func remove(_ item: WardrobeItem) throws {
        let next = items.filter { $0.id != item.id }
        try JSONEncoder().encode(next).write(to: index, options: .atomic)
        items = next
        try? FileManager.default.removeItem(at: file(item))
    }
    func apply(_ item: WardrobeItem, skin: WardrobeItem, cape: WardrobeItem?, profile: UUID,
               player: String, resources: ResourceStore) throws {
        guard player.range(of: #"^[A-Za-z0-9_]{1,16}$"#, options: .regularExpression) != nil,
              !skin.cape else { throw CocoaError(.fileWriteInvalidFileName) }
        let root = try resources.instanceDirectory(profile)
        let config = root.appendingPathComponent("CustomSkinLoader/CustomSkinLoader.json")
        let manager = FileManager.default
        var settings: [String: Any] = [:]
        if manager.fileExists(atPath: config.path) {
            let size = try config.resourceValues(forKeys: [.fileSizeKey]).fileSize ?? Int.max
            guard size <= 1024 * 1024, let json = try JSONSerialization.jsonObject(with: Data(contentsOf: config)) as? [String: Any]
            else { throw CocoaError(.fileReadCorruptFile) }
            settings = json
        }
        var local: [String: Any] = ["name": "DMLauncherLocal", "type": "Legacy", "skin": "LocalSkin/skins/{USERNAME}.png"]
        if cape != nil { local["cape"] = "LocalSkin/capes/{USERNAME}.png" }
        let old = settings["loadlist"] as? [[String: Any]] ?? []
        settings["loadlist"] = [local] + old.filter { $0["name"] as? String != "DMLauncherLocal" }
        func write(_ data: Data, to destination: URL) throws {
            try manager.createDirectory(at: destination.deletingLastPathComponent(), withIntermediateDirectories: true)
            if manager.fileExists(atPath: destination.path) {
                try manager.copyItem(at: destination, to: destination.appendingPathExtension(UUID().uuidString + ".dm-backup"))
            }
            try data.write(to: destination, options: .atomic)
        }
        try write(Data(contentsOf: file(skin)), to: root.appendingPathComponent("CustomSkinLoader/LocalSkin/skins/" + player + ".png"))
        if let cape {
            try write(Data(contentsOf: file(cape)), to: root.appendingPathComponent("CustomSkinLoader/LocalSkin/capes/" + player + ".png"))
        }
        try write(JSONSerialization.data(withJSONObject: settings, options: [.prettyPrinted, .sortedKeys]), to: config)
        try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
        try Data(contentsOf: file(skin)).write(to: folder.appendingPathComponent("active.png"), options: .atomic)
        UserDefaults.standard.set(player, forKey: "roomSkinPlayer")
    }
}

struct WardrobeView: View {
    @EnvironmentObject private var library: Library
    @Environment(\.dismiss) private var dismiss
    @StateObject private var wardrobe = WardrobeStore()
    @StateObject private var resources = ResourceStore()
    @StateObject private var modrinth = ModrinthService()
    @State private var selected: UUID?
    @State private var player = "Steve"
    @State private var capeID: UUID?
    @State private var importing = false
    @State private var importingCape = false
    @State private var busy = false
    @State private var message: String?
    private var profile: Profile? { library.profiles.first { $0.id == library.selected } }
    var body: some View {
        NavigationStack {
            Form {
                Section("角色") {
                    TextField("游戏内玩家名称", text: $player).textInputAutocapitalization(.never).autocorrectionDisabled()
                    Picker("实例", selection: $library.selected) {
                        Text("选择实例").tag(UUID?.none)
                        ForEach(library.profiles) { Text($0.name).tag(Optional($0.id)) }
                    }
                    Picker("披风", selection: $capeID) {
                        Text("无披风").tag(UUID?.none)
                        ForEach(wardrobe.items.filter(\.cape)) { Text($0.name).tag(Optional($0.id)) }
                    }
                }
                Section("本地衣柜") {
                    if let item = wardrobe.items.first(where: { $0.id == selected && !$0.cape }) {
                        SkinPreview(url: wardrobe.file(item)).frame(height: 200)
                        Text("拖动可旋转预览").font(.caption).foregroundStyle(.secondary)
                    }
                    Button("导入皮肤 PNG") { importingCape = false; importing = true }
                    Button("导入披风 PNG") { importingCape = true; importing = true }
                    ForEach(wardrobe.items.filter { !$0.cape }) { item in
                        HStack {
                            if let image = UIImage(contentsOfFile: wardrobe.file(item).path),
                               let cg = image.cgImage, let face = cg.cropping(to: CGRect(x: 8, y: 8, width: 8, height: 8)) {
                                Image(uiImage: UIImage(cgImage: face)).resizable().interpolation(.none).frame(width: 40, height: 40)
                            }
                            Button(item.name) { selected = item.id }
                            Spacer()
                            if selected == item.id { Image(systemName: "checkmark") }
                        }
                    }
                    .onDelete { indices in
                        let skins = wardrobe.items.filter { !$0.cape }
                        for index in indices {
                            do { try wardrobe.remove(skins[index]) }
                            catch { message = error.localizedDescription }
                        }
                    }
                }
                Section {
                    Button("应用到实例") { apply() }
                        .disabled(busy || selected == nil || profile?.loader == nil ||
                            player.range(of: #"^[A-Za-z0-9_]{1,16}$"#, options: .regularExpression) == nil)
                    if busy { ProgressView("正在配置皮肤组件") }
                    Text("需要带模组加载器的实例。玩家名称须与游戏内账号一致。")
                        .font(.caption).foregroundStyle(.secondary)
                }
            }
            .navigationTitle("角色衣柜")
            .toolbar { ToolbarItem(placement: .cancellationAction) { Button("关闭") { dismiss() } } }
            .onAppear { wardrobe.load(); player = library.player }
            .fileImporter(isPresented: $importing, allowedContentTypes: [.png]) { result in
                do { try wardrobe.add(result.get(), cape: importingCape) }
                catch { message = error.localizedDescription }
            }
            .alert("衣柜", isPresented: Binding(get: { message != nil }, set: { if !$0 { message = nil } })) {
                Button("确定") { message = nil }
            } message: { Text(message ?? "") }
        }
    }
    private func apply() {
        guard let profile, let skin = wardrobe.items.first(where: { $0.id == selected && !$0.cape }) else { return }
        let cape = wardrobe.items.first { $0.id == capeID && $0.cape }
        busy = true
        Task {
            defer { busy = false }
            do {
                let mods = try resources.directory(profile.id, .mods)
                let existing = try FileManager.default.contentsOfDirectory(at: mods, includingPropertiesForKeys: nil)
                    .filter { $0.lastPathComponent.lowercased().contains("customskinloader") && $0.pathExtension.lowercased() == "jar" }
                guard existing.count <= 1 else { throw CocoaError(.fileWriteFileExists) }
                if existing.isEmpty {
                    let game = profile.baseVersion ?? profile.version
                    await modrinth.search("CustomSkinLoader", game: game, loader: profile.loader)
                    guard let project = modrinth.projects.first(where: { $0.title.lowercased() == "customskinloader" }) else {
                        throw CocoaError(.fileReadNoSuchFile)
                    }
                    await modrinth.loadVersions(project, game: game, loader: profile.loader)
                    guard let version = modrinth.versions.first,
                          let file = version.files.first(where: { $0.primary }) ?? version.files.first else {
                        throw CocoaError(.fileReadNoSuchFile)
                    }
                    await modrinth.install(file, version: version, profile: profile.id, store: resources,
                                           game: game, loader: profile.loader)
                    if let error = modrinth.error { throw NSError(domain: "DM.Wardrobe", code: 1, userInfo: [NSLocalizedDescriptionKey: error]) }
                }
                try wardrobe.apply(skin, skin: skin, cape: cape, profile: profile.id, player: player, resources: resources)
                message = "外观已写入实例，下次启动游戏时生效。"
            } catch { message = error.localizedDescription }
        }
    }
}
