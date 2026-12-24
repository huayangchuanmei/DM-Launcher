import Foundation
import Combine
import CryptoKit

private struct GameDownload: Decodable {
    let url: URL
    let sha1: String
    let size: Int
}
private struct GameLibrary: Decodable {
    struct Downloads: Decodable {
        struct Artifact: Decodable {
            let path: String
            let url: URL
            let sha1: String
            let size: Int
        }
        let artifact: Artifact?
    }
    struct Rule: Decodable {
        struct OS: Decodable {
            let name: String?
            let arch: String?
            let version: String?
        }
        let action: String
        let os: OS?
        let features: [String: Bool]?
    }
    let downloads: Downloads?
    let rules: [Rule]?
}
private struct GameMetadata: Decodable {
    struct AssetIndex: Decodable {
        let id: String
        let url: URL
        let sha1: String
        let size: Int
    }
    let libraries: [GameLibrary]
    let assetIndex: AssetIndex?
    let downloads: [String: GameDownload]
}
private struct AssetObjects: Decodable {
    struct Object: Decodable {
        let hash: String
        let size: Int
    }
    let objects: [String: Object]
}

struct GameLaunchPlan {
    let mainClass: String
    let classpath: [URL]
    let gameDirectory: URL
    let assetDirectory: URL
    let assetIndex: String
    let javaMajor: Int
}

@MainActor final class GameFiles: ObservableObject {
    @Published private(set) var running = false
    @Published private(set) var progress = ""
    @Published var result: String?

