import Foundation
import Combine
import Network
import CryptoKit
import Security

private final class RoomShareServer {
    private let queue = DispatchQueue(label: "org.dmlauncher.room.host")
    private let listener: NWListener
    private let session: Data
    private let manifest: Data
    private let environment: Data
    private let files: [String: URL]
    private let skins: RoomSkinExchange?
    private var clients: [ObjectIdentifier: NWConnection] = [:]

    init(session: UUID, entries: [RoomModEntry], files: [String: URL], skins: RoomSkinExchange?, environment: RoomInvitation.RoomEnvironment) throws {
        self.session = RoomManifest.sessionBytes(session)
        let manifest = try JSONEncoder().encode(entries)
        guard manifest.count <= 1_048_576 else { throw URLError(.dataLengthExceedsMaximum) }
        self.manifest = manifest
        var metadata = try JSONSerialization.jsonObject(with: JSONEncoder().encode(environment)) as? [String: Any] ?? [:]
        metadata["GameRelay"] = false
        self.environment = try JSONSerialization.data(withJSONObject: metadata)
        self.files = files
        self.skins = skins
        let parameters = NWParameters.tcp
        parameters.requiredLocalEndpoint = .hostPort(host: "127.0.0.1", port: .any)
        listener = try NWListener(using: parameters, on: .any)
    }

    func start() async throws -> Int {
        try await withCheckedThrowingContinuation { (continuation: CheckedContinuation<Int, Error>) in
            listener.newConnectionHandler = { [weak self] in self?.accept($0) }
            listener.stateUpdateHandler = { [weak self] state in
                guard let self else { continuation.resume(throwing: URLError(.cancelled)); return }
                switch state {
                case .ready:
                    self.listener.stateUpdateHandler = nil
                    if let port = self.listener.port { continuation.resume(returning: Int(port.rawValue)) }
                    else { continuation.resume(throwing: URLError(.cannotConnectToHost)) }
                case .failed(let error):
                    self.listener.stateUpdateHandler = nil
                    continuation.resume(throwing: error)
                case .cancelled:
                    self.listener.stateUpdateHandler = nil
                    continuation.resume(throwing: URLError(.cancelled))
                default: break
                }
            }
            listener.start(queue: queue)
        }
    }

    private func accept(_ connection: NWConnection) {
        guard clients.count < 4 else { connection.cancel(); return }
        let id = ObjectIdentifier(connection)
        clients[id] = connection
        connection.stateUpdateHandler = { [weak self, weak connection] state in
            switch state {
            case .failed, .cancelled:
                self?.clients.removeValue(forKey: id)
                connection?.cancel()
            default: break
            }
        }
        connection.start(queue: queue)
        queue.asyncAfter(deadline: .now() + 900) { [weak connection] in connection?.cancel() }
        connection.receive(minimumIncompleteLength: 16, maximumLength: 16) { [weak self, weak connection] data, _, _, _ in
            guard let self, let connection, let data, data.count == 16 else { connection?.cancel(); return }
            if data == self.session {
                var response = self.length(self.manifest.count)
                response.append(self.manifest)
                connection.send(content: response, completion: .contentProcessed { _ in connection.cancel() })
            } else if data == self.requestID(0x20) {
                var response = self.length(self.environment.count)
                response.append(self.environment)
                connection.send(content: response, completion: .contentProcessed { _ in connection.cancel() })
            } else if let skins = self.skins {
                var skinID = self.session
                skinID[0] ^= 0x10
                if data == skinID {
                    self.serveSkins(connection, skins: skins)
                    return
                }
                self.serveTransfer(data, connection: connection)
            } else {
                self.serveTransfer(data, connection: connection)
            }
        }
    }

    private func requestID(_ mask: UInt8) -> Data {
        var id = session
        id[0] ^= mask
        return id
    }

    private func serveSkins(_ connection: NWConnection, skins: RoomSkinExchange) {
        connection.receive(minimumIncompleteLength: 4, maximumLength: 4) { [weak connection] header, _, _, _ in
            guard let connection, let header, header.count == 4 else { connection?.cancel(); return }
            guard let size = try? RoomSkinWire.size(header, limit: RoomSkinWire.requestLimit) else { connection.cancel(); return }
            connection.receive(minimumIncompleteLength: size, maximumLength: size) { [weak connection] bytes, _, _, _ in
                guard let connection, let bytes, bytes.count == size else { connection?.cancel(); return }
                Task { @MainActor in
                    do {
                        let roster = try skins.receive(bytes)
                        let response = RoomSkinWire.frame(roster)
                        connection.send(content: response, completion: .contentProcessed { _ in connection.cancel() })
                    } catch { connection.cancel() }
                }
            }
        }
    }

