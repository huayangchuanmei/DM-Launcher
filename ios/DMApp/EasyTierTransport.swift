import Foundation
import Combine
import Security

@MainActor final class EasyTierTransport: ObservableObject {
    @Published private(set) var running = false
    @Published private(set) var status = ""
    @Published private(set) var retryAvailable = false
    private var monitor: Task<Void, Never>?
    private var recovery = RoomRecovery()
    private var hostRouteSeen = false
    private var activeConfiguration: String?
    private var skins: RoomSkinExchange?
    private static weak var owner: EasyTierTransport?
    private func quoted(_ value: String) throws -> String {
        guard value.rangeOfCharacter(from: .controlCharacters) == nil else { throw URLError(.badURL) }
        return String(decoding: try JSONEncoder().encode(value), as: UTF8.self)
    }
    func configuration(room: RoomInvitation, host: Bool, localGame: Int, localManifest: Int,
                       listeners: [String]) throws -> String {
        guard [localGame, localManifest].allSatisfy({ (1...65535).contains($0) }),
              localGame != localManifest else { throw URLError(.badURL) }
        var random = [UInt8](repeating: 0, count: 2)
        guard SecRandomCopyBytes(kSecRandomDefault, random.count, &random) == errSecSuccess else {
            throw URLError(.unknown)
        }
        let ip = host ? "10.144.144.1/16" : "10.144.\(145 + Int(random[0]) % 95).\(2 + Int(random[1]) % 252)/16"
        let name = "dm-" + room.Session.uuidString.replacingOccurrences(of: "-", with: "").lowercased()
        let list = try listeners.map(quoted).joined(separator: ",")
        var config = """
        instance_name = "dm-room"
        instance_id = "\(UUID().uuidString.lowercased())"
        hostname = "\(host ? "DM-Host" : "DM-Guest")"
        ipv4 = "\(ip)"
        listeners = [\(list)]
        tcp_whitelist = [\(host ? "\"\(room.GamePort)\",\"\(room.ManifestPort)\"" : "\"0\"")]
        udp_whitelist = ["0"]
        [network_identity]
        network_name = \(try quoted(name))
        network_secret = \(try quoted(room.Secret))
        [flags]
        no_tun = true
        use_smoltcp = true
        bind_device = false
        private_mode = true
        latency_first = true
        relay_network_whitelist = ""
        """
        for peer in room.Peers {
            config += "\n[[peer]]\nuri = " + (try quoted(peer)) + "\n"
        }
        if !host {
            for (local, remote) in [(localGame, room.GamePort), (localManifest, room.ManifestPort)] {
                config += "\n[[port_forward]]\nproto = \"tcp\"\nbind_addr = \"127.0.0.1:\(local)\"\ndst_addr = \"10.144.144.1:\(remote)\"\n"
            }
        }
        return config
    }
    func start(configuration: String, host: Bool = false) throws {
        #if EASYTIER
        guard configuration.withCString({ parse_config($0) }) == 0 else { throw URLError(.badURL) }
        stop()
        guard configuration.withCString({ run_network_instance($0) }) == 0 else { throw URLError(.cannotConnectToHost) }
        Self.owner = self
        running = true
        activeConfiguration = configuration
        recovery = RoomRecovery()
        hostRouteSeen = false
        status = "正在检查联机节点。"
        retryAvailable = false
        monitor = Task { [weak self] in
            while !Task.isCancelled {
                try? await Task.sleep(nanoseconds: 3_000_000_000)
                guard !Task.isCancelled, let self, Self.owner === self, self.running else { return }
                self.checkConnection(host: host)
            }
        }
        #else
        throw URLError(.unsupportedURL)
        #endif
    }
    func stop() {
        skins?.stop()
        skins = nil
        monitor?.cancel()
        monitor = nil
        activeConfiguration = nil
        retryAvailable = false
        status = ""
        #if EASYTIER
        if Self.owner === self {
            _ = retain_network_instance(nil, 0)
            Self.owner = nil
        }
        #endif
        running = false
    }
    func startSkins(profile: UUID, player: String, port: Int, session: UUID) {
        skins?.stop()
        skins = RoomSkinExchange.open(profile: profile, player: player)
        skins?.join(port: port, session: session)
    }
    func retry() {
        guard retryAvailable else { return }
        recovery.retry()
        retryAvailable = false
    }
    private func checkConnection(host: Bool) {
        guard let data = try? snapshot(),
              let json = try? JSONSerialization.jsonObject(with: data) as? [String: Any],
              let map = json["map"] as? [String: Any] else {
            status = "暂时无法读取联机状态。"
            return
        }
        let state = map["dm-room"] as? [String: Any]
        let online = state?["running"] as? Bool == true
        let peers = state?["peers"] as? [[String: Any]]
        let routes = state?["routes"] as? [[String: Any]]
        if host {
            status = online ? "分享运行中。" : "分享组件未响应，请重新创建房间。"
            return
        }
        if online && peers == nil { status = "正在检查联机节点。"; return }
        let visible = routes?.contains { route in
            let inet = route["ipv4_addr"] as? [String: Any]
            let address = inet?["address"] as? [String: Any]
            if let ip = address?["addr"] as? NSNumber { return ip.uint32Value == 0x0a909001 }
            return route["hostname"] as? String == "DM-Host"
        } ?? false
        if visible { hostRouteSeen = true }
        let lost = hostRouteSeen && routes != nil && !visible
        let now = ProcessInfo.processInfo.systemUptime
        switch recovery.observe(online: online && !(peers ?? []).isEmpty && !lost, now: now) {
        case .online: status = "联机通道运行中。"
        case .recovered: status = "联机通道已恢复。"
        case .wait: status = "联机暂时中断，\(recovery.secondsLeft(now: now)) 秒后重试。"
        case .paused:
            retryAvailable = true
            status = "自动重试已暂停，请确认房主仍在分享。"
        case .restart:
            status = "正在重建联机通道。"
            #if EASYTIER
            if let activeConfiguration, Self.owner === self {
                _ = retain_network_instance(nil, 0)
                _ = activeConfiguration.withCString { run_network_instance($0) }
            }
            #endif
        }
    }
    func snapshot() throws -> Data {
        #if EASYTIER
        guard running, Self.owner === self else { return Data("{}".utf8) }
        var pairs = Array(repeating: DMKeyValuePair(key: nil, value: nil), count: 16)
        let capacity = pairs.count
        let count = collect_network_infos(&pairs, capacity)
        guard count >= 0 else { throw URLError(.cannotConnectToHost) }
        defer {
            for pair in pairs.prefix(Int(count)) { free_string(pair.key); free_string(pair.value) }
        }
        var map: [String: Any] = [:]
        for pair in pairs.prefix(Int(count)) {
            if let key = pair.key, let value = pair.value {
                map[String(cString: key)] = try JSONSerialization.jsonObject(with: Data(String(cString: value).utf8))
            }
        }
        return try JSONSerialization.data(withJSONObject: ["map": map])
        #else
        throw URLError(.unsupportedURL)
        #endif
    }
}
