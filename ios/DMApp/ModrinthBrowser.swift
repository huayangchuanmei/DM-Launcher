import SwiftUI

struct ModrinthBrowser: View {
    var kind: ResourceKind = .mods
    @EnvironmentObject var library: Library
    @StateObject private var service = ModrinthService()
    @StateObject private var store = ResourceStore()
    @State private var query = ""
    @State private var project: ModProject?
    @State private var notice = ""
    var profile: Profile? { library.profiles.first(where: { $0.id == library.selected }) }
    var game: String { profile?.baseVersion ?? profile?.version ?? "1.16.5" }
    var loader: String? { kind == .mods ? profile?.loader : nil }
    var body: some View {
        NavigationStack {
            VStack {
                HStack {
                    TextField("搜索" + kind.title, text: $query).textFieldStyle(.roundedBorder)
                    Button("搜索") { Task { await service.search(query, game: game, loader: loader, kind: kind) } }
                }.padding(.horizontal)
                if service.busy { ProgressView() }
                if let error = service.error { Text(error).foregroundStyle(.red) }
                List(service.projects) { item in
                    Button {
                        project = item
                        Task { await service.loadVersions(item, game: game, loader: loader) }
                    } label: {
                        VStack(alignment: .leading) {
                            Text(item.title).font(.headline)
                            Text(item.description).font(.caption)
                        }
                    }
                }
            }
            .navigationTitle("Modrinth · " + game)
            .sheet(item: $project) { item in
                NavigationStack {
                    List {
                        if service.busy { ProgressView() }
                        if let error = service.error { Text(error).foregroundStyle(.red) }
                        ForEach(service.versions) { version in
                            Section(version.name) {
                                ForEach(version.files) { file in
                                    Button("下载 " + file.filename) {
                                        guard let id = library.selected else { return }
                                        Task {
                                            await service.install(file, version: version, profile: id, store: store,
                                                                  kind: kind, game: game, loader: loader)
                                            if service.error == nil { notice = "资源已保存到实例"; project = nil }
                                        }
                                    }.disabled(service.busy)
                                }
                            }
                        }
                    }.navigationTitle(item.title)
                    .toolbar { ToolbarItem(placement: .cancellationAction) { Button("关闭") { project = nil } } }
                }
            }
            .alert("Modrinth", isPresented: Binding(get: { !notice.isEmpty }, set: { if !$0 { notice = "" } })) {
                Button("确定") { notice = "" }
            } message: { Text(notice) }
        }
    }
}