    private var root: URL {
        FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
            .appendingPathComponent("DM/game", isDirectory: true)
    }
    private func safePath(_ path: String) throws -> URL {
        let parts = path.split(separator: "/", omittingEmptySubsequences: false)
        guard !parts.isEmpty, parts.allSatisfy({ !$0.isEmpty && $0 != "." && $0 != ".." &&
            !$0.contains("\\") && !$0.contains(":") }) else { throw URLError(.badURL) }
        return parts.reduce(root) { $0.appendingPathComponent(String($1)) }
    }
    private func validHash(_ hash: String) -> Bool {
        hash.count == 40 && hash.allSatisfy { $0.isHexDigit && $0.isASCII }
    }
    private func verify(_ file: URL, hash: String, size: Int) throws -> Bool {
        guard FileManager.default.fileExists(atPath: file.path) else { return false }
        let handle = try FileHandle(forReadingFrom: file)
        defer { try? handle.close() }
        var digest = Insecure.SHA1()
        var bytes = 0
        while let chunk = try handle.read(upToCount: 1024 * 1024), !chunk.isEmpty {
            bytes += chunk.count
            if bytes > size { return false }
            digest.update(data: chunk)
        }
        return bytes == size && digest.finalize().map { String(format: "%02x", $0) }.joined() == hash.lowercased()
    }
    private func download(_ url: URL, path: String, hash: String, size: Int) async throws -> URL {
        try Task.checkCancellation()
        guard url.scheme == "https", validHash(hash), size >= 0, size <= 512 * 1024 * 1024 else {
            throw URLError(.badURL)
        }
        let target = try safePath(path)
        if try verify(target, hash: hash, size: size) { return target }
        let (temp, response) = try await URLSession.shared.download(from: url)
        defer { try? FileManager.default.removeItem(at: temp) }
        guard let http = response as? HTTPURLResponse, (200..<300).contains(http.statusCode),
              try verify(temp, hash: hash, size: size) else { throw URLError(.cannotDecodeContentData) }
        try FileManager.default.createDirectory(at: target.deletingLastPathComponent(), withIntermediateDirectories: true)
        // Atomic replacement preserves the previous file if writing fails.
        if FileManager.default.fileExists(atPath: target.path) {
            _ = try FileManager.default.replaceItemAt(target, withItemAt: temp)
        } else {
            try FileManager.default.moveItem(at: temp, to: target)
        }
        return target
    }
    private func allowed(_ library: GameLibrary) throws -> Bool {
        guard let rules = library.rules else { return true }
        var allow = false
        for rule in rules {
            if let os = rule.os {
                if let name = os.name, name != "osx" { continue }
                #if arch(x86_64)
                let archName = "x86_64"
                #else
                let archName = "aarch64"
                #endif
                if let arch = os.arch, arch.range(of: archName, options: .regularExpression) == nil { continue }
                // macOS version rules do not describe the iOS runtime.
                if os.version != nil { continue }
            }
            if let features = rule.features, features.values.contains(true) { continue }
            allow = rule.action == "allow"
        }
        return allow
    }
    // Constructs the verified Java classpath for the native runtime adapter.
    // Native libraries and the renderer are supplied by that adapter.
    func launchPlan(version: String, profile: UUID) throws -> GameLaunchPlan {
        guard version.range(of: "^[A-Za-z0-9._+-]+$", options: .regularExpression) != nil,
              version != ".", version != ".." else { throw URLError(.badURL) }
        let file = try safePath("versions/\(version)/version.json")
        let data = try Data(contentsOf: file)
        let metadata = try JSONDecoder().decode(GameMetadata.self, from: data)
        guard let raw = try JSONSerialization.jsonObject(with: data) as? [String: Any],
              let main = raw["mainClass"] as? String, !main.isEmpty,
              let client = metadata.downloads["client"],
              let assets = metadata.assetIndex else { throw URLError(.cannotDecodeContentData) }
        let clientFile = try safePath("versions/\(version)/client.jar")
        guard try verify(clientFile, hash: client.sha1, size: client.size) else {
            throw URLError(.fileDoesNotExist)
        }
        var classpath: [URL] = []
        for library in metadata.libraries where try allowed(library) {
            guard let artifact = library.downloads?.artifact else { continue }
            let path = try safePath("libraries/" + artifact.path)
            guard try verify(path, hash: artifact.sha1, size: artifact.size) else {
                throw URLError(.fileDoesNotExist)
            }
            classpath.append(path)
        }
        classpath.append(clientFile)
        let instance = try safePath("instances/" + profile.uuidString)
        try FileManager.default.createDirectory(at: instance, withIntermediateDirectories: true)
        let java = (raw["javaVersion"] as? [String: Any])?["majorVersion"] as? Int ?? 8
        return GameLaunchPlan(mainClass: main, classpath: classpath, gameDirectory: instance,
                             assetDirectory: try safePath("assets"), assetIndex: assets.id, javaMajor: java)
    }
    // Native host profiles use the standard versions/<id>/<id>.json layout.
    // Loader profiles may inherit the Java requirement from the base version.
    func requiredJava(version: String) throws -> Int {
        #if DM_HOST
        guard let pointer = getenv("GAME_DIR") else { throw CocoaError(.fileNoSuchFile) }
        let root = URL(fileURLWithPath: String(cString: pointer), isDirectory: true)
        var current = version
        var visited = Set<String>()
        for _ in 0..<16 {
            guard current.range(of: "^[A-Za-z0-9][A-Za-z0-9._+-]{0,159}$", options: .regularExpression) != nil,
                  visited.insert(current).inserted else { throw URLError(.cannotDecodeContentData) }
            let file = root.appendingPathComponent("versions").appendingPathComponent(current)
                .appendingPathComponent(current + ".json")
            let size = try file.resourceValues(forKeys: [.fileSizeKey]).fileSize ?? 0
            guard size > 0, size <= 4 * 1024 * 1024,
                  let metadata = try JSONSerialization.jsonObject(with: Data(contentsOf: file)) as? [String: Any]
            else { throw URLError(.cannotDecodeContentData) }
            if let major = (metadata["javaVersion"] as? [String: Any])?["majorVersion"] as? Int {
                guard (1...100).contains(major) else { throw URLError(.cannotDecodeContentData) }
                return major
            }
            guard let parent = metadata["inheritsFrom"] as? String else { return 8 }
            current = parent
        }
        throw URLError(.cannotDecodeContentData)
        #else
        return try launchPlan(version: version, profile: UUID()).javaMajor
        #endif
    }
    func hasInstalledHostProfile(version: String, baseVersion: String) throws -> Bool {
        #if DM_HOST
        guard version.range(of: "^[A-Za-z0-9][A-Za-z0-9._+-]{0,159}$", options: .regularExpression) != nil,
              baseVersion.range(of: "^[A-Za-z0-9][A-Za-z0-9._+-]{0,159}$", options: .regularExpression) != nil,
              let pointer = getenv("GAME_DIR") else { return false }
        let root = URL(fileURLWithPath: String(cString: pointer), isDirectory: true)
        let metadataName = version + ".json"
        #else
        guard version.range(of: "^[A-Za-z0-9][A-Za-z0-9._+-]{0,159}$", options: .regularExpression) != nil,
              baseVersion.range(of: "^[A-Za-z0-9][A-Za-z0-9._+-]{0,159}$", options: .regularExpression) != nil else {
            return false
        }
        let root = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
            .appendingPathComponent("DM/game", isDirectory: true)
        let metadataName = "version.json"
        #endif
        let file = root.appendingPathComponent("versions").appendingPathComponent(version)
            .appendingPathComponent(metadataName)
        let size = try file.resourceValues(forKeys: [.fileSizeKey]).fileSize ?? 0
        guard size > 0, size <= 4 * 1024 * 1024,
              let metadata = try JSONSerialization.jsonObject(with: Data(contentsOf: file)) as? [String: Any],
              metadata["id"] as? String == version else { return false }
        return (metadata["inheritsFrom"] as? String ?? version) == baseVersion
    }

