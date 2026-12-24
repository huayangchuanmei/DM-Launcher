import SwiftUI
import UniformTypeIdentifiers

struct SettingsBackup: Codable, FileDocument {
    static var readableContentTypes: [UTType] { [.json] }
    var format: Int
    var player: String
    var theme: String
    var profiles: [Profile]
    var selected: UUID?

    init(library: Library) {
        format = 1
        player = library.player
        theme = library.theme
        profiles = library.profiles
        selected = library.selected
    }
    init(configuration: ReadConfiguration) throws {
        guard let data = configuration.file.regularFileContents, data.count <= 4 * 1024 * 1024 else {
            throw CocoaError(.fileReadCorruptFile)
        }
        self = try JSONDecoder().decode(Self.self, from: data)
        try validate()
    }
    func validate() throws {
        guard format == 1, player.count <= 32, LauncherTheme(rawValue: theme) != nil,
              profiles.count <= 1000, Set(profiles.map(\.id)).count == profiles.count,
              profiles.allSatisfy({ !$0.name.isEmpty && $0.name.count <= 100 && !$0.version.isEmpty && $0.version.count <= 200 }),
              selected == nil || profiles.contains(where: { $0.id == selected })
        else { throw CocoaError(.fileReadCorruptFile) }
    }
    func fileWrapper(configuration: WriteConfiguration) throws -> FileWrapper {
        FileWrapper(regularFileWithContents: try JSONEncoder().encode(self))
    }
    @MainActor func apply(to library: Library) throws {
        try validate()
        library.player = player
        library.theme = theme
        library.profiles = profiles
        library.selected = selected
    }
}