    private func serveTransfer(_ data: Data, connection: NWConnection) {
                var transfer = self.session
                transfer[0] ^= 0x80
                guard data == transfer else { connection.cancel(); return }
                connection.receive(minimumIncompleteLength: 64, maximumLength: 64) { [weak self, weak connection] hash, _, _, _ in
                    guard let self, let connection, let hash, hash.count == 64,
                          let key = String(data: hash, encoding: .ascii)?.uppercased(),
                          let file = self.files[key],
                          let size = try? file.resourceValues(forKeys: [.fileSizeKey]).fileSize,
                          size > 0, size <= 512 * 1024 * 1024,
                          let handle = try? FileHandle(forReadingFrom: file) else { connection?.cancel(); return }
                    connection.send(content: self.length(size), completion: .contentProcessed { error in
                        if error != nil { try? handle.close(); connection.cancel() }
                        else { self.stream(handle, to: connection) }
                    })
                }
    }

    private func length(_ size: Int) -> Data {
        var value = UInt32(size).bigEndian
        return withUnsafeBytes(of: &value) { Data($0) }
    }

    private func stream(_ handle: FileHandle, to connection: NWConnection) {
        do {
            guard let data = try handle.read(upToCount: 65536), !data.isEmpty else {
                try? handle.close()
                connection.cancel()
                return
            }
            connection.send(content: data, completion: .contentProcessed { [weak self] error in
                if error != nil || self == nil { try? handle.close(); connection.cancel() }
                else { self?.stream(handle, to: connection) }
            })
        } catch { try? handle.close(); connection.cancel() }
    }

    func stop() {
        queue.async {
            self.listener.cancel()
            for connection in self.clients.values { connection.cancel() }
            self.clients.removeAll()
        }
    }
}

@MainActor final class RoomHost: ObservableObject {
    @Published private(set) var invitation = ""
    @Published private(set) var shortCode = ""
    @Published private(set) var directoryStatus = ""
    private var server: RoomShareServer?
    private var skins: RoomSkinExchange?
    private var lease: RoomDirectory.Lease?
    private var directoryEndpoint = ""
    private var directoryTask: Task<Void, Never>?
    private var starting = false

    nonisolated private static func scan(_ directory: URL) async throws -> ([RoomModEntry], [String: URL]) {
        let urls = try FileManager.default.contentsOfDirectory(at: directory,
            includingPropertiesForKeys: [.isRegularFileKey, .isSymbolicLinkKey], options: [.skipsHiddenFiles])
        var entries: [RoomModEntry] = []
        var files: [String: URL] = [:]
        for url in urls where url.pathExtension.lowercased() == "jar" {
            try Task.checkCancellation()
            let name = url.lastPathComponent
            guard name.utf8.count <= 255, !name.contains(":"), !name.contains("\\"),
                  name.rangeOfCharacter(from: .controlCharacters) == nil else { throw URLError(.badURL) }
            let values = try url.resourceValues(forKeys: [.isRegularFileKey, .isSymbolicLinkKey])
            guard values.isRegularFile == true, values.isSymbolicLink != true, entries.count < 2048 else {
                throw URLError(.cannotDecodeContentData)
            }
            let handle = try FileHandle(forReadingFrom: url)
            defer { try? handle.close() }
            var hash = SHA256()
            var lookup = SHA512()
            while let chunk = try handle.read(upToCount: 65536), !chunk.isEmpty {
                try Task.checkCancellation()
                hash.update(data: chunk)
                lookup.update(data: chunk)
            }
            let digest = hash.finalize().map { String(format: "%02X", $0) }.joined()
            let lookupDigest = lookup.finalize().map { String(format: "%02X", $0) }.joined()
            entries.append(RoomModEntry(Name: url.lastPathComponent, Hash: digest, LookupHash: lookupDigest))
            files[digest] = url
        }
        return (entries, files)
    }