    func offlineArguments(version: String, profile: UUID, player: String, width: Int, height: Int, session: MinecraftSession? = nil) throws -> [String] {
        let plan = try launchPlan(version: version, profile: profile)
        let data = try Data(contentsOf: safePath("versions/\(version)/version.json"))
        return try LaunchArguments.legacy(metadata: data, plan: plan, version: version,
                                          player: player, width: width, height: height, session: session)
    }
    func prepare(version: String) async {
        guard !running else { return }
        running = true
        defer { running = false; progress = "" }
        do {
            guard !version.isEmpty, version.count <= 200,
                  version.range(of: "^[A-Za-z0-9._+-]+$", options: .regularExpression) != nil,
                  version != ".", version != ".." else { throw URLError(.badURL) }
            progress = "读取版本目录"
            let manifestURL = URL(string: "https://piston-meta.mojang.com/mc/game/version_manifest_v2.json")!
            let (manifest, response) = try await URLSession.shared.data(from: manifestURL)
            guard let http = response as? HTTPURLResponse, (200..<300).contains(http.statusCode),
                  let entry = try JSONDecoder().decode(VersionManifest.self, from: manifest).versions.first(where: { $0.id == version }),
                  entry.url.scheme == "https" else { throw URLError(.badServerResponse) }
            let (metadata, metaResponse) = try await URLSession.shared.data(from: entry.url)
            guard let metaHTTP = metaResponse as? HTTPURLResponse, (200..<300).contains(metaHTTP.statusCode),
                  Insecure.SHA1.hash(data: metadata).map({ String(format: "%02x", $0) }).joined() == entry.sha1.lowercased()
            else { throw URLError(.cannotDecodeContentData) }
            let info = try JSONDecoder().decode(GameMetadata.self, from: metadata)
            guard let client = info.downloads["client"] else { throw URLError(.cannotDecodeContentData) }
            _ = try await download(client.url, path: "versions/\(version)/client.jar", hash: client.sha1, size: client.size)
            let libraries = info.libraries.filter { (try? allowed($0)) == true }.compactMap { $0.downloads?.artifact }
            for (index, item) in libraries.enumerated() {
                progress = "依赖库 \(index + 1)/\(libraries.count)"
                _ = try await download(item.url, path: "libraries/" + item.path, hash: item.sha1, size: item.size)
            }
            if let asset = info.assetIndex {
                guard asset.id.range(of: "^[A-Za-z0-9._-]+$", options: .regularExpression) != nil,
                      asset.id != ".", asset.id != ".." else { throw URLError(.badURL) }
                let indexFile = try await download(asset.url, path: "assets/indexes/" + asset.id + ".json",
                                                   hash: asset.sha1, size: asset.size)
                let objects = try JSONDecoder().decode(AssetObjects.self, from: Data(contentsOf: indexFile)).objects
                for (index, item) in objects.values.enumerated() {
                    try Task.checkCancellation()
                    guard validHash(item.hash) else { throw URLError(.badURL) }
                    let hash = item.hash.lowercased()
                    let key = String(hash.prefix(2)) + "/" + hash
                    progress = "游戏资源 \(index + 1)/\(objects.count)"
                    _ = try await download(URL(string: "https://resources.download.minecraft.net/" + key)!,
                                           path: "assets/objects/" + key, hash: hash, size: item.size)
                }
            }
            let metaFile = try safePath("versions/\(version)/version.json")
            try metadata.write(to: metaFile, options: .atomic)
            result = "游戏文件准备完成。图形原生库和运行时仍需单独接入。"
        } catch { result = error.localizedDescription }
    }
}
