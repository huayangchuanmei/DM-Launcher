import Foundation
import SwiftUI
import CryptoKit

private final class MavenVersions: NSObject, XMLParserDelegate {
    var versions: [String] = []
    private var reading = false
    private var text = ""
    func parser(_ parser: XMLParser, didStartElement elementName: String, namespaceURI: String?,
                qualifiedName qName: String?, attributes attributeDict: [String: String] = [:]) {
        if elementName == "version" { reading = true; text = "" }
    }
    func parser(_ parser: XMLParser, foundCharacters string: String) {
        if reading && text.count < 200 { text += string }
    }
    func parser(_ parser: XMLParser, didEndElement elementName: String, namespaceURI: String?,
                qualifiedName qName: String?) {
        if elementName == "version" {
            let value = text.trimmingCharacters(in: .whitespacesAndNewlines)
            if value.range(of: #"^[A-Za-z0-9][A-Za-z0-9._+-]{0,199}$"#, options: .regularExpression) != nil {
                versions.append(value)
            }
            reading = false
        }
    }
}

@MainActor final class ForgeInstaller: ObservableObject {
    let loader: String
    @Published var versions: [String] = []
    @Published var busy = false
    @Published var error: String?
    private var base: URL {
        loader == "NeoForge"
            ? URL(string: "https://maven.neoforged.net/releases/net/neoforged/neoforge")!
            : URL(string: "https://maven.minecraftforge.net/net/minecraftforge/forge")!
    }

    init(loader: String = "Forge") {
        self.loader = loader == "NeoForge" ? "NeoForge" : "Forge"
    }

    func versions(for game: String) -> [String] {
        if loader == "Forge" { return versions.filter { $0.hasPrefix(game + "-") } }
        guard let match = game.range(of: #"^1\.(\d+)\.(\d+)(?:[-+].*)?$"#, options: .regularExpression) else { return [] }
        let parts = game[match].split(separator: ".")
        guard parts.count >= 3 else { return [] }
        let prefix = "\(parts[1]).\(parts[2])."
        return versions.filter { $0.hasPrefix(prefix) }
    }

    private func installerURL(_ version: String) -> URL {
        let artifact = loader == "NeoForge" ? "neoforge-\(version)-installer.jar" : "forge-\(version)-installer.jar"
        return base.appendingPathComponent(version).appendingPathComponent(artifact)
    }

    private func data(_ url: URL) async throws -> Data {
        let (data, response) = try await URLSession.shared.data(from: url)
        guard (response as? HTTPURLResponse)?.statusCode == 200, data.count < 8_000_000 else {
            throw URLError(.badServerResponse)
        }
        return data
    }
    func load() async {
        guard !busy else { return }
        busy = true
        defer { busy = false }
        do {
            let bytes = try await data(base.appendingPathComponent("maven-metadata.xml"))
            let delegate = MavenVersions()
            let parser = XMLParser(data: bytes)
            parser.shouldResolveExternalEntities = false
            parser.delegate = delegate
            guard parser.parse() else { throw URLError(.cannotParseResponse) }
            versions = Array(delegate.versions.reversed())
            error = nil
        } catch { self.error = error.localizedDescription }
    }
    func download(_ version: String, game: String) async throws -> String {
        guard !busy, versions(for: game).contains(version) else { throw URLError(.badURL) }
        busy = true
        defer { busy = false }
        let url = installerURL(version)
        let checksum = try await data(url.appendingPathExtension("sha1"))
        guard let expected = String(data: checksum, encoding: .utf8)?.split(whereSeparator: { $0.isWhitespace }).first,
              expected.range(of: #"^[a-fA-F0-9]{40}$"#, options: .regularExpression) != nil else {
            throw URLError(.cannotDecodeContentData)
        }
        let (temporary, response) = try await URLSession.shared.download(from: url)
        defer { try? FileManager.default.removeItem(at: temporary) }
        guard (response as? HTTPURLResponse)?.statusCode == 200 else { throw URLError(.badServerResponse) }
        let handle = try FileHandle(forReadingFrom: temporary)
        defer { try? handle.close() }
        var digest = Insecure.SHA1()
        var size = 0
        while let chunk = try handle.read(upToCount: 65536), !chunk.isEmpty {
            size += chunk.count
            guard size <= 256 * 1024 * 1024 else { throw URLError(.dataLengthExceedsMaximum) }
            digest.update(data: chunk)
        }
        let hash = digest.finalize().map { String(format: "%02x", $0) }.joined()
        guard hash == expected.lowercased() else { throw URLError(.cannotDecodeContentData) }
        let folder = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
            .appendingPathComponent("DM/installers", isDirectory: true)
        try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
        let destination = folder.appendingPathComponent(UUID().uuidString + ".jar")
        try FileManager.default.moveItem(at: temporary, to: destination)
        return destination.path
    }
}

struct ForgeInstallerView: View {
    let loader: String
    let launch: (String) -> Void
    @Environment(\.dismiss) private var dismiss
    @StateObject private var installer: ForgeInstaller
    @State private var game: String
    @State private var selected = ""
    @State private var error: String?
    init(loader: String, launch: @escaping (String) -> Void) {
        let normalizedLoader = loader == "NeoForge" ? "NeoForge" : "Forge"
        self.loader = normalizedLoader
        self.launch = launch
        _installer = StateObject(wrappedValue: ForgeInstaller(loader: normalizedLoader))
        _game = State(initialValue: normalizedLoader == "NeoForge" ? "1.21.1" : "1.16.5")
    }
    private var availableVersions: [String] { installer.versions(for: game) }
    var body: some View {
        NavigationStack {
            Form {
                TextField("游戏版本", text: $game)
                Button("加载 \(loader) 版本") { Task { await installer.load() } }.disabled(installer.busy)
                Picker("\(loader) 版本", selection: $selected) {
                    Text("选择版本").tag("")
                    ForEach(availableVersions, id: \.self) {
                        Text($0).tag($0)
                    }
                }
                Button("下载并打开安装器") {
                    Task {
                        do { let path = try await installer.download(selected, game: game); launch(path) }
                        catch { self.error = error.localizedDescription }
                    }
                }.disabled(installer.busy || !availableVersions.contains(selected))
                Text("安装器将使用与游戏版本匹配的 Java 8、17 或 21 运行时。")
                if installer.busy { ProgressView() }
                if let error = error ?? installer.error { Text(error).foregroundStyle(.red) }
            }
            .navigationTitle("\(loader) 安装器")
            .toolbar { ToolbarItem(placement: .cancellationAction) { Button("关闭") { dismiss() } } }
        }
    }
}
