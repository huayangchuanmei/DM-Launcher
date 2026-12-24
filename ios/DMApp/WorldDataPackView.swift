import SwiftUI
import UniformTypeIdentifiers

struct WorldDataPackView: View {
    let world: URL
    @Environment(\.dismiss) private var dismiss
    @State private var packs: [URL] = []
    @State private var backups: [URL] = []
    @State private var enabled: Set<String> = []
    @State private var importing = false
    @State private var busy = false
    @State private var restore: URL?
    @State private var error: String?
    private var backupFolder: URL {
        world.deletingLastPathComponent().deletingLastPathComponent()
            .appendingPathComponent("DM-world-backups", isDirectory: true)
            .appendingPathComponent(world.lastPathComponent, isDirectory: true)
    }
    private func backupURL() -> URL {
        backupFolder.appendingPathComponent(UUID().uuidString + ".zip")
    }
    private func refresh() {
        do {
            let folder = world.appendingPathComponent("datapacks", isDirectory: true)
            packs = (try? FileManager.default.contentsOfDirectory(at: folder,
                includingPropertiesForKeys: [.isRegularFileKey, .isDirectoryKey, .isSymbolicLinkKey]))?.filter { url in
                    guard let values = try? url.resourceValues(forKeys: [.isRegularFileKey, .isDirectoryKey, .isSymbolicLinkKey]),
                          values.isSymbolicLink != true else { return false }
                    return (values.isRegularFile == true && url.pathExtension.lowercased() == "zip") ||
                        (values.isDirectory == true && FileManager.default.fileExists(atPath: url.appendingPathComponent("pack.mcmeta").path))
                }.sorted { $0.lastPathComponent < $1.lastPathComponent } ?? []
            enabled = try WorldDataPacks.enabled(world, packs: packs.map(\.lastPathComponent))
            backups = ((try? FileManager.default.contentsOfDirectory(at: backupFolder,
                includingPropertiesForKeys: [.contentModificationDateKey])) ?? []).filter { $0.pathExtension == "zip" }
                .sorted { (($0.resourceValuesOrDate) > ($1.resourceValuesOrDate)) }
        } catch { self.error = error.localizedDescription }
    }
    private func perform(_ operation: @escaping () throws -> Void) {
        guard !busy else { return }
        busy = true
        Task {
            defer { busy = false; refresh() }
            do { try await Task.detached(priority: .userInitiated, operation: operation).value }
            catch { self.error = error.localizedDescription }
        }
    }
    var body: some View {
        NavigationStack {
            List {
                Section("数据包") {
                    if packs.isEmpty { Text("暂无数据包").foregroundStyle(.secondary) }
                    ForEach(packs, id: \.self) { pack in
                        Toggle(pack.lastPathComponent, isOn: Binding(
                            get: { enabled.contains(pack.lastPathComponent) },
                            set: { value in
                                let backup = backupURL()
                                perform { try WorldDataPacks.setEnabled(world, pack: pack.lastPathComponent,
                                                                        enabled: value, backup: backup) }
                            }
                        ))
                    }
                    Button("导入数据包 ZIP") { importing = true }
                }
                Section("存档备份") {
                    Button("创建备份") {
                        let backup = backupURL()
                        perform {
                            try FileManager.default.createDirectory(at: backup.deletingLastPathComponent(), withIntermediateDirectories: true)
                            try WorldArchive.exportWorld(world, to: backup)
                        }
                    }
                    ForEach(backups, id: \.self) { backup in
                        HStack {
                            Text(backup.resourceValuesOrDate.formatted())
                            Spacer()
                            ShareLink(item: backup)
                            Button("恢复") { restore = backup }
                        }
                    }
                }
                if busy { ProgressView("正在备份或更新存档") }
            }
            .disabled(busy)
            .navigationTitle(world.lastPathComponent)
            .toolbar { ToolbarItem(placement: .cancellationAction) { Button("关闭") { dismiss() } } }
            .onAppear { refresh() }
            .fileImporter(isPresented: $importing, allowedContentTypes: [.zip]) { result in
                do {
                    let source = try result.get()
                    let backup = backupURL()
                    perform { try WorldDataPacks.importPack(source, world: world, backup: backup) }
                } catch { self.error = error.localizedDescription }
            }
            .confirmationDialog("恢复前会备份当前世界", isPresented: Binding(
                get: { restore != nil }, set: { if !$0 { restore = nil } }
            )) {
                Button("备份并恢复", role: .destructive) {
                    if let source = restore {
                        let backup = backupURL()
                        perform { try WorldDataPacks.restore(world, from: source, backup: backup) }
                    }
                    restore = nil
                }
                Button("取消", role: .cancel) { restore = nil }
            }
            .alert("存档操作失败", isPresented: Binding(get: { error != nil }, set: { if !$0 { error = nil } })) {
                Button("确定") { error = nil }
            } message: { Text(error ?? "") }
        }
    }
}

private extension URL {
    var resourceValuesOrDate: Date {
        (try? resourceValues(forKeys: [.contentModificationDateKey]).contentModificationDate) ?? .distantPast
    }
}
