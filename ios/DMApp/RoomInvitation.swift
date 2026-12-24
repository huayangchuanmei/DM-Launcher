import Foundation

struct RoomInvitation: Codable {
    struct RoomEnvironment: Codable {
        let GameVersion: String
        let VersionId: String
        let Loader: String
        let LoaderVersion: String?
        let JavaMajor: Int?
        let ModCount: Int
        let ModDigest: String
    }
    let Format: Int
    let Session: UUID
    let Name: String
    let Secret: String
    let GamePort: Int
    let ManifestPort: Int
    let Expires: String
    let Environment: RoomEnvironment
    let Peers: [String]

    enum Invalid: LocalizedError {
        case invitation
        var errorDescription: String? { "邀请无效或已过期，请让房主重新生成。" }
    }
    static func parse(_ input: String, now: Date = Date()) throws -> RoomInvitation {
        var code = input.trimmingCharacters(in: .whitespacesAndNewlines)
        guard code.utf8.count <= 16384 else { throw Invalid.invitation }
        if code.lowercased().hasPrefix("dmjoin://") {
            guard let parts = URLComponents(string: code), parts.host?.lowercased() == "invite",
                  parts.user == nil, parts.port == nil, parts.fragment == nil,
                  let value = parts.queryItems?.first(where: { $0.name == "invite" || $0.name == "code" })?.value
            else { throw Invalid.invitation }
            code = value
        }
        guard code.hasPrefix("DMJOIN1.") else { throw Invalid.invitation }
        var base = String(code.dropFirst(8)).replacingOccurrences(of: "-", with: "+")
            .replacingOccurrences(of: "_", with: "/")
        base += String(repeating: "=", count: (4 - base.count % 4) % 4)
        guard let data = Data(base64Encoded: base),
              let room = try? JSONDecoder().decode(Self.self, from: data) else { throw Invalid.invitation }
        let formatter = ISO8601DateFormatter()
        formatter.formatOptions = [.withInternetDateTime, .withFractionalSeconds]
        var expiry = formatter.date(from: room.Expires)
        if expiry == nil {
            formatter.formatOptions = [.withInternetDateTime]
            expiry = formatter.date(from: room.Expires)
        }
        func matches(_ s: String, _ pattern: String) -> Bool {
            s.range(of: pattern, options: .regularExpression) != nil
        }
        func token(_ s: String) -> Bool {
            !s.isEmpty && s.count <= 200 && s != "." && s != ".." && !s.hasSuffix(".") &&
            s == s.trimmingCharacters(in: .whitespacesAndNewlines) &&
            s.rangeOfCharacter(from: CharacterSet.controlCharacters.union(CharacterSet(charactersIn: "/\\:*?\"<>|"))) == nil
        }
        guard room.Format == 1, room.Session.uuidString != "00000000-0000-0000-0000-000000000000",
              !room.Name.isEmpty, room.Name.utf16.count <= 40,
              room.Name.rangeOfCharacter(from: .controlCharacters) == nil,
              matches(room.Secret, "^[A-Fa-f0-9]{64}$"),
              (1...65535).contains(room.GamePort), (1...65535).contains(room.ManifestPort),
              room.GamePort != room.ManifestPort, let expiry, expiry > now,
              expiry <= now.addingTimeInterval(13 * 3600),
              token(room.Environment.GameVersion), token(room.Environment.VersionId),
              room.Environment.LoaderVersion.map(token) ?? true,
              room.Environment.JavaMajor.map({ (1...100).contains($0) }) ?? true,
              ["Vanilla", "Fabric", "Forge", "NeoForge", "Quilt", "OptiFine", "Unknown"].contains(room.Environment.Loader),
              (0...2048).contains(room.Environment.ModCount),
              matches(room.Environment.ModDigest, "^[A-Fa-f0-9]{64}$"),
              (1...8).contains(room.Peers.count) else { throw Invalid.invitation }
        for peer in room.Peers {
            guard peer.utf16.count <= 256, let url = URLComponents(string: peer),
                  ["tcp", "udp", "ws", "wss"].contains(url.scheme ?? ""),
                  let host = url.host, !host.isEmpty, let port = url.port, (1...65535).contains(port),
                  url.user == nil, url.password == nil, url.query == nil, url.fragment == nil,
                  url.path.isEmpty || url.path == "/" else { throw Invalid.invitation }
        }
        return room
    }
}
