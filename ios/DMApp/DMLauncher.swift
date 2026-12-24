import SwiftUI
import UniformTypeIdentifiers

struct Profile: Identifiable, Codable {
    var id = UUID()
    var name: String
    var version: String
    var favorite: Bool? = nil
    var baseVersion: String? = nil
    var loader: String? = nil
    var loaderVersion: String? = nil
}

enum LauncherTheme: String, CaseIterable {
    case grass = "草地", night = "夜空", cat = "午后小猫", seaside = "海边假日"
    case spring = "春日漫游", meadow = "晨光草甸", cream = "奶油云岛", block = "积木远征"
    case space = "深空补给站", dusk = "青山入暮", fox = "狐狸守夜", camp = "第一夜营地"
    case rain = "雨夜小站", sea = "海底邮局", polar = "极地木屋", cottage = "午后猫屋"
    case mountain = "青山初晴", steel = "钢铁哨兵"
    case ember = "余烬誓约", sword = "赤衣剑客"
    static var presets: [Self] { [.spring, .meadow, .cream, .block, .space, .dusk, .fox, .camp,
                                  .rain, .sea, .polar, .cottage, .seaside, .mountain, .steel, .ember, .sword] }
    var image: String {
        switch self {
        case .grass: return "meadow.png"
        case .night: return "deep-space-station.webp"
        case .cat: return "afternoon-cat-cottage.webp"
        case .seaside: return "seaside-holiday.webp"
        case .spring: return "spring.png"
        case .meadow: return "meadow-morning.webp"
        case .cream: return "cream-cloud-island.webp"
        case .block: return "blockland-expedition.webp"
        case .space: return "deep-space-station.webp"
        case .dusk: return "mountains-at-dusk.webp"
        case .fox: return "fox-at-dusk.webp"
        case .camp: return "first-night-camp.webp"
        case .rain: return "rainy-night-station.webp"
        case .sea: return "undersea-post-office.webp"
        case .polar: return "polar-cabin.webp"
        case .cottage: return "afternoon-cat-cottage.webp"
        case .mountain: return "green-mountains-morning.webp"
        case .steel: return "steel-sentinel.webp"
        case .ember: return "ember-oath.webp"
        case .sword: return "red-robed-sword-hero.webp"
        }
    }
    var colors: (accent: UInt32, surface: UInt32, dark: Bool) {
        switch self {
        case .grass, .spring: return (0x347365, 0xFCF9E9, false)
        case .meadow: return (0x386A48, 0xF7FAEF, false)
        case .cream: return (0x32766B, 0xFFF9EF, false)
        case .block: return (0x286E61, 0xF5FAEF, false)
        case .night, .space: return (0x71DCEC, 0x102335, true)
        case .dusk: return (0xF2BE86, 0x183236, true)
        case .fox: return (0xEAAF70, 0x172C29, true)
        case .camp: return (0xD5AD6E, 0x263126, true)
        case .rain: return (0xF0BC7A, 0x142438, true)
        case .sea: return (0x116E79, 0xEEFCF8, false)
        case .polar: return (0x326895, 0xF3F8FF, false)
        case .cat, .cottage: return (0x886044, 0xFFF8ED, false)
        case .seaside: return (0x246B8E, 0xF1FAFF, false)
        case .mountain: return (0x356B62, 0xF5F8EF, false)
        case .steel: return (0x79DCEE, 0x142334, true)
        case .ember: return (0xF0B37B, 0x302322, true)
        case .sword: return (0xEFBCA2, 0x30282A, true)
        }
    }
}

extension Color {
    init(dmRGB value: UInt32) {
        self.init(red: Double((value >> 16) & 255) / 255,
                  green: Double((value >> 8) & 255) / 255, blue: Double(value & 255) / 255)
    }
}

