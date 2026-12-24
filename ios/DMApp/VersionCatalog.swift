import Combine
import Foundation
import CryptoKit

struct GameVersion: Codable, Identifiable {
    let id: String
    let type: String
    let url: URL
    let sha1: String
}

struct VersionManifest: Codable {
    let versions: [GameVersion]
}

private struct ClientDownload: Decodable {
    let url: URL
    let sha1: String
    let size: Int
}

private struct ClientMetadata: Decodable {
    struct Downloads: Decodable { let client: ClientDownload }
    let downloads: Downloads
}

@MainActor final class VersionCatalog: ObservableObject {
    @Published private(set) var versions: [GameVersion] = []
    @Published private(set) var busy = false
    @Published var error: String?
    private func fetch(_ url: URL) async throws -> Data {
        guard url.scheme == "https" else { throw URLError(.badURL) }
        let (data, response) = try await URLSession.shared.data(from: url)
        guard let http = response as? HTTPURLResponse, (200..<300).contains(http.statusCode) else {
            throw URLError(.badServerResponse)
        }
        return data
    }
    func load() async {
        guard !busy else { return }
        busy = true
        defer { busy = false }
        do {
            let url = URL(string: "https://piston-meta.mojang.com/mc/game/version_manifest_v2.json")!
            versions = try JSONDecoder().decode(VersionManifest.self, from: await fetch(url)).versions
        } catch { self.error = error.localizedDescription }
    }
    func saveMetadata(_ version: GameVersion) async throws {
        let data = try await fetch(version.url)
        let hash = Insecure.SHA1.hash(data: data).map { String(format: "%02x", $0) }.joined()
        guard hash == version.sha1.lowercased() else { throw URLError(.cannotDecodeContentData) }
        let dir = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
            .appendingPathComponent("DM/version-metadata", isDirectory: true)
        try FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        try data.write(to: dir.appendingPathComponent(hash + ".json"), options: .atomic)
    }

    // Stores the original client JAR for this version. Libraries and assets
    // require separate installation before a game can be launched.
    func downloadClient(_ version: GameVersion) async throws {
        let metadata = try await fetch(version.url)
        let digest = Insecure.SHA1.hash(data: metadata).map { String(format: "%02x", $0) }.joined()
        guard digest == version.sha1.lowercased() else { throw URLError(.cannotDecodeContentData) }
        let client = try JSONDecoder().decode(ClientMetadata.self, from: metadata).downloads.client
        guard client.url.scheme == "https", client.sha1.count == 40 else { throw URLError(.badURL) }
        let (temporary, response) = try await URLSession.shared.download(from: client.url)
        defer { try? FileManager.default.removeItem(at: temporary) }
        guard let http = response as? HTTPURLResponse, (200..<300).contains(http.statusCode) else {
            throw URLError(.badServerResponse)
        }
        let handle = try FileHandle(forReadingFrom: temporary)
        defer { try? handle.close() }
        var sha = Insecure.SHA1()
        var size = 0
        while let chunk = try handle.read(upToCount: 1024 * 1024), !chunk.isEmpty {
            sha.update(data: chunk)
            size += chunk.count
        }
        let hash = sha.finalize().map { String(format: "%02x", $0) }.joined()
        guard size == client.size, hash == client.sha1.lowercased() else {
            throw URLError(.cannotDecodeContentData)
        }
        let dir = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
            .appendingPathComponent("DM/clients", isDirectory: true)
        try FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        let destination = dir.appendingPathComponent(hash + ".jar")
        if !FileManager.default.fileExists(atPath: destination.path) {
            try FileManager.default.copyItem(at: temporary, to: destination)
        }
    }
}