    func start(name: String, gamePort: Int, peers: [String], profile: Profile, player: String, directory: String,
               transport: EasyTierTransport) async throws {
        guard !starting, server == nil, !transport.running, (1...65535).contains(gamePort),
              !name.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty, name.utf16.count <= 40,
              (1...8).contains(peers.count) else { throw URLError(.badURL) }
        starting = true
        defer { starting = false }
        let probe = try await RoomConnection.open(port: gamePort, timeout: 5)
        probe.close()
        let store = ResourceStore()
        let modsDirectory = try store.directory(profile.id, .mods)
        let (entries, files) = try await Self.scan(modsDirectory)
        guard server == nil, !transport.running,
              profile.loader != nil || entries.isEmpty else { throw URLError(.badURL) }
        let digest = SHA256.hash(data: Data(entries.map(\.Hash).sorted().joined().utf8))
            .map { String(format: "%02X", $0) }.joined()
        let session = UUID()
        var secret = [UInt8](repeating: 0, count: 32)
        guard SecRandomCopyBytes(kSecRandomDefault, secret.count, &secret) == errSecSuccess else { throw URLError(.unknown) }
        let skins = RoomSkinExchange.open(profile: profile.id, player: player)
        var completed = false
        defer { if !completed { skins?.stop() } }
        let javaMajor = try GameFiles().requiredJava(version: profile.version)
        let loader = profile.loader?.lowercased() == "neoforge" ? "NeoForge" : (profile.loader?.capitalized ?? "Vanilla")
        let environment = RoomInvitation.RoomEnvironment(GameVersion: profile.baseVersion ?? profile.version, VersionId: profile.version,
            Loader: loader, LoaderVersion: profile.loaderVersion, JavaMajor: javaMajor, ModCount: entries.count, ModDigest: digest)
        let server = try RoomShareServer(session: session, entries: entries, files: files, skins: skins, environment: environment)
        do {
            let port = try await server.start()
            let room = RoomInvitation(Format: 1, Session: session, Name: name,
                Secret: secret.map { String(format: "%02X", $0) }.joined(), GamePort: gamePort, ManifestPort: port,
                Expires: ISO8601DateFormatter().string(from: Date().addingTimeInterval(12 * 3600)),
                Environment: environment, Peers: peers)
            let encoded = try JSONEncoder().encode(room).base64EncodedString()
                .replacingOccurrences(of: "+", with: "-").replacingOccurrences(of: "/", with: "_")
                .replacingOccurrences(of: "=", with: "")
            _ = try RoomInvitation.parse("DMJOIN1." + encoded)
            try transport.start(configuration: transport.configuration(room: room, host: true,
                localGame: gamePort, localManifest: port, listeners: ["tcp://0.0.0.0:0", "udp://0.0.0.0:0"]), host: true)
            self.server = server
            self.skins = skins
            completed = true
            invitation = "DMJOIN1." + encoded
            if !directory.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty {
                publishDirectory(directory, invitation: invitation)
            }
        } catch {
            server.stop()
            throw error
        }
    }

    private func publishDirectory(_ endpoint: String, invitation code: String) {
        directoryEndpoint = endpoint
        directoryStatus = "正在申请房间号。"
        directoryTask = Task { [weak self] in
            do {
                let lease = try await RoomDirectory.publish(endpoint, invitation: code)
                guard let self, !Task.isCancelled, self.invitation == code else {
                    try? await RoomDirectory.remove(endpoint, lease: lease)
                    return
                }
                self.lease = lease
                self.shortCode = lease.Code
                self.directoryStatus = "房间号已发布。"
                while !Task.isCancelled {
                    try await Task.sleep(nanoseconds: 45_000_000_000)
                    guard !Task.isCancelled, self.invitation == code else { return }
                    do {
                        try await RoomDirectory.renew(endpoint, lease: lease)
                        self.shortCode = lease.Code
                        self.directoryStatus = "房间号已续期。"
                    } catch {
                        self.shortCode = ""
                        self.directoryStatus = "房间号续期失败，正在重试。完整邀请仍可分享。"
                    }
                }
            } catch {
                if let self, self.invitation == code, !Task.isCancelled {
                    self.directoryStatus = "房间号服务不可用，请分享完整邀请。"
                }
            }
        }
    }

    func stop(transport: EasyTierTransport) {
        directoryTask?.cancel()
        directoryTask = nil
        if let lease {
            let endpoint = directoryEndpoint
            Task { try? await RoomDirectory.remove(endpoint, lease: lease) }
        }
        lease = nil
        shortCode = ""
        directoryStatus = ""
        directoryEndpoint = ""
        skins?.stop()
        skins = nil
        server?.stop()
        server = nil
        invitation = ""
        transport.stop()
    }
}
