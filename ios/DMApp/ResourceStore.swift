import Foundation
import Combine

enum ResourceKind: String, CaseIterable, Identifiable {
    case mods, resourcepacks, shaderpacks, saves
    var id: String { rawValue }
    var title: String {
        switch self {
        case .mods: return "模组"
        case .resourcepacks: return "资源包"
        case .shaderpacks: return "光影"
        case .saves: return "存档"
        }
    }
}

@MainActor final class ResourceStore: ObservableObject {
    @Published private(set) var files: [URL] = []
    func clear() { files = [] }
    func installVerified(_ source: URL, filename: String, profile: UUID, kind: ResourceKind = .mods) throws {
        let extensionRequired = kind == .mods ? ".jar" : ".zip"
        guard filename == URL(fileURLWithPath: filename).lastPathComponent,
              kind != .saves, filename.lowercased().hasSuffix(extensionRequired) else { throw CocoaError(.fileWriteInvalidFileName) }
        let destination = try directory(profile, kind).appendingPathComponent(filename)
        guard !FileManager.default.fileExists(atPath: destination.path) else { throw CocoaError(.fileWriteFileExists) }
        try FileManager.default.copyItem(at: source, to: destination)
        try refresh(profile, kind)
    }
    func instanceDirectory(_ profile: UUID) throws -> URL {
        #if DM_HOST
        guard let pointer = getenv("GAME_DIR") else { throw CocoaError(.fileNoSuchFile) }
        let gameRoot = String(cString: pointer)
        return URL(fileURLWithPath: gameRoot, isDirectory: true)
            .appendingPathComponent("DM/instances", isDirectory: true)
            .appendingPathComponent(profile.uuidString, isDirectory: true)
        #else
        return FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
            .appendingPathComponent("DM/game/instances", isDirectory: true)
            .appendingPathComponent(profile.uuidString, isDirectory: true)
        #endif
    }
    func directory(_ profile: UUID, _ kind: ResourceKind) throws -> URL {
        let dir = try instanceDirectory(profile).appendingPathComponent(kind.rawValue, isDirectory: true)
        try FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        return dir
    }
    func refresh(_ profile: UUID, _ kind: ResourceKind) throws {
        files = try FileManager.default.contentsOfDirectory(at: directory(profile, kind),
            includingPropertiesForKeys: [.isRegularFileKey], options: [.skipsHiddenFiles])
            .sorted { $0.lastPathComponent.localizedStandardCompare($1.lastPathComponent) == .orderedAscending }
    }
    func importFile(_ source: URL, profile: UUID, kind: ResourceKind) throws {
        let access = source.startAccessingSecurityScopedResource()
        defer { if access { source.stopAccessingSecurityScopedResource() } }
        let ext = source.pathExtension.lowercased()
        let allowed = kind == .mods ? ["jar"] : ["zip"]
        guard allowed.contains(ext), try source.resourceValues(forKeys: [.isRegularFileKey]).isRegularFile == true else {
            throw CocoaError(.fileReadUnsupportedScheme)
        }
        let destination = try directory(profile, kind).appendingPathComponent(source.lastPathComponent)
        guard !FileManager.default.fileExists(atPath: destination.path) else { throw CocoaError(.fileWriteFileExists) }
        try FileManager.default.copyItem(at: source, to: destination)
        try refresh(profile, kind)
    }
    func remove(_ file: URL, profile: UUID, kind: ResourceKind) throws {
        let dir = try directory(profile, kind)
        guard file.deletingLastPathComponent().standardizedFileURL == dir.standardizedFileURL else {
            throw CocoaError(.fileWriteNoPermission)
        }
        try FileManager.default.removeItem(at: file)
        try refresh(profile, kind)
    }
    func setModEnabled(_ file: URL, enabled: Bool, profile: UUID) throws {
        let dir = try directory(profile, .mods)
        guard file.deletingLastPathComponent().standardizedFileURL == dir.standardizedFileURL,
              try file.resourceValues(forKeys: [.isRegularFileKey, .isSymbolicLinkKey]).isRegularFile == true,
              try file.resourceValues(forKeys: [.isSymbolicLinkKey]).isSymbolicLink != true else {
            throw CocoaError(.fileWriteNoPermission)
        }
        let name = file.lastPathComponent
        let lower = name.lowercased()
        let target: URL
        if enabled && lower.hasSuffix(".jar.disabled") {
            target = dir.appendingPathComponent(String(name.dropLast(".disabled".count)))
        } else if !enabled && lower.hasSuffix(".jar") {
            target = dir.appendingPathComponent(name + ".disabled")
        } else { return }
        guard !FileManager.default.fileExists(atPath: target.path) else { throw CocoaError(.fileWriteFileExists) }
        try FileManager.default.moveItem(at: file, to: target)
        try refresh(profile, .mods)
    }
}
