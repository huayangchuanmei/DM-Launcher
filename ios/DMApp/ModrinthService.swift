import Foundation
import Combine
import CryptoKit

struct ModProject: Decodable, Identifiable {
    let project_id: String
    let title: String
    let description: String
    var id: String { project_id }
}
private struct SearchResponse: Decodable { let hits: [ModProject] }

struct ModVersion: Decodable, Identifiable {
    struct Dependency: Decodable {
        let version_id: String?
        let project_id: String?
        let dependency_type: String
    }
    struct File: Decodable, Identifiable {
        let url: URL
        let filename: String
        let primary: Bool
        let size: Int
        let hashes: [String: String]
        var id: String { url.absoluteString }
    }
    let id: String
    let name: String
    let version_number: String
    let files: [File]
    let dependencies: [Dependency]?
    let game_versions: [String]?
    let loaders: [String]?
}

@MainActor final class ModrinthService: ObservableObject {
    @Published var projects: [ModProject] = []
    @Published var versions: [ModVersion] = []
    @Published var busy = false
    @Published var error: String?

    private func request(_ path: String, query: [URLQueryItem]) async throws -> Data {
        var url = URLComponents()
        url.scheme = "https"
        url.host = "api.modrinth.com"
        url.path = "/v2/" + path
        url.queryItems = query
        guard let address = url.url else { throw URLError(.badURL) }
        var request = URLRequest(url: address)
        request.setValue("DMLauncher/0.1 (iOS development)", forHTTPHeaderField: "User-Agent")
        let (data, response) = try await URLSession.shared.data(for: request)
        guard let http = response as? HTTPURLResponse, (200..<300).contains(http.statusCode) else {
            throw URLError(.badServerResponse)
        }
        return data
    }
    private func jsonArray(_ value: String) throws -> String {
        String(decoding: try JSONEncoder().encode([value]), as: UTF8.self)
    }
    func search(_ text: String, game: String, loader: String? = nil, kind: ResourceKind = .mods) async {
        guard !busy else { return }
        busy = true
        defer { busy = false }
        do {
            let type = kind == .resourcepacks ? "resourcepack" : kind == .shaderpacks ? "shader" : "mod"
            var filters = [["project_type:" + type], ["versions:" + game]]
            if let loader { filters.append(["categories:" + loader]) }
            let facets = try JSONEncoder().encode(filters)
            let data = try await request("search", query: [
                URLQueryItem(name: "query", value: text),
                URLQueryItem(name: "facets", value: String(decoding: facets, as: UTF8.self))
            ])
            projects = try JSONDecoder().decode(SearchResponse.self, from: data).hits
            error = nil
        } catch { self.error = error.localizedDescription }
    }
    func loadVersions(_ project: ModProject, game: String, loader: String? = nil) async {
        guard !busy else { return }
        busy = true
        versions = []
        defer { busy = false }
        do {
            var query = [URLQueryItem(name: "game_versions", value: try jsonArray(game))]
            if let loader { query.append(URLQueryItem(name: "loaders", value: try jsonArray(loader))) }
            let data = try await request("project/" + project.id + "/version", query: query)
            versions = try JSONDecoder().decode([ModVersion].self, from: data)
            error = nil
        } catch { self.error = error.localizedDescription }
    }
    private func download(_ file: ModVersion.File, kind: ResourceKind, to destination: URL) async throws {
        guard file.url.scheme == "https", file.url.host == "cdn.modrinth.com",
              file.filename == URL(fileURLWithPath: file.filename).lastPathComponent,
              file.filename.lowercased().hasSuffix(kind == .mods ? ".jar" : ".zip"), file.size > 0,
              file.size <= 512 * 1024 * 1024, let expected = file.hashes["sha512"] else {
            throw URLError(.badURL)
        }
        let (temp, response) = try await URLSession.shared.download(from: file.url)
        defer { try? FileManager.default.removeItem(at: temp) }
        guard let http = response as? HTTPURLResponse, (200..<300).contains(http.statusCode),
              http.url?.scheme == "https", http.url?.host == "cdn.modrinth.com" else {
            throw URLError(.badServerResponse)
        }
        let valid = try await Task.detached(priority: .utility) { try Self.matches(temp, file: file) }.value
        guard valid, expected.count == 128 else { throw URLError(.cannotDecodeContentData) }
        try FileManager.default.moveItem(at: temp, to: destination)
    }
    nonisolated private static func matches(_ url: URL, file: ModVersion.File) throws -> Bool {
        guard let expected = file.hashes["sha512"],
              (try url.resourceValues(forKeys: [.isRegularFileKey, .isSymbolicLinkKey, .fileSizeKey])).isRegularFile == true,
              (try url.resourceValues(forKeys: [.isSymbolicLinkKey])).isSymbolicLink != true,
              (try url.resourceValues(forKeys: [.fileSizeKey])).fileSize == file.size else { return false }
        let handle = try FileHandle(forReadingFrom: url)
        defer { try? handle.close() }
        var hash = SHA512()
        while let chunk = try handle.read(upToCount: 65536), !chunk.isEmpty {
            try Task.checkCancellation()
            hash.update(data: chunk)
        }
        return hash.finalize().map { String(format: "%02x", $0) }.joined() == expected.lowercased()
    }
    func install(_ file: ModVersion.File, version: ModVersion, profile: UUID, store: ResourceStore,
                 kind: ResourceKind = .mods, game: String, loader: String?) async {
        guard !busy else { return }
        busy = true
        defer { busy = false }
        let stage = FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString, isDirectory: true)
        defer { try? FileManager.default.removeItem(at: stage) }
        do {
            try FileManager.default.createDirectory(at: stage, withIntermediateDirectories: true)
            var pending: [(ModVersion, ModVersion.File)] = [(version, file)]
            var visited = Set<String>()
            var files: [ModVersion.File] = []
            func validID(_ id: String) -> Bool {
                id.range(of: #"^[A-Za-z0-9]{1,64}$"#, options: .regularExpression) != nil
            }
            while let (current, selected) = pending.popLast() {
                guard visited.insert(current.id).inserted else { continue }
                guard visited.count <= 32 else { throw URLError(.dataLengthExceedsMaximum) }
                files.append(selected)
                for dependency in current.dependencies ?? [] where dependency.dependency_type == "required" {
                    let resolved: ModVersion
                    if let id = dependency.version_id, validID(id) {
                        resolved = try JSONDecoder().decode(ModVersion.self, from: await request("version/" + id, query: []))
                    } else if let id = dependency.project_id, validID(id) {
                        var query = [URLQueryItem(name: "game_versions", value: try jsonArray(game))]
                        if let loader { query.append(URLQueryItem(name: "loaders", value: try jsonArray(loader))) }
                        let versions = try JSONDecoder().decode([ModVersion].self, from: await request("project/" + id + "/version", query: query))
                        guard let latest = versions.first else { throw URLError(.resourceUnavailable) }
                        resolved = latest
                    } else { throw URLError(.cannotDecodeContentData) }
                    if let games = resolved.game_versions, !games.contains(game) { throw URLError(.resourceUnavailable) }
                    if let loader, let loaders = resolved.loaders, !loaders.contains(loader) { throw URLError(.resourceUnavailable) }
                    guard let dependencyFile = resolved.files.first(where: { $0.primary }) ?? resolved.files.first else {
                        throw URLError(.resourceUnavailable)
                    }
                    pending.append((resolved, dependencyFile))
                    guard pending.count <= 64 else { throw URLError(.dataLengthExceedsMaximum) }
                }
            }
            guard Set(files.map(\.filename)).count == files.count else { throw CocoaError(.fileWriteFileExists) }
            var total: Int64 = 0
            var needed: [ModVersion.File] = []
            let directory = try store.directory(profile, kind)
            for file in files {
                guard file.filename == URL(fileURLWithPath: file.filename).lastPathComponent,
                      !file.filename.contains("\\"), !file.filename.contains(":"),
                      file.filename.lowercased().hasSuffix(kind == .mods ? ".jar" : ".zip"),
                      file.size > 0, file.size <= 512 * 1024 * 1024 else { throw URLError(.badURL) }
                total += Int64(file.size)
                guard total <= 2 * 1024 * 1024 * 1024 else { throw URLError(.dataLengthExceedsMaximum) }
                let existing = directory.appendingPathComponent(file.filename)
                if FileManager.default.fileExists(atPath: existing.path) {
                    let valid = try await Task.detached(priority: .utility) { try Self.matches(existing, file: file) }.value
                    guard valid else { throw CocoaError(.fileWriteFileExists) }
                    continue
                }
                try await download(file, kind: kind, to: stage.appendingPathComponent(file.filename))
                needed.append(file)
            }
            var installed: [URL] = []
            do {
                for file in needed {
                    try store.installVerified(stage.appendingPathComponent(file.filename), filename: file.filename, profile: profile, kind: kind)
                    installed.append(try store.directory(profile, kind).appendingPathComponent(file.filename))
                }
            } catch {
                for url in installed { try? FileManager.default.removeItem(at: url) }
                throw error
            }
            error = nil
        } catch { self.error = error.localizedDescription }
    }
}
