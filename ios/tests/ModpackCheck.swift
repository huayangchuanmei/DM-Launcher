import Foundation

enum LightLoader: String { case Fabric, Quilt }

@main struct ModpackCheck {
    static func main() async throws {
        let root = URL(fileURLWithPath: CommandLine.arguments[1], isDirectory: true)
        let id = UUID()
        let manifest = try await ModpackImporter.importPack(root.appendingPathComponent("vanilla.zip"),
                                                             gameRoot: root, profileID: id)
        guard manifest.game == "1.16.5", manifest.loader == nil else { fatalError("Invalid manifest") }
        let instance = root.appendingPathComponent("DM/instances").appendingPathComponent(id.uuidString)
        guard try Data(contentsOf: instance.appendingPathComponent("config/example.txt")) == Data("client".utf8),
              try Data(contentsOf: instance.appendingPathComponent("mods/example.txt")) == Data("mod".utf8)
        else { fatalError("Invalid overrides") }
        let rejected = UUID()
        do {
            _ = try await ModpackImporter.importPack(root.appendingPathComponent("forge.zip"),
                                                     gameRoot: root, profileID: rejected)
            fatalError("Accepted unsupported loader")
        } catch {}
        guard !FileManager.default.fileExists(atPath: root.appendingPathComponent("DM/instances")
            .appendingPathComponent(rejected.uuidString).path) else { fatalError("Partial instance") }
        print("PASS: Modrinth overrides and unsupported loader rollback")
    }
}
