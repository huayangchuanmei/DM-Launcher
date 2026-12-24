import Foundation
import CryptoKit

enum InstanceArchiveImporter {
    private static func validToken(_ value: String) -> Bool {
        value.range(of: #"^[A-Za-z0-9][A-Za-z0-9._+-]{0,159}$"#, options: .regularExpression) != nil
    }
    private static func digest(_ url: URL) throws -> SHA256.Digest {
        let input = try FileHandle(forReadingFrom: url)
        defer { try? input.close() }
        var hash = SHA256()
        while let chunk = try input.read(upToCount: 65536), !chunk.isEmpty {
            try Task.checkCancellation()
            hash.update(data: chunk)
        }
        return hash.finalize()
    }
    private static func profile(for root: URL) throws -> Profile {
        let versions = root.appendingPathComponent("versions", isDirectory: true)
        let folders = try FileManager.default.contentsOfDirectory(at: versions, includingPropertiesForKeys: [.isDirectoryKey])
        var candidates: [(String, [String: Any])] = []
        for folder in folders {
            let id = folder.lastPathComponent
            guard validToken(id) else { continue }
            let json = folder.appendingPathComponent(id + ".json")
            guard FileManager.default.fileExists(atPath: json.path) else { continue }
            let size = try json.resourceValues(forKeys: [.fileSizeKey]).fileSize ?? 0
            guard size > 0, size <= 4 * 1024 * 1024,
                  let data = try JSONSerialization.jsonObject(with: Data(contentsOf: json)) as? [String: Any],
                  data["id"] as? String == id else { throw CocoaError(.fileReadCorruptFile) }
            candidates.append((id, data))
        }
        let selected: String? = {
            let file = root.appendingPathComponent("launcher_profiles.json")
            guard let size = try? file.resourceValues(forKeys: [.fileSizeKey]).fileSize, size <= 4 * 1024 * 1024,
                  let data = try? Data(contentsOf: file),
                  let json = try? JSONSerialization.jsonObject(with: data) as? [String: Any],
                  let key = json["selectedProfile"] as? String,
                  let profiles = json["profiles"] as? [String: [String: Any]] else { return nil }
            return profiles[key]?["lastVersionId"] as? String
        }()
        let chosen = candidates.count == 1 ? candidates.first : candidates.first(where: { $0.0 == selected })
        guard let (id, metadata) = chosen else {
            throw NSError(domain: "DM.InstanceImport", code: 1, userInfo: [
                NSLocalizedDescriptionKey: "无法确定游戏版本。请单独打包一个版本，或包含选中版本的 launcher_profiles.json。"
            ])
        }
        let base = metadata["inheritsFrom"] as? String
        guard base == nil || validToken(base!) else { throw CocoaError(.fileReadCorruptFile) }
        var loader: String?
        var loaderVersion: String?
        let libraries = metadata["libraries"] as? [[String: Any]] ?? []
        let prefixes = [("net.fabricmc:fabric-loader:", "fabric"), ("org.quiltmc:quilt-loader:", "quilt"),
                        ("net.minecraftforge:forge:", "forge"), ("net.neoforged:neoforge:", "neoforge")]
        for library in libraries {
            guard let coordinate = library["name"] as? String,
                  let match = prefixes.first(where: { coordinate.hasPrefix($0.0) }) else { continue }
            var version = String(coordinate.dropFirst(match.0.count))
            if match.1 == "forge", let base, version.hasPrefix(base + "-") {
                version = String(version.dropFirst(base.count + 1))
            }
            guard validToken(version) else { throw CocoaError(.fileReadCorruptFile) }
            loader = match.1
            loaderVersion = version
            break
        }
        guard base == nil || loader != nil else { throw CocoaError(.fileReadUnsupportedScheme) }
        return Profile(name: id, version: id, baseVersion: base, loader: loader, loaderVersion: loaderVersion)
    }

    // Shared files are never overwritten. Roll back newly copied files on failure.
    private static func merge(_ source: URL, into destination: URL, created: inout [URL]) throws {
        let manager = FileManager.default
        guard manager.fileExists(atPath: source.path) else { return }
        var enumerationError: Error?
        guard let enumerator = manager.enumerator(at: source, includingPropertiesForKeys: [.isDirectoryKey, .isSymbolicLinkKey],
            options: [], errorHandler: { _, error in enumerationError = error; return false }) else { throw CocoaError(.fileReadUnknown) }
        let prefix = source.path + "/"
        try manager.createDirectory(at: destination, withIntermediateDirectories: true)
        while let file = enumerator.nextObject() as? URL {
            try Task.checkCancellation()
            let values = try file.resourceValues(forKeys: [.isDirectoryKey, .isSymbolicLinkKey])
            guard values.isSymbolicLink != true, file.path.hasPrefix(prefix) else { throw CocoaError(.fileReadNoPermission) }
            let target = destination.appendingPathComponent(String(file.path.dropFirst(prefix.count)))
            if manager.fileExists(atPath: target.path),
               (try target.resourceValues(forKeys: [.isSymbolicLinkKey])).isSymbolicLink == true {
                throw CocoaError(.fileWriteNoPermission)
            }
            if values.isDirectory == true {
                try manager.createDirectory(at: target, withIntermediateDirectories: true)
            } else if manager.fileExists(atPath: target.path) {
                guard try digest(file) == digest(target) else { throw CocoaError(.fileWriteFileExists) }
            } else {
                try manager.createDirectory(at: target.deletingLastPathComponent(), withIntermediateDirectories: true)
                try manager.copyItem(at: file, to: target)
                created.append(target)
            }
        }
        if let enumerationError { throw enumerationError }
    }

    static func importInstance(_ source: URL, gameRoot: URL) throws -> Profile {
        let manager = FileManager.default
        let instances = gameRoot.appendingPathComponent("DM/instances", isDirectory: true)
        try manager.createDirectory(at: instances, withIntermediateDirectories: true)
        let stage = instances.appendingPathComponent(".import-" + UUID().uuidString, isDirectory: true)
        try WorldArchive.extractInstance(source, to: stage)
        defer { try? manager.removeItem(at: stage) }
        var roots: [URL] = []
        var enumerationError: Error?
        guard let directories = manager.enumerator(at: stage, includingPropertiesForKeys: [.isDirectoryKey],
            options: [], errorHandler: { _, error in enumerationError = error; return false }) else {
            throw CocoaError(.fileReadUnknown)
        }
        if manager.fileExists(atPath: stage.appendingPathComponent("versions").path) { roots.append(stage) }
        for case let folder as URL in directories {
            if directories.level > 4 { directories.skipDescendants(); continue }
            if folder.lastPathComponent == "versions",
               (try folder.resourceValues(forKeys: [.isDirectoryKey])).isDirectory == true {
                roots.append(folder.deletingLastPathComponent())
                directories.skipDescendants()
            }
        }
        if let enumerationError { throw enumerationError }
        guard roots.count == 1, let root = roots.first else { throw CocoaError(.fileReadCorruptFile) }
        let profile = try profile(for: root)
        var created: [URL] = []
        do {
            for shared in ["versions", "libraries", "assets", "resources"] {
                let folder = root.appendingPathComponent(shared, isDirectory: true)
                try merge(folder, into: gameRoot.appendingPathComponent(shared, isDirectory: true), created: &created)
                if manager.fileExists(atPath: folder.path) { try manager.removeItem(at: folder) }
            }
            let target = instances.appendingPathComponent(profile.id.uuidString, isDirectory: true)
            try manager.moveItem(at: root, to: target)
            return profile
        } catch {
            for file in created.reversed() { try? manager.removeItem(at: file) }
            throw error
        }
    }
}