final class Library: ObservableObject {
    @Published var profiles: [Profile] = [] { didSet { save() } }
    @Published var player: String = UserDefaults.standard.string(forKey: "player") ?? "Steve" {
        didSet { UserDefaults.standard.set(player, forKey: "player") }
    }
    @Published var theme: String = UserDefaults.standard.string(forKey: "theme") ?? "奶油云岛" {
        didSet { UserDefaults.standard.set(theme, forKey: "theme") }
    }
    @Published var selected: UUID? = UserDefaults.standard.string(forKey: "selected").flatMap(UUID.init(uuidString:)) {
        didSet { UserDefaults.standard.set(selected?.uuidString, forKey: "selected") }
    }
    init() {
        if let data = UserDefaults.standard.data(forKey: "profiles"),
           let saved = try? JSONDecoder().decode([Profile].self, from: data) { profiles = saved }
    }
    private func save() {
        if let data = try? JSONEncoder().encode(profiles) { UserDefaults.standard.set(data, forKey: "profiles") }
    }
}

#if !DM_HOST
@main struct DMLauncher: App {
    @StateObject private var library = Library()
    @StateObject private var account = MicrosoftAccount()
    @StateObject private var transport = EasyTierTransport()
    @StateObject private var roomHost = RoomHost()
    var body: some Scene {
        WindowGroup {
            LauncherView().environmentObject(library).environmentObject(account)
                .environmentObject(transport).environmentObject(roomHost)
        }
    }
}
#endif

