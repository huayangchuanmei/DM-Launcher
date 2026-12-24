import Foundation
import CryptoKit

// Modrinth client packs are imported into a new instance only.
enum ModpackImporter {
    private struct Index: Decodable {
        struct File: Decodable {
            let path: String
            let hashes: [String: String]
            let env: [String: String]?
            let downloads: [URL]
            let fileSize: Int
        }
        let formatVersion: Int
        let game: String
        let name: String
        let dependencies: [String: String]
        let files: [File]
    }

    struct Manifest {
        let name: String
        let game: String
        let loader: LightLoader?
        let loaderVersion: String?
    }

    private static func token(_ text: String) -> Bool {
        text.range(of: #"^[A-Za-z0-9][A-Za-z0-9._+-]{0,199}$"#, options: .regularExpression) != nil
    }
    private static func relative(_ path: String) throws -> URL {
        let parts = path.split(separator: "/", omittingEmptySubsequences: false)
        guard !parts.isEmpty, parts.allSatisfy({
            !$0.isEmpty && $0 != "." && $0 != ".." && !$0.contains("\\") &&
            !$0.contains(":") && String($0).rangeOfCharacter(from: .controlCharacters) == nil
        }) else { throw CocoaError(.fileReadCorruptFile) }
        return URL(fileURLWithPath: path, relativeTo: URL(fileURLWithPath: "/"))
    }
    private static func allowedURL(_ url: URL) -> Bool {
        url.scheme == "https" && url.host?.lowercased() == "cdn.modrinth.com" &&
        url.user == nil && url.password == nil && (url.port == nil || url.port == 443)
    }
    private static func verify(_ file: URL, size: Int, hash: String) throws {
        guard size >= 0, size <= 512 * 1024 * 1024, hash.count == 128,
              hash.allSatisfy({ $0.isASCII && $0.isHexDigit }) else { throw CocoaError(.fileReadCorruptFile) }
        let handle = try FileHandle(forReadingFrom: file)
        defer { try? handle.close() }
        var digest = SHA512()
        var count = 0
        while let chunk = try handle.read(upToCount: 65536), !chunk.isEmpty {
            try Task.checkCancellation()
            count += chunk.count
            guard count <= size else { throw CocoaError(.fileReadCorruptFile) }
            digest.update(data: chunk)
        }
        guard count == size, digest.finalize().map({ String(format: "%02x", $0) }).joined() == hash.lowercased()
        else { throw CocoaError(.fileReadCorruptFile) }
    }

    private static func mergeOverrides(from extracted: URL, into stage: URL) throws {
        let manager = FileManager.default
        for prefix in ["overrides", "client-overrides"] {
            let folder = extracted.appendingPathComponent(prefix, isDirectory: true)
            guard manager.fileExists(atPath: folder.path) else { continue }
            var enumerationError: Error?
            guard let children = manager.enumerator(at: folder, includingPropertiesForKeys: [.isDirectoryKey],
                options: [], errorHandler: { _, error in enumerationError = error; return false }) else {
                throw CocoaError(.fileReadUnknown)
            }
            while let child = children.nextObject() as? URL {
                try Task.checkCancellation()
                let suffix = String(child.path.dropFirst(folder.path.count + 1))
                _ = try relative(suffix)
                let destination = stage.appendingPathComponent(suffix)
                if try child.resourceValues(forKeys: [.isDirectoryKey]).isDirectory == true {
                    try manager.createDirectory(at: destination, withIntermediateDirectories: true)
                } else {
                    try manager.createDirectory(at: destination.deletingLastPathComponent(), withIntermediateDirectories: true)
                    if manager.fileExists(atPath: destination.path) { try manager.removeItem(at: destination) }
                    try manager.copyItem(at: child, to: destination)
                }
            }
            if let enumerationError { throw enumerationError }
        }
    }

    static func importPack(_ source: URL, gameRoot: URL, profileID: UUID) async throws -> Manifest {
        let access = source.startAccessingSecurityScopedResource()
        defer { if access { source.stopAccessingSecurityScopedResource() } }
        let manager = FileManager.default
        let instances = gameRoot.appendingPathComponent("DM/instances", isDirectory: true)
        try manager.createDirectory(at: instances, withIntermediateDirectories: true)
        let workspace = instances.appendingPathComponent(".pack-" + UUID().uuidString, isDirectory: true)
        try manager.createDirectory(at: workspace, withIntermediateDirectories: true)
        defer { try? manager.removeItem(at: workspace) }
        let extracted = workspace.appendingPathComponent("archive", isDirectory: true)
        try WorldArchive.extractInstance(source, to: extracted)
        let indexFile = extracted.appendingPathComponent("modrinth.index.json")
        let size = try indexFile.resourceValues(forKeys: [.fileSizeKey]).fileSize ?? 0
        guard size > 0, size <= 16 * 1024 * 1024 else { throw CocoaError(.fileReadCorruptFile) }
        let index = try JSONDecoder().decode(Index.self, from: Data(contentsOf: indexFile))
        guard index.formatVersion == 1, index.game == "minecraft", index.files.count <= 10000,
              let game = index.dependencies["minecraft"], token(game) else { throw CocoaError(.fileReadCorruptFile) }
        let loaders: [(String, LightLoader)] = [("fabric-loader", .Fabric), ("quilt-loader", .Quilt)]
        guard index.dependencies.keys.allSatisfy({ key in key == "minecraft" || loaders.contains(where: { $0.0 == key }) }) else {
            throw CocoaError(.fileReadUnsupportedScheme)
        }
        let selected = loaders.compactMap { key, loader -> (LightLoader, String)? in
            guard let version = index.dependencies[key] else { return nil }
            return (loader, version)
        }
        guard selected.count <= 1, selected.first.map({ token($0.1) }) ?? true else {
            throw CocoaError(.fileReadCorruptFile)
        }
        let target = instances.appendingPathComponent(profileID.uuidString, isDirectory: true)
        guard !manager.fileExists(atPath: target.path) else { throw CocoaError(.fileWriteFileExists) }
        let stage = workspace.appendingPathComponent("instance", isDirectory: true)
        try manager.createDirectory(at: stage, withIntermediateDirectories: true)
        var seen = Set<String>()
        var total = 0
        for file in index.files where file.env?["client"] != "unsupported" {
            try Task.checkCancellation()
            _ = try relative(file.path)
            guard seen.insert(file.path.lowercased()).inserted,
                  file.fileSize >= 0, file.fileSize <= 512 * 1024 * 1024,
                  let hash = file.hashes["sha512"], let url = file.downloads.first(where: allowedURL)
            else { throw CocoaError(.fileReadCorruptFile) }
            total += file.fileSize
            guard total <= 2_147_483_648 else { throw CocoaError(.fileReadTooLarge) }
            let (temp, response) = try await URLSession.shared.download(from: url)
            defer { try? manager.removeItem(at: temp) }
            guard let http = response as? HTTPURLResponse, (200..<300).contains(http.statusCode),
                  let finalURL = response.url, allowedURL(finalURL) else { throw URLError(.badServerResponse) }
            try verify(temp, size: file.fileSize, hash: hash)
            let destination = stage.appendingPathComponent(file.path)
            try manager.createDirectory(at: destination.deletingLastPathComponent(), withIntermediateDirectories: true)
            try manager.copyItem(at: temp, to: destination)
        }
        try Self.mergeOverrides(from: extracted, into: stage)
        try manager.moveItem(at: stage, to: target)
        return Manifest(name: String(index.name.prefix(100)), game: game,
                        loader: selected.first?.0, loaderVersion: selected.first?.1)
    }
}
