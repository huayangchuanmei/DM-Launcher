import Foundation
import SwiftUI

enum LightLoader: String, CaseIterable {
    case Fabric, Quilt
    var endpoint: URL {
        switch self {
        case .Fabric: return URL(string: "https://meta.fabricmc.net/v2")!
        case .Quilt: return URL(string: "https://meta.quiltmc.org/v3")!
        }
    }
}

@MainActor final class LightLoaderInstaller: ObservableObject {
    @Published var versions: [String] = []
    @Published var busy = false
    @Published var error: String?
    private var loadedGame: String?
    private var loadedLoader: LightLoader?

    private func token(_ value: String) -> Bool {
        value.range(of: #"^[A-Za-z0-9][A-Za-z0-9._+-]{0,199}$"#, options: .regularExpression) != nil
    }

    private func fetch(_ url: URL) async throws -> Data {
        let (data, response) = try await URLSession.shared.data(from: url)
        guard (response as? HTTPURLResponse)?.statusCode == 200, data.count <= 8_000_000 else {
            throw URLError(.badServerResponse)
        }
        return data
    }

    func load(_ loader: LightLoader, game: String) async {
        guard !busy else { return }
        busy = true
        defer { busy = false }
        versions = []
        loadedGame = nil
        loadedLoader = nil
        error = nil
        do {
            guard token(game) else { throw URLError(.badURL) }
            let url = loader.endpoint.appendingPathComponent("versions/loader").appendingPathComponent(game)
            let data = try await fetch(url)
            let rows = try JSONSerialization.jsonObject(with: data) as? [[String: Any]] ?? []
            versions = rows.compactMap { ($0["loader"] as? [String: Any])?["version"] as? String }.filter(token)
            loadedGame = game
            loadedLoader = loader
            if versions.isEmpty { error = "此游戏版本没有可用的加载器。" }
        } catch { self.error = error.localizedDescription }
    }

    func install(_ loader: LightLoader, game: String, version: String) async throws -> String {
        guard !busy, loadedGame == game, loadedLoader == loader,
              token(game), token(version), versions.contains(version) else { throw URLError(.badURL) }
        busy = true
        defer { busy = false }
        guard let root = getenv("GAME_DIR") else { throw CocoaError(.fileNoSuchFile) }
        let url = loader.endpoint.appendingPathComponent("versions/loader")
            .appendingPathComponent(game).appendingPathComponent(version).appendingPathComponent("profile/json")
        let data = try await fetch(url)
        guard let json = try JSONSerialization.jsonObject(with: data) as? [String: Any],
              let id = json["id"] as? String, token(id), json["inheritsFrom"] as? String == game,
              json["mainClass"] is String else { throw URLError(.cannotParseResponse) }
        let folder = URL(fileURLWithPath: String(cString: root), isDirectory: true)
            .appendingPathComponent("versions", isDirectory: true).appendingPathComponent(id, isDirectory: true)
        try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
        try data.write(to: folder.appendingPathComponent(id + ".json"), options: .atomic)
        return id
    }
}

struct LightLoaderView: View {
    @EnvironmentObject var library: Library
    @Environment(\.dismiss) private var dismiss
    @StateObject private var installer = LightLoaderInstaller()
    @State private var loader: LightLoader = .Fabric
    @State private var game = "1.16.5"
    @State private var version = ""
    @State private var error: String?
    var body: some View {
        NavigationStack {
            Form {
                Picker("加载器", selection: $loader) {
                    ForEach(LightLoader.allCases, id: \.self) { Text($0.rawValue).tag($0) }
                }
                TextField("游戏版本", text: $game)
                Button("查询版本") {
                    Task {
                        await installer.load(loader, game: game)
                        version = installer.versions.first ?? ""
                    }
                }.disabled(installer.busy)
                Picker("加载器版本", selection: $version) {
                    ForEach(installer.versions, id: \.self) { Text($0).tag($0) }
                }.disabled(installer.versions.isEmpty)
                Button("创建实例") {
                    Task {
                        do {
                            let id = try await installer.install(loader, game: game, version: version)
                            let profile = Profile(name: loader.rawValue + " " + game, version: id,
                                                  baseVersion: game, loader: loader.rawValue.lowercased(),
                                                  loaderVersion: version)
                            library.profiles.append(profile)
                            library.selected = profile.id
                            dismiss()
                        } catch { self.error = error.localizedDescription }
                    }
                }.disabled(installer.busy || version.isEmpty)
                if installer.busy { ProgressView() }
                if let error = error ?? installer.error { Text(error).foregroundStyle(.red) }
            }
            .navigationTitle("安装加载器")
            .toolbar { ToolbarItem(placement: .cancellationAction) { Button("关闭") { dismiss() } } }
        }
    }
}