struct LauncherView: View {
    @EnvironmentObject var library: Library
    @EnvironmentObject var account: MicrosoftAccount
    var nativeLaunch: ((String, String, String, Int32) -> Void)? = nil
    var nativeInstall: ((String) -> Void)? = nil
    var nativeAccount: (() -> Void)? = nil
    init(nativeLaunch: ((String, String, String, Int32) -> Void)? = nil, nativeInstall: ((String) -> Void)? = nil,
         nativeAccount: (() -> Void)? = nil) {
        self.nativeLaunch = nativeLaunch
        self.nativeInstall = nativeInstall
        self.nativeAccount = nativeAccount
    }
    @StateObject private var catalog = VersionCatalog()
    @StateObject private var gameFiles = GameFiles()
    @EnvironmentObject private var transport: EasyTierTransport
    @EnvironmentObject private var roomHost: RoomHost
    @State private var preparation: Task<Void, Never>?
    @State private var catalogOpen = false
    @State private var metadataBusy = false
    @State private var page = "启动"
    @State private var adding = false
    @State private var loaderOpen = false
    @State private var forgeOpen = false
    @State private var installerLoader = "Forge"
    @State private var pendingInstaller: String?
    @State private var name = ""
    @State private var version = "1.16.5"
    @State private var manualLoader = "Vanilla"
    @State private var manualBase = "1.16.5"
    @State private var manualLoaderVersion = ""
    @State private var message = ""
    @State private var showingMessage = false
    @State private var editing: Profile?
    @State private var editName = ""
    @State private var favoritesOnly = false
    @State private var instancesOpen = false
    @State private var importingInstance = false
    @State private var importingPack = false
    @State private var instanceImportBusy = false
    @State private var galleryOpen = false
    @State private var wardrobeOpen = false
    @State private var homeInvite = ""
    @State private var pendingRoomCode = ""
    @State private var pendingInstanceAction: String?
    @State private var pendingProfile: Profile?
    @State private var themesOpen = false
    @State private var diagnosticsOpen = false
    @State private var diagnosticLaunch = false
    let pages = ["启动", "联机", "资源", "设置"]
    var theme: LauncherTheme { LauncherTheme(rawValue: library.theme) ?? .cream }
    var accent: Color { Color(dmRGB: theme.colors.accent) }
    var surface: Color { Color(dmRGB: theme.colors.surface) }
    func pageIcon(_ page: String) -> String {
        switch page {
        case "启动": return "play.circle"
        case "联机": return "person.2"
        case "资源": return "square.grid.2x2"
        default: return "gearshape"
        }
    }
    func notify(_ text: String) { message = text; showingMessage = true }
    var body: some View {
        GeometryReader { geo in
            ZStack {
                if let image = UIImage(named: theme.image) {
                    Image(uiImage: image).resizable().scaledToFill()
                        .frame(width: geo.size.width, height: geo.size.height).clipped()
                }
                VStack(spacing: 12) {
                    HStack {
                        if let logo = UIImage(named: theme.colors.dark ? "dm-wordmark-night.png" : "dm-wordmark-day.png") {
                            Image(uiImage: logo).resizable().scaledToFit()
                                .frame(width: min(165, geo.size.width * 0.165), height: 30)
                                .accessibilityLabel("DM Launcher")
                        }
                        Spacer()
                        ForEach(pages, id: \.self) { item in
                            Button { page = item } label: {
                                Label(item, systemImage: pageIcon(item))
                                    .font(.system(size: 13, weight: page == item ? .semibold : .regular))
                                    .padding(.horizontal, 8).padding(.vertical, 6)
                                    .foregroundStyle(page == item ? accent : .primary)
                                    .background(page == item ? accent.opacity(0.10) : .clear, in: Capsule())
                            }
                        }
                        Spacer()
                        Button { if let nativeAccount { nativeAccount() } else { page = "设置" } } label: {
                            Label("账号", systemImage: "person.crop.circle").font(.system(size: 12))
                        }
                    }
                    .padding(.horizontal, 24).padding(.vertical, 4)
                    .background(theme.colors.dark ? surface : Color(dmRGB: 0xF7F5FF))
                    if page == "启动" {
                        homeContent
                    } else {
                    ScrollView {
                        VStack(alignment: .leading, spacing: 14) {
                            if page == "设置" {
                                Text("设置").font(.title.bold())
                                if nativeLaunch == nil {
                                    TextField("玩家名称", text: $library.player).textFieldStyle(.roundedBorder)
                                    AccountView().environmentObject(account)
                                } else {
                                    Text("使用导航栏的账号按钮管理游戏账号。")
                                }
                                Picker("外观", selection: $library.theme) {
                                    ForEach(LauncherTheme.presets, id: \.rawValue) { theme in
                                        Text(theme.rawValue).tag(theme.rawValue)
                                    }
                                }.pickerStyle(.menu)
                                BackupControls()
                                Button("游戏截屏") { galleryOpen = true }
                                Button("角色衣柜") { wardrobeOpen = true }
                            } else if page == "联机" {
                                RoomView(transport: transport, host: roomHost, initialCode: pendingRoomCode,
                                         launch: nativeLaunch == nil ? nil : { profile, port in
                                     if let nativeLaunch {
                                         nativeLaunch(profile.name, profile.version, profile.id.uuidString, Int32(port))
                                     }
                                })
                            } else {
                                ResourceManager()
                            }
                        }.frame(maxWidth: .infinity, alignment: .leading)
                    }.padding(20).background(.regularMaterial, in: RoundedRectangle(cornerRadius: 20))
                    }
                }
            }
        }
        .preferredColorScheme(theme.colors.dark ? .dark : .light)
        .sheet(isPresented: $themesOpen) { AppearancePicker().environmentObject(library) }
        .sheet(isPresented: $galleryOpen) { ScreenshotGallery().environmentObject(library) }
        .sheet(isPresented: $wardrobeOpen) { WardrobeView().environmentObject(library) }
        .sheet(isPresented: $diagnosticsOpen, onDismiss: {
            if diagnosticLaunch { diagnosticLaunch = false; launchSelected() }
        }) {
            DiagnosticsView { diagnosticLaunch = true }.environmentObject(library)
        }
        .sheet(isPresented: $instancesOpen, onDismiss: finishInstanceAction) {
            NavigationStack {
                ScrollView { instanceControls.padding() }
                    .navigationTitle("版本选择")
                    .toolbar { ToolbarItem(placement: .confirmationAction) { Button("完成") { instancesOpen = false } } }
            }
        }
        .fileImporter(isPresented: $importingInstance, allowedContentTypes: [.zip]) { result in
            #if DM_HOST
            do {
                let source = try result.get()
                guard let gameRoot = getenv("GAME_DIR") else { throw CocoaError(.fileNoSuchFile) }
                let root = URL(fileURLWithPath: String(cString: gameRoot), isDirectory: true)
                instanceImportBusy = true
                Task {
                    defer { instanceImportBusy = false }
                    do {
                        let profile = try await Task.detached(priority: .userInitiated) {
                            try InstanceArchiveImporter.importInstance(source, gameRoot: root)
                        }.value
                        library.profiles.append(profile)
                        library.selected = profile.id
                        notify("游戏实例已导入。")
                    } catch { notify("导入失败。 " + error.localizedDescription) }
                }
            } catch { notify(error.localizedDescription) }
            #endif
        }
        .fileImporter(isPresented: $importingPack, allowedContentTypes: [
            UTType(filenameExtension: "mrpack") ?? .zip, .zip
        ]) { result in
            #if DM_HOST
            do {
                let source = try result.get()
                guard let gameRoot = getenv("GAME_DIR") else { throw CocoaError(.fileNoSuchFile) }
                let root = URL(fileURLWithPath: String(cString: gameRoot), isDirectory: true)
                let id = UUID()
                instanceImportBusy = true
                Task {
                    defer { instanceImportBusy = false }
                    var imported = false
                    do {
                        let manifest = try await ModpackImporter.importPack(source, gameRoot: root, profileID: id)
                        imported = true
                        var version = manifest.game
                        if let loader = manifest.loader, let loaderVersion = manifest.loaderVersion {
                            let installer = LightLoaderInstaller()
                            await installer.load(loader, game: manifest.game)
                            version = try await installer.install(loader, game: manifest.game, version: loaderVersion)
                        }
                        let profile = Profile(id: id, name: manifest.name, version: version,
                                              baseVersion: manifest.loader == nil ? nil : manifest.game,
                                              loader: manifest.loader?.rawValue.lowercased(),
                                              loaderVersion: manifest.loaderVersion)
                        library.profiles.append(profile)
                        library.selected = id
                        notify("整合包已导入。")
                    } catch {
                        if imported {
                            let folder = root.appendingPathComponent("DM/instances").appendingPathComponent(id.uuidString)
                            try? FileManager.default.removeItem(at: folder)
                        }
                        notify("整合包导入失败。 " + error.localizedDescription)
                    }
                }
            } catch { notify(error.localizedDescription) }
            #endif
        }
        .sheet(isPresented: $loaderOpen) {
            LightLoaderView().environmentObject(library)
        }
        .sheet(isPresented: $forgeOpen, onDismiss: {
            if let path = pendingInstaller {
                pendingInstaller = nil
                nativeInstall?(path)
            }
        }) {
            ForgeInstallerView(loader: installerLoader) { path in
                pendingInstaller = path
                forgeOpen = false
            }
        }
        .sheet(item: $editing) { profile in
            NavigationStack {
                Form {
                    TextField("实例名称", text: $editName)
                }
                .navigationTitle("修改名称")
                .toolbar {
                    ToolbarItem(placement: .cancellationAction) { Button("取消") { editing = nil } }
                    ToolbarItem(placement: .confirmationAction) {
                        Button("保存") {
                            if let index = library.profiles.firstIndex(where: { $0.id == profile.id }) {
                                library.profiles[index].name = editName.trimmingCharacters(in: .whitespacesAndNewlines)
                            }
                            editing = nil
                        }.disabled(editName.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty)
                    }
                }
            }
        }
        .sheet(isPresented: $adding) {
            NavigationStack {
                Form {
                    TextField("实例名称", text: $name)
                    TextField("版本 ID", text: $version)
                    if nativeLaunch != nil {
                        Picker("加载器", selection: $manualLoader) {
                            ForEach(["Vanilla", "Fabric", "Quilt", "Forge", "NeoForge"], id: \.self) { Text($0) }
                        }
                        if manualLoader != "Vanilla" {
                            TextField("基础游戏版本", text: $manualBase)
                            TextField("加载器版本", text: $manualLoaderVersion)
                        }
                    }
                }
                .navigationTitle("新建实例")
                .toolbar {
                    ToolbarItem(placement: .cancellationAction) { Button("取消") { adding = false } }
                    ToolbarItem(placement: .confirmationAction) {
                        Button("保存") {
                            let custom = nativeLaunch != nil && manualLoader != "Vanilla"
                            let profile = Profile(name: name.trimmingCharacters(in: .whitespacesAndNewlines), version: version,
                                baseVersion: custom ? manualBase : nil,
                                loader: custom ? manualLoader.lowercased() : nil,
                                loaderVersion: custom ? manualLoaderVersion : nil)
                            library.profiles.append(profile)
                            library.selected = profile.id
                            adding = false
                        }.disabled(name.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty ||
                                   version.range(of: #"^[A-Za-z0-9][A-Za-z0-9._+-]{0,199}$"#,
                                                 options: .regularExpression) == nil ||
                                   (nativeLaunch != nil && manualLoader != "Vanilla" &&
                                    (!validToken(manualBase) || !validToken(manualLoaderVersion))))
                    }
                }
            }
        }
        .sheet(isPresented: $catalogOpen) {
            NavigationStack {
                Group {
                    if catalog.busy || metadataBusy { ProgressView("正在加载…") }
                    else if let error = catalog.error {
                        VStack {
                            Text(error)
                            Button("重试") { catalog.error = nil; Task { await catalog.load() } }
                        }
                    } else {
                        List(catalog.versions.filter { $0.type == "release" }) { item in
                            Button(item.id) {
                                metadataBusy = true
                                Task {
                                    defer { metadataBusy = false }
                                    do {
                                        if nativeLaunch == nil {
                                            try await catalog.saveMetadata(item)
                                            try await catalog.downloadClient(item)
                                        }
                                        let profile = Profile(name: "原版 " + item.id, version: item.id)
                                        library.profiles.append(profile)
                                        library.selected = profile.id
                                        catalogOpen = false
                                    } catch { catalog.error = error.localizedDescription }
                                }
                            }
                        }
                    }
                }
                .navigationTitle("正式版本")
                .toolbar { ToolbarItem(placement: .cancellationAction) { Button("关闭") { catalogOpen = false } } }
            }
        }
        .alert("DM Launcher", isPresented: $showingMessage) {
            Button("确定", role: .cancel) {}
        } message: { Text(message) }
        .onChange(of: gameFiles.result) { result in
            if let result {
                notify(result)
                gameFiles.result = nil
            }
        }
    }

