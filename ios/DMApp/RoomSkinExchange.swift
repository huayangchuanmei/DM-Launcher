import Foundation
import UIKit
import ImageIO

// R42 uses the session bytes XOR 0x10, followed by length-prefixed JSON.
@MainActor final class RoomSkinExchange {
    private let root: URL
    private let mine: RoomSkinEntry
    private var roster: [String: RoomSkinEntry] = [:]
    private var written: [URL] = []
    private var config: URL?
    private var original: Data?
    private var configured: Data?
    private var worker: Task<Void, Never>?
    private var closed = false

    static func open(profile: UUID, player: String) -> RoomSkinExchange? {
        guard validName(player), let root = try? ResourceStore().instanceDirectory(profile),
              let mods = try? FileManager.default.contentsOfDirectory(at: root.appendingPathComponent("mods"),
                  includingPropertiesForKeys: nil),
              mods.filter({ $0.lastPathComponent.lowercased().contains("customskinloader") &&
                  $0.pathExtension.lowercased() == "jar" }).count == 1 else { return nil }
        do { return try RoomSkinExchange(root: root, player: player) } catch { return nil }
    }

    private static func validName(_ name: String) -> Bool {
        name.range(of: #"^[A-Za-z0-9_]{1,16}$"#, options: .regularExpression) != nil
    }

    private static func png(_ data: Data) -> Data? {
        guard !data.isEmpty, data.count <= 65536,
              let source = CGImageSourceCreateWithData(data as CFData, nil),
              CGImageSourceGetType(source) as String? == "public.png",
              let props = CGImageSourceCopyPropertiesAtIndex(source, 0, nil) as? [CFString: Any],
              props[kCGImagePropertyPixelWidth] as? Int == 64,
              [32, 64].contains(props[kCGImagePropertyPixelHeight] as? Int ?? 0),
              let image = UIImage(data: data), let output = image.pngData(), output.count <= 65536 else { return nil }
        return output
    }

    private init(root: URL, player: String) throws {
        self.root = root
        let folder = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
            .appendingPathComponent("DM/wardrobe")
        let active = folder.appendingPathComponent("active.png")
        let data = UserDefaults.standard.string(forKey: "roomSkinPlayer") == player
            ? (try? Data(contentsOf: active)) : nil
        let image = data.flatMap(Self.png) ?? Data()
        mine = RoomSkinEntry(Name: player, Png: image.base64EncodedString())
        let manager = FileManager.default
        let path = root.appendingPathComponent("CustomSkinLoader/CustomSkinLoader.json")
        var settings: [String: Any] = [:]
        if manager.fileExists(atPath: path.path) {
            let size = try path.resourceValues(forKeys: [.fileSizeKey]).fileSize ?? Int.max
            guard size <= 1_048_576 else { throw CocoaError(.fileReadTooLarge) }
            let bytes = try Data(contentsOf: path)
            guard let json = try JSONSerialization.jsonObject(with: bytes) as? [String: Any] else {
                throw CocoaError(.fileReadCorruptFile)
            }
            original = bytes
            settings = json
        }
        let list = settings["loadlist"] as? [[String: Any]] ?? []
        settings["loadlist"] = [["name": "DMRoom", "type": "Legacy", "skin": "DMRoom/{USERNAME}.png"]] +
            list.filter { $0["name"] as? String != "DMRoom" }
        let bytes = try JSONSerialization.data(withJSONObject: settings, options: [.prettyPrinted, .sortedKeys])
        try manager.createDirectory(at: path.deletingLastPathComponent(), withIntermediateDirectories: true)
        try bytes.write(to: path, options: .atomic)
        config = path
        configured = bytes
        if !image.isEmpty { add(mine) }
    }

    func add(_ item: RoomSkinEntry) {
        guard !closed, Self.validName(item.Name), roster.count < 16,
              roster[item.Name.lowercased()] == nil, item.Png.utf8.count <= 90_000,
              let raw = Data(base64Encoded: item.Png), let image = Self.png(raw) else { return }
        let file = root.appendingPathComponent("CustomSkinLoader/DMRoom").appendingPathComponent(item.Name + ".png")
        do {
            try FileManager.default.createDirectory(at: file.deletingLastPathComponent(), withIntermediateDirectories: true)
            try image.write(to: file, options: .withoutOverwriting)
            written.append(file)
            roster[item.Name.lowercased()] = RoomSkinEntry(Name: item.Name, Png: image.base64EncodedString())
        } catch { return }
    }

    func receive(_ bytes: Data) throws -> Data {
        guard !closed, bytes.count <= 90_000 else { throw URLError(.cannotDecodeContentData) }
        add(try JSONDecoder().decode(RoomSkinEntry.self, from: bytes))
        return try JSONEncoder().encode(roster.values.sorted { $0.Name < $1.Name })
    }

    func join(port: Int, session: UUID) {
        worker?.cancel()
        worker = Task { [weak self] in
            while !Task.isCancelled, let self, !self.closed {
                do {
                    let connection = try await RoomConnection.open(port: port, timeout: 8)
                    defer { connection.close() }
                    var request = RoomManifest.sessionBytes(session)
                    request[0] ^= 0x10
                    let payload = try JSONEncoder().encode(self.mine)
                    request.append(RoomSkinWire.frame(payload))
                    try await connection.send(request)
                    let header = try await connection.read(4)
                    let size = try RoomSkinWire.size(header, limit: RoomSkinWire.responseLimit)
                    let entries = try JSONDecoder().decode([RoomSkinEntry].self, from: await connection.read(size))
                    for entry in entries.prefix(16) { self.add(entry) }
                } catch { }
                try? await Task.sleep(nanoseconds: 6_000_000_000)
            }
        }
    }

    func stop() {
        closed = true
        worker?.cancel()
        worker = nil
        for file in written { try? FileManager.default.removeItem(at: file) }
        written.removeAll()
        if let config, let configured, (try? Data(contentsOf: config)) == configured {
            if let original { try? original.write(to: config, options: .atomic) }
            else { try? FileManager.default.removeItem(at: config) }
        }
    }
}
