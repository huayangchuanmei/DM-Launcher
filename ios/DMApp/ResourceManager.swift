import SwiftUI
import UniformTypeIdentifiers

struct ResourceManager: View {
    @EnvironmentObject var library: Library
    @StateObject private var store = ResourceStore()
    @State private var kind: ResourceKind = .mods
    @State private var importing = false
    @State private var browsing = false
    @State private var error: String?
    @State private var removing: URL?
    @State private var importingWorld = false
    @State private var exportingWorld = false
    @State private var worldExport: URL?
    @State private var worldForPacks: URL?
    var body: some View {
        VStack(alignment: .leading, spacing: 14) {
            Text("资源").font(.title.bold())
            Picker("实例", selection: $library.selected) {
                Text("选择实例").tag(UUID?.none)
                ForEach(library.profiles) { profile in
                    Text(profile.name).tag(Optional(profile.id))
                }
            }
            Picker("类型", selection: $kind) {
                ForEach(ResourceKind.allCases) { item in Text(item.title).tag(item) }
            }.pickerStyle(.segmented)
            Button("从文件导入") { importing = true }
                .buttonStyle(.borderedProminent)
                .disabled(library.selected == nil || importingWorld)
            if importingWorld { ProgressView("正在导入存档") }
            if exportingWorld { ProgressView("正在准备存档导出") }
            if let worldExport {
                ShareLink(item: worldExport) { Label("分享存档 ZIP", systemImage: "square.and.arrow.up") }
            }
            if kind != .saves {
                Button("搜索 Modrinth") { browsing = true }
                    .disabled(library.selected == nil)
            }
                .sheet(isPresented: $browsing, onDismiss: { refresh() }) {
                    ModrinthBrowser(kind: kind).environmentObject(library)
                }
            if library.selected == nil {
                Text("请先选择游戏实例。").foregroundStyle(.secondary)
            }
            ForEach(store.files, id: \.self) { file in
                HStack {
                    Text(file.lastPathComponent)
                    Spacer()
                    if kind == .mods {
                        let disabled = file.lastPathComponent.lowercased().hasSuffix(".jar.disabled")
                        if disabled || file.pathExtension.lowercased() == "jar" {
                            Button(disabled ? "启用" : "禁用") {
                                guard let id = library.selected else { return }
                                do { try store.setModEnabled(file, enabled: disabled, profile: id) }
                                catch { self.error = error.localizedDescription }
                            }
                        }
                    }
                    if (try? file.resourceValues(forKeys: [.isRegularFileKey]).isRegularFile) == true {
                        ShareLink(item: file) {
                            Image(systemName: "square.and.arrow.up")
                        }
                        .accessibilityLabel("导出文件")
                    }
                    if kind == .saves, (try? file.resourceValues(forKeys: [.isDirectoryKey]).isDirectory) == true {
                        Button("数据包与备份") { worldForPacks = file }
                        Button("导出") { prepareWorldExport(file) }.disabled(exportingWorld)
                    }
                    Button("删除", role: .destructive) { removing = file }
                }
            }
            Link("浏览 Modrinth", destination: URL(string: "https://modrinth.com")!)
        }
        .onAppear { refresh() }
        .sheet(isPresented: Binding(get: { worldForPacks != nil }, set: { if !$0 { worldForPacks = nil } })) {
            if let worldForPacks { WorldDataPackView(world: worldForPacks) }
        }
        .onChange(of: library.selected) { _ in refresh() }
        .onChange(of: kind) { _ in refresh() }
        .onDisappear { clearWorldExport() }
        .fileImporter(isPresented: $importing, allowedContentTypes: [.data]) { result in
            do {
                guard let id = library.selected else { return }
                let source = try result.get()
                if kind == .saves {
                    let directory = try store.directory(id, .saves)
                    importingWorld = true
                    Task {
                        defer { importingWorld = false }
                        do {
                            try await Task.detached(priority: .userInitiated) {
                                try WorldArchive.importWorld(source, into: directory)
                            }.value
                            refresh()
                        } catch { self.error = error.localizedDescription }
                    }
                } else {
                    try store.importFile(source, profile: id, kind: kind)
                }
            } catch { self.error = error.localizedDescription }
        }
        .confirmationDialog("删除资源？", isPresented: Binding(
            get: { removing != nil }, set: { if !$0 { removing = nil } }
        )) {
            Button("删除", role: .destructive) {
                if let file = removing, let id = library.selected {
                    do { try store.remove(file, profile: id, kind: kind) }
                    catch { self.error = error.localizedDescription }
                }
                removing = nil
            }
            Button("取消", role: .cancel) { removing = nil }
        }
        .alert("资源操作失败", isPresented: Binding(
            get: { error != nil }, set: { if !$0 { error = nil } }
        )) {
            Button("确定") { error = nil }
        } message: { Text(error ?? "") }
    }
    private func refresh() {
        guard let id = library.selected, library.profiles.contains(where: { $0.id == id }) else {
            store.clear()
            return
        }
        do { try store.refresh(id, kind) }
        catch { error = error.localizedDescription }
    }
    private func clearWorldExport() {
        if let worldExport {
            try? FileManager.default.removeItem(at: worldExport.deletingLastPathComponent())
            self.worldExport = nil
        }
    }
    private func prepareWorldExport(_ world: URL) {
        clearWorldExport()
        let folder = FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString, isDirectory: true)
        let archive = folder.appendingPathComponent(world.lastPathComponent + ".zip")
        exportingWorld = true
        Task {
            defer { exportingWorld = false }
            do {
                try await Task.detached(priority: .userInitiated) {
                    try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
                    try WorldArchive.exportWorld(world, to: archive)
                }.value
                worldExport = archive
            } catch {
                try? FileManager.default.removeItem(at: folder)
                self.error = error.localizedDescription
            }
        }
    }
}
