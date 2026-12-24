import SwiftUI

struct AccountView: View {
    @EnvironmentObject var account: MicrosoftAccount
    @State private var loginTask: Task<Void, Never>?
    var body: some View {
        VStack(alignment: .leading, spacing: 12) {
            Text("微软账号").font(.headline)
            if let session = account.session { Text(session.name) }
            if let code = account.userCode, let url = account.verificationURL {
                Text(code).font(.title.monospaced()).textSelection(.enabled)
                Link("打开微软授权页面", destination: url)
            }
            HStack {
                if account.busy {
                    ProgressView()
                    Button("取消") { loginTask?.cancel() }
                } else {
                    Button("登录微软账号") { loginTask = Task { await account.login() } }
                    Button("恢复登录") {
                        loginTask = Task {
                            do { _ = try await account.refresh() }
                            catch { account.error = "无法恢复登录，请重新授权。" }
                        }
                    }
                    Button("退出账号", role: .destructive) { account.logout() }
                }
            }
            if let error = account.error { Text(error).foregroundStyle(.red) }
            TextField("Microsoft Client ID", text: $account.clientID)
                .textFieldStyle(.roundedBorder).autocorrectionDisabled()
        }
        .onDisappear { loginTask?.cancel() }
    }
}