    private func launchSelected() {
        guard let profile = library.profiles.first(where: { $0.id == library.selected }) else {
            instancesOpen = true
            return
        }
        if let nativeLaunch {
            nativeLaunch(profile.name, profile.version, profile.id.uuidString, 0)
        } else {
            instancesOpen = true
        }
    }

    private var homeContent: some View {
        GeometryReader { geometry in
            let scale = max(0.65, min(geometry.size.width / 1000, 1.3))
            let ink = Color(dmRGB: theme.colors.dark ? 0xF2F2F2 : 0x202020)
            let selected = library.profiles.first { $0.id == library.selected }
            ZStack(alignment: .topLeading) {
                VStack(alignment: .leading, spacing: 8 * scale) {
                    Text("因为爱，所以热爱！")
                        .font(.system(size: 32 * scale, design: .serif))
                    HStack(spacing: 4 * scale) {
                        Capsule().fill(accent).frame(width: 18 * scale, height: 3 * scale)
                        Capsule().fill(accent.opacity(0.4)).frame(width: 203 * scale, height: scale)
                    }
                    HStack(spacing: 12 * scale) {
                        Button { if let nativeAccount { nativeAccount() } else { page = "设置" } } label: {
                            Label("正版", systemImage: "checkmark.shield")
                        }
                        Button { if let nativeAccount { nativeAccount() } else { page = "设置" } } label: {
                            Label("离线", systemImage: "person")
                        }
                    }.buttonStyle(.bordered).tint(accent)
                }
                .padding(.leading, 48 * scale).padding(.top, 18 * scale)
                    VStack(alignment: .leading, spacing: 4 * scale) {
                        HStack {
                        VStack(alignment: .leading, spacing: 4 * scale) {
                            HStack {
                                Image(systemName: "cube")
                                Text(selected?.name ?? "选择游戏实例").fontWeight(.semibold).lineLimit(1)
                                Spacer(minLength: 0)
                            }.font(.system(size: 18 * scale))
                            Text(selected.map { "Minecraft " + ($0.baseVersion ?? $0.version) } ?? "首次下载")
                                .font(.system(size: 12 * scale)).lineLimit(1)
                        }
                        Spacer(minLength: 0)
                        VStack(spacing: 2 * scale) {
                            Button { instancesOpen = true } label: { Label("版本选择", systemImage: "chevron.down") }
                            Button { instancesOpen = true } label: { Label("版本设置", systemImage: "gearshape") }
                        }.font(.system(size: 10 * scale)).buttonStyle(.bordered).tint(accent)
                        }
                        Button(action: launchSelected) {
                            Label("启动本地游戏", systemImage: "play.fill")
                                .font(.system(size: 18 * scale, weight: .bold))
                                .frame(maxWidth: .infinity).padding(.vertical, 4 * scale)
                        }.buttonStyle(.borderedProminent).tint(accent)
                    }
                    .padding(16 * scale)
                    .frame(width: 296 * scale, height: 136 * scale)
                    .background(surface.opacity(0.84), in: RoundedRectangle(cornerRadius: 16 * scale))
                .padding(.leading, 44 * scale).padding(.bottom, 36 * scale)
                .frame(maxHeight: .infinity, alignment: .bottomLeading)
                VStack(alignment: .leading, spacing: 8 * scale) {
                    Label("和朋友一起", systemImage: "person.2")
                        .font(.system(size: 18 * scale, weight: .semibold))
                    Text("粘贴朋友的联机码，自动匹配版本和模组。")
                        .font(.system(size: 12 * scale)).lineLimit(2)
                    HStack(spacing: 6 * scale) {
                        SecureField("粘贴联机码", text: $homeInvite)
                            .textFieldStyle(.roundedBorder)
                            .font(.system(size: 13 * scale))
                        Button("加入并启动") {
                            pendingRoomCode = homeInvite
                            page = "联机"
                        }.buttonStyle(.borderedProminent).tint(accent)
                    }
                }
                .padding(16 * scale)
                .frame(width: 334 * scale, height: 136 * scale, alignment: .leading)
                .background(surface.opacity(0.84), in: RoundedRectangle(cornerRadius: 16 * scale))
                .padding(.leading, 354 * scale).padding(.bottom, 36 * scale)
                .frame(maxHeight: .infinity, alignment: .bottomLeading)
                HStack(spacing: 4 * scale) {
                    Button { diagnosticsOpen = true } label: { Label("检测修复", systemImage: "wrench") }
                    Button { themesOpen = true } label: { Label("主题切换", systemImage: "paintpalette") }
                }
                .font(.system(size: 12 * scale)).buttonStyle(.bordered).tint(accent)
                .padding(.leading, 716 * scale).padding(.bottom, 36 * scale)
                .frame(maxHeight: .infinity, alignment: .bottomLeading)
            }.foregroundStyle(ink)
        }
    }

