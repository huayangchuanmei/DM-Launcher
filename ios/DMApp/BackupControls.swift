import SwiftUI
import UniformTypeIdentifiers

struct BackupControls: View {
    @EnvironmentObject var library: Library
    @State private var exporting = false
    @State private var importing = false
    @State private var pending: SettingsBackup?
    @State private var error: String?
    var body: some View {
        HStack {
            Button("导出设置") { exporting = true }
            Button("恢复设置") { importing = true }
        }
        .fileExporter(isPresented: $exporting, document: SettingsBackup(library: library),
            contentType: .json, defaultFilename: "DM-settings") { result in
            if case .failure(let failure) = result { error = failure.localizedDescription }
        }
        .fileImporter(isPresented: $importing, allowedContentTypes: [.json]) { result in
            do {
                let url = try result.get()
                let access = url.startAccessingSecurityScopedResource()
                defer { if access { url.stopAccessingSecurityScopedResource() } }
                let size = try url.resourceValues(forKeys: [.fileSizeKey]).fileSize ?? 0
                guard size <= 4 * 1024 * 1024 else { throw CocoaError(.fileReadTooLarge) }
                pending = try JSONDecoder().decode(SettingsBackup.self, from: Data(contentsOf: url))
                try pending?.validate()
            } catch { pending = nil; self.error = error.localizedDescription }
        }
        .confirmationDialog("恢复将替换当前实例列表和设置", isPresented: Binding(
            get: { pending != nil }, set: { if !$0 { pending = nil } }
        )) {
            Button("恢复", role: .destructive) {
                if let backup = pending {
                    do { try backup.apply(to: library) } catch { self.error = error.localizedDescription }
                }
                pending = nil
            }
            Button("取消", role: .cancel) { pending = nil }
        }
        .alert("备份操作失败", isPresented: Binding(get: { error != nil }, set: { if !$0 { error = nil } })) {
            Button("确定") { error = nil }
        } message: { Text(error ?? "") }
    }
}
