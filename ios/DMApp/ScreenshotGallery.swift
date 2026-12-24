import SwiftUI
import ImageIO

struct ScreenshotGallery: View {
    struct Shot: Identifiable {
        let url: URL
        let date: Date
        var id: URL { url }
    }
    @EnvironmentObject private var library: Library
    @Environment(\.dismiss) private var dismiss
    @StateObject private var store = ResourceStore()
    @State private var shots: [Shot] = []
    @State private var preview: Shot?
    @State private var deleting: Shot?
    @State private var pendingDelete: Shot?
    @State private var error: String?

    private func image(_ url: URL, size: Int) -> UIImage? {
        guard let source = CGImageSourceCreateWithURL(url as CFURL, nil),
              let image = CGImageSourceCreateThumbnailAtIndex(source, 0, [
                kCGImageSourceCreateThumbnailFromImageAlways: true,
                kCGImageSourceThumbnailMaxPixelSize: size,
                kCGImageSourceCreateThumbnailWithTransform: true
              ] as CFDictionary) else { return nil }
        return UIImage(cgImage: image)
    }
    private func refresh() {
        guard let id = library.selected else { shots = []; return }
        do {
            let folder = try store.instanceDirectory(id).appendingPathComponent("screenshots", isDirectory: true)
            guard FileManager.default.fileExists(atPath: folder.path) else { shots = []; return }
            let urls = try FileManager.default.contentsOfDirectory(at: folder,
                includingPropertiesForKeys: [.isRegularFileKey, .isSymbolicLinkKey, .contentModificationDateKey],
                options: [.skipsHiddenFiles])
            shots = try urls.compactMap { url in
                let values = try url.resourceValues(forKeys: [.isRegularFileKey, .isSymbolicLinkKey, .contentModificationDateKey])
                guard values.isRegularFile == true, values.isSymbolicLink != true,
                      ["png", "jpg", "jpeg"].contains(url.pathExtension.lowercased()) else { return nil }
                return Shot(url: url, date: values.contentModificationDate ?? .distantPast)
            }.sorted { $0.date > $1.date }
        } catch { self.error = error.localizedDescription }
    }
    var body: some View {
        NavigationStack {
            ScrollView {
                if shots.isEmpty {
                    Text("暂无截屏。可在游戏中使用截屏键保存画面。").foregroundStyle(.secondary).padding()
                } else {
                    LazyVGrid(columns: [GridItem(.adaptive(minimum: 130))], spacing: 12) {
                        ForEach(shots) { shot in
                            Button { preview = shot } label: {
                                VStack(alignment: .leading) {
                                    if let thumbnail = image(shot.url, size: 320) {
                                        Image(uiImage: thumbnail).resizable().scaledToFit().frame(height: 85)
                                    }
                                    Text(shot.url.lastPathComponent).font(.caption).lineLimit(1)
                                }
                            }
                        }
                    }.padding()
                }
            }
            .navigationTitle("游戏截屏")
            .toolbar {
                ToolbarItem(placement: .cancellationAction) { Button("关闭") { dismiss() } }
                ToolbarItem(placement: .principal) {
                    Picker("实例", selection: $library.selected) {
                        Text("选择实例").tag(UUID?.none)
                        ForEach(library.profiles) { Text($0.name).tag(Optional($0.id)) }
                    }
                }
            }
            .sheet(item: $preview, onDismiss: {
                if let pendingDelete { deleting = pendingDelete; self.pendingDelete = nil }
            }) { shot in
                NavigationStack {
                    Group {
                        if let full = image(shot.url, size: 2048) {
                            Image(uiImage: full).resizable().scaledToFit()
                        } else { Text("无法读取图片") }
                    }
                    .navigationTitle(shot.url.lastPathComponent)
                    .toolbar {
                        ToolbarItem(placement: .cancellationAction) { Button("关闭") { preview = nil } }
                        ToolbarItemGroup(placement: .primaryAction) {
                            ShareLink(item: shot.url)
                            Button("删除", role: .destructive) { pendingDelete = shot; preview = nil }
                        }
                    }
                }
            }
            .confirmationDialog("删除此截屏？", isPresented: Binding(
                get: { deleting != nil }, set: { if !$0 { deleting = nil } }
            )) {
                Button("删除", role: .destructive) {
                    if let shot = deleting {
                        do { try FileManager.default.removeItem(at: shot.url); refresh() }
                        catch { self.error = error.localizedDescription }
                    }
                    deleting = nil
                }
                Button("取消", role: .cancel) { deleting = nil }
            }
            .alert("截屏操作失败", isPresented: Binding(get: { error != nil }, set: { if !$0 { error = nil } })) {
                Button("确定") { error = nil }
            } message: { Text(error ?? "") }
            .onAppear { refresh() }
            .onChange(of: library.selected) { _ in refresh() }
        }
    }
}
