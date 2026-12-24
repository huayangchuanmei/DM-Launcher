import SwiftUI

struct RoomView: View {
    @ObservedObject var transport: EasyTierTransport
    @ObservedObject var host: RoomHost
    @EnvironmentObject var library: Library
    @State private var code = ""
    @State private var password = ""
    @AppStorage("roomDirectory") private var directory = ""
    @State private var room: RoomInvitation?
    @State private var error: String?
    @State private var gamePort = "25565"
    @State private var manifestPort = "25566"
    @State private var status = ""
    @State private var mods: [RoomModEntry] = []
    @State private var checking = false
    @State private var manifestVerified = false
    @State private var joinedProfile: Profile?
    @State private var history = RoomHistory.entries()
    var launch: ((Profile, Int) -> Void)?
    @State private var hostName = "DM 房间"
    @State private var hostPort = ""
    @State private var peers = "tcp://225284.xyz:11010\ntcp://easytier.weiai.org.cn:11010\ntcp://et.sumnight.top:11010"
    init(transport: EasyTierTransport, host: RoomHost, initialCode: String = "",
         launch: ((Profile, Int) -> Void)? = nil) {
        self.transport = transport
        self.host = host
        _code = State(initialValue: initialCode)
        self.launch = launch
    }
    var body: some View {
        VStack(alignment: .leading, spacing: 12) {
            Text("异地联机").font(.title.bold())
            if !host.invitation.isEmpty {
                Text("房间正在分享。")
                if !host.shortCode.isEmpty {
                    Text("房间号 " + host.shortCode).textSelection(.enabled)
                    ShareLink(item: host.shortCode) { Label("分享房间号", systemImage: "number") }
                }
                if !host.directoryStatus.isEmpty { Text(host.directoryStatus).font(.caption) }
                ShareLink(item: host.invitation) { Label("分享房间邀请", systemImage: "square.and.arrow.up") }
                Button("关闭房间", role: .destructive) { host.stop(transport: transport) }
            } else {
            if !transport.running {
                Text("创建房间").font(.headline)
                Text("先在游戏中对局域网开放，再填写游戏显示的端口。")
                TextField("房间名称", text: $hostName).textFieldStyle(.roundedBorder)
                TextField("游戏开放端口", text: $hostPort).keyboardType(.numberPad)
                TextField("每行一个 EasyTier 节点", text: $peers, axis: .vertical)
                    .textFieldStyle(.roundedBorder)
                Button("创建并分享") {
                    guard let port = Int(hostPort),
                          let profile = library.profiles.first(where: { $0.id == library.selected }) else {
                        error = "请先选择实例并填写游戏端口。"; return
                    }
                    let endpoints = peers.split(whereSeparator: { $0.isNewline || $0 == "," })
                        .map { $0.trimmingCharacters(in: .whitespacesAndNewlines) }.filter { !$0.isEmpty }
                    checking = true
                    Task {
                        defer { checking = false }
                        do { try await host.start(name: hostName, gamePort: port, peers: endpoints,
                                                  profile: profile, player: library.player, directory: directory,
                                                  transport: transport); error = nil }
                        catch { self.error = "创建房间失败：" + error.localizedDescription }
                    }
                }.disabled(checking)
                Text("加入房间").font(.headline)
            }
            if transport.running && room == nil {
                Text("联机传输正在运行。")
                Button("停止联机") { transport.stop(); status = "已停止" }
            }
            if transport.running && !transport.status.isEmpty {
                Text(transport.status).foregroundStyle(.secondary)
                if transport.retryAvailable { Button("重新连接") { transport.retry() } }
            }
            SecureField("粘贴 DM 房间邀请或输入房间号", text: $code)
                .textFieldStyle(.roundedBorder)
                .autocorrectionDisabled()
            if !code.trimmingCharacters(in: .whitespacesAndNewlines).hasPrefix("DMJOIN1.") {
                SecureField("房间密码（如有）", text: $password).textFieldStyle(.roundedBorder)
            }
            Button("检查邀请") {
                room = nil
                mods = []
                manifestVerified = false
                joinedProfile = nil
                let input = code.trimmingCharacters(in: .whitespacesAndNewlines)
                checking = true
                Task {
                    defer { checking = false }
                    do {
                        if input.hasPrefix("DMJOIN1.") || input.lowercased().hasPrefix("dmjoin://") {
                            room = try RoomInvitation.parse(input)
                        } else {
                            room = try await RoomDirectory.resolve(directory, code: input, password: password)
                        }
                        error = nil
                    } catch { self.error = error.localizedDescription }
                }
            }.buttonStyle(.borderedProminent).disabled(checking)
            DisclosureGroup("房间号服务") {
                TextField("HTTPS 服务地址", text: $directory)
                    .textInputAutocapitalization(.never).autocorrectionDisabled().textFieldStyle(.roundedBorder)
                Text("房主和加入者需使用同一服务。配置后，创建房间会向该服务提交邀请。")
                    .font(.caption).foregroundStyle(.secondary)
            }
            if let room {
                Text(room.Name).font(.headline)
                Text(room.Environment.GameVersion + " · " + room.Environment.Loader)
                Text("邀请格式有效。").foregroundStyle(.secondary)
                TextField("本地游戏端口", text: $gamePort).keyboardType(.numberPad)
                TextField("本地清单端口", text: $manifestPort).keyboardType(.numberPad)
                if transport.running {
                    Button("停止联机") { transport.stop(); mods = []; manifestVerified = false; status = "已停止" }
                } else {
                    Button("启动联机传输") {
                        guard let game = Int(gamePort), let manifest = Int(manifestPort) else {
                            error = "端口无效。"; return
                        }
                        do {
                            let config = try transport.configuration(room: room, host: false,
                                localGame: game, localManifest: manifest, listeners: [])
                            try transport.start(configuration: config)
                            status = "传输引擎已启动，等待路由确认。"
                            error = nil
                        } catch { self.error = "联机启动失败，请检查原生库和房间配置。" }
                    }
                }
            }
            if transport.running {
                if let room {
                    Button("核对房主模组清单") {
                        guard let port = Int(manifestPort) else { error = "端口无效。"; return }
                        checking = true
                        Task {
                            defer { checking = false }
                            do {
                                mods = try await RoomManifest.fetch(port: port, room: room)
                                manifestVerified = true
                                status = "清单摘要已核对，共 " + String(mods.count) + " 个模组。"
                                error = nil
                            } catch {
                                mods = []
                                manifestVerified = false
                                self.error = "无法核对房主清单：" + error.localizedDescription
                            }
                        }
                    }.disabled(checking)
                    if checking { ProgressView() }
                    ForEach(mods, id: \.Name) { Text($0.Name).font(.caption) }
                    if manifestVerified && !checking {
                        Button("同步到新的房间实例") {
                            guard let port = Int(manifestPort) else { error = "端口无效。"; return }
                            let env = room.Environment
                            checking = true
                            Task {
                                defer { checking = false }
                                do {
                                    var profile: Profile
                                    if env.Loader == "Vanilla" {
                                        guard mods.isEmpty else { throw URLError(.cannotDecodeContentData) }
                                        profile = Profile(name: room.Name, version: env.GameVersion)
                                    } else if let existing = library.profiles.first(where: {
                                        $0.baseVersion == env.GameVersion && $0.loader == env.Loader.lowercased()
                                            && $0.loaderVersion == env.LoaderVersion
                                    }) {
                                        guard try GameFiles().hasInstalledHostProfile(version: existing.version,
                                                                                     baseVersion: env.GameVersion) else {
                                            throw NSError(domain: "DM.Room", code: 2, userInfo: [
                                                NSLocalizedDescriptionKey: "选中的加载器配置文件不存在或与房间版本不匹配。"
                                            ])
                                        }
                                        profile = existing
                                        profile.id = UUID()
                                        profile.name = room.Name
                                        profile.favorite = false
                                    } else if let loader = [LightLoader.Fabric, .Quilt].first(where: {
                                        $0.rawValue == env.Loader
                                    }), let loaderVersion = env.LoaderVersion {
                                        let installer = LightLoaderInstaller()
                                        await installer.load(loader, game: env.GameVersion)
                                        let version = try await installer.install(loader, game: env.GameVersion,
                                                                                  version: loaderVersion)
                                        profile = Profile(name: room.Name, version: version,
                                                          baseVersion: env.GameVersion, loader: env.Loader.lowercased(),
                                                          loaderVersion: loaderVersion)
                                    } else {
                                        throw NSError(domain: "DM.Room", code: 1, userInfo: [
                                            NSLocalizedDescriptionKey: "请先安装与房主相同的加载器版本。"
                                        ])
                                    }
                                    try await RoomManifest.sync(mods, port: port, room: room, profile: profile.id)
                                    library.profiles.append(profile)
                                    library.selected = profile.id
                                    transport.startSkins(profile: profile.id, player: library.player, port: port, session: room.Session)
                                    joinedProfile = profile
                                    try? RoomHistory.record(room)
                                    history = RoomHistory.entries()
                                    status = "房间实例已创建，模组摘要已核对。"
                                    error = nil
                                } catch { self.error = "模组同步失败：" + error.localizedDescription }
                            }
                        }
                    }
                    if let joinedProfile, let launch, let port = Int(gamePort), (1...65535).contains(port) {
                        Button("启动并连接房间") { launch(joinedProfile, port) }
                            .buttonStyle(.borderedProminent)
                    }
                }
                Button("检查路由状态") {
                    do {
                        let data = try transport.snapshot()
                        let json = try JSONSerialization.jsonObject(with: data) as? [String: Any]
                        let count = (json?["map"] as? [String: Any])?.count ?? 0
                        status = "网络实例数 " + String(count) + "，游戏连接仍需验证。"
                    } catch { self.error = "无法读取网络状态。" }
                }
            }
            if !status.isEmpty { Text(status).foregroundStyle(.secondary) }
            if !history.isEmpty {
                DisclosureGroup("最近加入") {
                    ForEach(history) { entry in
                        HStack {
                            VStack(alignment: .leading) {
                                Text(entry.name)
                                Text(entry.environment.GameVersion + " · " + entry.joinedAt.formatted())
                                    .font(.caption).foregroundStyle(.secondary)
                            }
                            Spacer()
                            Button("移除") {
                                do { try RoomHistory.remove(entry.id); history = RoomHistory.entries() }
                                catch { self.error = error.localizedDescription }
                            }
                        }
                    }
                    Text("重新连接时请粘贴房主的有效邀请。").font(.caption).foregroundStyle(.secondary)
                }
            }
            }
            if let error { Text(error).foregroundStyle(.red) }
        }
        .onAppear {
            if room == nil && (code.hasPrefix("DMJOIN1.") || code.lowercased().hasPrefix("dmjoin://")) {
                do { room = try RoomInvitation.parse(code); error = nil }
                catch { self.error = error.localizedDescription }
            }
        }
    }
}