    private func finishInstanceAction() {
        let action = pendingInstanceAction
        pendingInstanceAction = nil
        switch action {
        case "new":
            name = ""; version = "1.16.5"; manualLoader = "Vanilla"
            manualBase = "1.16.5"; manualLoaderVersion = ""; adding = true
        case "catalog": catalogOpen = true; catalog.error = nil; Task { await catalog.load() }
        case "loader": loaderOpen = true
        case "forge": installerLoader = "Forge"; forgeOpen = true
        case "neoforge": installerLoader = "NeoForge"; forgeOpen = true
        case "import": importingInstance = true
        case "pack": importingPack = true
        case "edit":
            if let profile = pendingProfile { editName = profile.name; editing = profile }
        case "launch":
            if let profile = pendingProfile {
                if let nativeLaunch { nativeLaunch(profile.name, profile.version, profile.id.uuidString, 0) }
                else { notify("界面开发版尚未接入游戏运行时。") }
            }
        default: break
        }
        pendingProfile = nil
    }

    private func leaveInstances(_ action: String, profile: Profile? = nil) {
        pendingInstanceAction = action
        pendingProfile = profile
        instancesOpen = false
    }

    private var instanceControls: some View {
        VStack(alignment: .leading, spacing: 14) {
                                Text("我的游戏").font(.title.bold())
                                if library.profiles.isEmpty {
                                    Text("还没有游戏实例").font(.headline)
                                    Text("创建实例后可在这里管理版本。").foregroundStyle(.secondary)
                                }
                                Toggle("仅显示收藏", isOn: $favoritesOnly)
                                ForEach(library.profiles.filter { !favoritesOnly || $0.favorite == true }) { profile in
                                    HStack {
                                        Image(systemName: "cube.fill").foregroundStyle(accent)
                                        VStack(alignment: .leading) {
                                            Text(profile.name).font(.headline)
                                            Text("Minecraft " + profile.version).font(.caption)
                                        }
                                        Spacer()
                                        Button {
                                            toggleFavorite(profile.id)
                                        } label: { Image(systemName: profile.favorite == true ? "star.fill" : "star") }
                                        Button(library.selected == profile.id ? "已选择" : "选择") { library.selected = profile.id }
                                        Button("改名") { leaveInstances("edit", profile: profile) }
                                        Button("删除", role: .destructive) {
                                            library.profiles.removeAll { $0.id == profile.id }
                                            if library.selected == profile.id { library.selected = nil }
                                        }
                                    }.padding(12).background(.thinMaterial, in: RoundedRectangle(cornerRadius: 12))
                                }
                                HStack {
                                    Button("新建实例") { leaveInstances("new") }
                                        .buttonStyle(.borderedProminent).tint(accent)
                                    Button("版本目录") {
                                        leaveInstances("catalog")
                                    }.buttonStyle(.bordered)
                                    if nativeLaunch != nil {
                                        Button("导入游戏目录") { leaveInstances("import") }
                                            .buttonStyle(.bordered).disabled(instanceImportBusy)
                                          Button("导入 Modrinth 整合包") { leaveInstances("pack") }
                                              .buttonStyle(.bordered).disabled(instanceImportBusy)
                                        Button("安装加载器") { leaveInstances("loader") }.buttonStyle(.bordered)
                                    }
                                    if nativeInstall != nil {
                                        Button("Forge 安装器") { leaveInstances("forge") }.buttonStyle(.bordered)
                                        Button("NeoForge 安装器") { leaveInstances("neoforge") }.buttonStyle(.bordered)
                                    }
                                    Button("启动游戏") {
                                        guard let profile = library.profiles.first(where: { $0.id == library.selected }) else {
                                            notify("请先选择实例。")
                                            return
                                        }
                                        if nativeLaunch != nil {
                                            leaveInstances("launch", profile: profile)
                                            return
                                        }
                                        do {
                                            let plan = try gameFiles.launchPlan(version: profile.version, profile: profile.id)
                                            let bounds = UIScreen.main.bounds
                                            _ = try gameFiles.offlineArguments(version: profile.version, profile: profile.id,
                                                player: library.player, width: Int(bounds.width), height: Int(bounds.height),
                                                session: account.session)
                                            notify("启动文件已检查。入口 " + plan.mainClass + "，需要 Java " + String(plan.javaMajor) + "。iOS 游戏运行时尚未接入。")
                                        } catch {
                                            notify("请先准备游戏文件。 " + error.localizedDescription)
                                        }
                                    }.buttonStyle(.bordered)
                                    if nativeLaunch == nil {
                                    Button("准备游戏文件") {
                                        guard let profile = library.profiles.first(where: { $0.id == library.selected }) else {
                                            notify("请先选择实例。")
                                            return
                                        }
                                        preparation = Task { await gameFiles.prepare(version: profile.version) }
                                    }.buttonStyle(.bordered).disabled(gameFiles.running)
                                    }
                                }
                                if gameFiles.running {
                                    HStack {
                                        ProgressView()
                                        Text(gameFiles.progress)
                                        Button("取消") { preparation?.cancel() }
                                    }
                                }

        }.frame(maxWidth: .infinity, alignment: .leading)
    }

    private func toggleFavorite(_ id: UUID) {
        if let index = library.profiles.firstIndex(where: { $0.id == id }) {
            library.profiles[index].favorite = library.profiles[index].favorite != true
        }
    }
    private func validToken(_ value: String) -> Bool {
        value.range(of: #"^[A-Za-z0-9][A-Za-z0-9._+-]{0,199}$"#, options: .regularExpression) != nil
    }
}
