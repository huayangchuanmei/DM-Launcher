import Foundation
import Network
import CryptoKit

struct RoomModEntry: Codable {
    let Name: String
    let Hash: String
    var LookupHash: String? = nil
}

enum RoomManifest {
    static func sessionBytes(_ session: UUID) -> Data {
        var uuid = session.uuid
        var bytes = withUnsafeBytes(of: &uuid) { Array($0) }
        bytes[0..<4].reverse()
        bytes[4..<6].reverse()
        bytes[6..<8].reverse()
        return Data(bytes)
    }

    static func verify(_ data: Data, environment: RoomInvitation.RoomEnvironment) throws -> [RoomModEntry] {
        let entries = try JSONDecoder().decode([RoomModEntry].self, from: data)
        guard entries.count == environment.ModCount, entries.count <= 2048 else { throw URLError(.cannotDecodeContentData) }
        var names = Set<String>()
        for entry in entries {
            guard entry.Name.lowercased().hasSuffix(".jar"), entry.Name.utf8.count <= 255,
                  !entry.Name.contains("/"), !entry.Name.contains("\\"),
                  !entry.Name.contains(":"), entry.Name.rangeOfCharacter(from: .controlCharacters) == nil,
                  entry.Hash.range(of: #"^[A-Fa-f0-9]{64}$"#, options: .regularExpression) != nil,
                  entry.LookupHash.map({ $0.range(of: #"^[A-Fa-f0-9]{128}$"#, options: .regularExpression) != nil }) ?? true,
                  names.insert(entry.Name.lowercased()).inserted else { throw URLError(.cannotDecodeContentData) }
        }
        let hashes = entries.map { $0.Hash.uppercased() }.sorted().joined()
        let digest = SHA256.hash(data: Data(hashes.utf8)).map { String(format: "%02X", $0) }.joined()
        guard digest.caseInsensitiveCompare(environment.ModDigest) == .orderedSame else {
            throw URLError(.cannotDecodeContentData)
        }
        return entries
    }

    static func fetch(port: Int, room: RoomInvitation) async throws -> [RoomModEntry] {
        let connection = try await RoomConnection.open(port: port, timeout: 15)
        defer { connection.close() }
        try await connection.send(sessionBytes(room.Session))
        let header = try await connection.read(4)
        let size = header.reduce(UInt32(0)) { ($0 << 8) | UInt32($1) }
        guard size > 0, size <= 1_048_576 else { throw URLError(.cannotDecodeContentData) }
        return try verify(await connection.read(Int(size)), environment: room.Environment)
    }

    static func download(_ entry: RoomModEntry, port: Int, session: UUID, to file: URL) async throws {
        let connection = try await RoomConnection.open(port: port, timeout: 900)
        defer { connection.close() }
        var request = sessionBytes(session)
        request[0] ^= 0x80
        request.append(contentsOf: entry.Hash.uppercased().utf8)
        try await connection.send(request)
        let size = try await connection.read(4).reduce(UInt32(0)) { ($0 << 8) | UInt32($1) }
        guard size > 0, size <= 512 * 1024 * 1024 else { throw URLError(.dataLengthExceedsMaximum) }
        guard FileManager.default.createFile(atPath: file.path, contents: nil) else {
            throw CocoaError(.fileWriteUnknown)
        }
        let handle = try FileHandle(forWritingTo: file)
        defer { try? handle.close() }
        var digest = SHA256()
        var remaining = Int(size)
        while remaining > 0 {
            try Task.checkCancellation()
            let chunk = try await connection.read(min(65536, remaining))
            digest.update(data: chunk)
            try handle.write(contentsOf: chunk)
            remaining -= chunk.count
        }
        let hash = digest.finalize().map { String(format: "%02X", $0) }.joined()
        guard hash == entry.Hash.uppercased() else { throw URLError(.cannotDecodeContentData) }
    }

    @MainActor static func sync(_ entries: [RoomModEntry], port: Int, room: RoomInvitation,
                                profile: UUID) async throws {
        let stage = FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString, isDirectory: true)
        try FileManager.default.createDirectory(at: stage, withIntermediateDirectories: true)
        defer { try? FileManager.default.removeItem(at: stage) }
        var total: Int64 = 0
        for (index, entry) in entries.enumerated() {
            let file = stage.appendingPathComponent(String(index))
            try await download(entry, port: port, session: room.Session, to: file)
            let attributes = try FileManager.default.attributesOfItem(atPath: file.path)
            total += (attributes[.size] as? NSNumber)?.int64Value ?? 0
            guard total <= 2 * 1024 * 1024 * 1024 else { throw URLError(.dataLengthExceedsMaximum) }
        }
        let store = ResourceStore()
        var imported: [URL] = []
        do {
            for (index, entry) in entries.enumerated() {
                let destination = try store.directory(profile, .mods).appendingPathComponent(entry.Name)
                try store.installVerified(stage.appendingPathComponent(String(index)), filename: entry.Name, profile: profile)
                imported.append(destination)
            }
        } catch {
            for file in imported { try? FileManager.default.removeItem(at: file) }
            throw error
        }
    }
}

final class RoomConnection {
    private let connection: NWConnection
    private init(_ connection: NWConnection) { self.connection = connection }
    func close() { connection.cancel() }

    static func open(port: Int, timeout: Int) async throws -> RoomConnection {
        guard let port = NWEndpoint.Port(rawValue: UInt16(exactly: port) ?? 0), port.rawValue != 0 else {
            throw URLError(.badURL)
        }
        let connection = NWConnection(host: "127.0.0.1", port: port, using: .tcp)
        let queue = DispatchQueue(label: "org.dmlauncher.room.manifest")
        queue.asyncAfter(deadline: .now() + .seconds(timeout)) { [weak connection] in connection?.cancel() }
        try await withCheckedThrowingContinuation { (continuation: CheckedContinuation<Void, Error>) in
            connection.stateUpdateHandler = { state in
                switch state {
                case .ready:
                    connection.stateUpdateHandler = nil
                    continuation.resume()
                case .failed(let error):
                    connection.stateUpdateHandler = nil
                    continuation.resume(throwing: error)
                case .cancelled:
                    connection.stateUpdateHandler = nil
                    continuation.resume(throwing: URLError(.cancelled))
                default: break
                }
            }
            connection.start(queue: queue)
        }
        return RoomConnection(connection)
    }

    func send(_ data: Data) async throws {
        try await withCheckedThrowingContinuation { (continuation: CheckedContinuation<Void, Error>) in
            connection.send(content: data, completion: .contentProcessed { error in
                if let error { continuation.resume(throwing: error) } else { continuation.resume() }
            })
        }
    }

    func read(_ count: Int) async throws -> Data {
            try await withCheckedThrowingContinuation { (continuation: CheckedContinuation<Data, Error>) in
                connection.receive(minimumIncompleteLength: count, maximumLength: count) { data, _, _, error in
                    if let error { continuation.resume(throwing: error) }
                    else if let data, data.count == count { continuation.resume(returning: data) }
                    else { continuation.resume(throwing: URLError(.networkConnectionLost)) }
                }
            }
    }
}
