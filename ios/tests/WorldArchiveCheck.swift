import Foundation

// The importer uses the same stored properties as the application profile.
struct Profile {
    var id = UUID()
    var name: String
    var version: String
    var favorite: Bool? = nil
    var baseVersion: String? = nil
    var loader: String? = nil
    var loaderVersion: String? = nil
}

@main struct WorldArchiveCheck {
    static func main() throws {
        var recovery = RoomRecovery()
        guard recovery.observe(online: false, now: 0) == .wait,
              recovery.observe(online: false, now: 15) == .restart,
              recovery.observe(online: false, now: 39) == .restart,
              recovery.observe(online: false, now: 84) == .restart,
              recovery.observe(online: false, now: 114) == .paused,
              recovery.observe(online: true, now: 115) == .recovered,
              recovery.observe(online: true, now: 145) == .online,
              recovery.attempts == 0 else { fatalError("Invalid recovery transitions") }
        let fixtures = URL(fileURLWithPath: CommandLine.arguments[1], isDirectory: true)
        let output = fixtures.appendingPathComponent("saves", isDirectory: true)
        try FileManager.default.createDirectory(at: output, withIntermediateDirectories: true)
        try WorldArchive.importWorld(fixtures.appendingPathComponent("world.zip"), into: output)
        let level = try Data(contentsOf: output.appendingPathComponent("world/level.dat"))
        guard level == Data("level fixture".utf8) else { fatalError("Incorrect extracted content") }
        let exported = fixtures.appendingPathComponent("export.zip")
        try WorldArchive.exportWorld(output.appendingPathComponent("world"), to: exported)
        try WorldArchive.importWorld(exported, into: output)
        let roundTrip = try Data(contentsOf: output.appendingPathComponent("export/level.dat"))
        guard roundTrip == level else { fatalError("Incorrect round-trip content") }
        for name in ["traversal", "link", "crc", "duplicate"] {
            do {
                try WorldArchive.importWorld(fixtures.appendingPathComponent(name + ".zip"), into: output)
                fatalError("Accepted invalid archive: " + name)
            } catch {
                guard !FileManager.default.fileExists(atPath: output.appendingPathComponent(name).path) else {
                    fatalError("Partial import: " + name)
                }
            }
        }
        let game = fixtures.appendingPathComponent("game", isDirectory: true)
        let first = try InstanceArchiveImporter.importInstance(fixtures.appendingPathComponent("instance.zip"), gameRoot: game)
        let second = try InstanceArchiveImporter.importInstance(fixtures.appendingPathComponent("instance.zip"), gameRoot: game)
        guard first.id != second.id, first.version == "1.16.5" else { fatalError("Invalid imported profiles") }
        do {
            _ = try InstanceArchiveImporter.importInstance(fixtures.appendingPathComponent("conflict.zip"), gameRoot: game)
            fatalError("Accepted conflicting shared version")
        } catch {}
        let version = try Data(contentsOf: game.appendingPathComponent("versions/1.16.5/1.16.5.json"))
        guard version == Data(#"{"id":"1.16.5"}"#.utf8) else { fatalError("Overwrote shared version") }
        let world = fixtures.appendingPathComponent("packworld")
        let backup = fixtures.appendingPathComponent("pack-backup.zip")
        try WorldDataPacks.setEnabled(world, pack: "example.zip", enabled: true, backup: backup)
        guard try WorldDataPacks.enabled(world, pack: "example.zip") else { fatalError("Pack not enabled") }
        try WorldDataPacks.restore(world, from: backup, backup: fixtures.appendingPathComponent("before-restore.zip"))
        guard try !WorldDataPacks.enabled(world, pack: "example.zip") else { fatalError("Pack restore failed") }
        print("PASS: world archive, data packs, recovery and instance import fixtures")
    }
}
