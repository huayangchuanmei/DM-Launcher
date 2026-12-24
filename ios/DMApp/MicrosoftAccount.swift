import Foundation
import Security
import Combine

struct MinecraftSession {
    let name: String
    let uuid: String
    let accessToken: String
    let xuid: String
    let clientID: String
    let expires: Date
}

private enum AccountKeychain {
    static let service = "org.dmlauncher.ios.microsoft"
    static func query(_ client: String) -> [String: Any] {
        [kSecClass as String: kSecClassGenericPassword,
         kSecAttrService as String: service, kSecAttrAccount as String: client]
    }
    static func read(_ client: String) -> String? {
        var q = query(client)
        q[kSecReturnData as String] = true
        q[kSecMatchLimit as String] = kSecMatchLimitOne
        var value: CFTypeRef?
        guard SecItemCopyMatching(q as CFDictionary, &value) == errSecSuccess,
              let data = value as? Data else { return nil }
        return String(data: data, encoding: .utf8)
    }
    static func save(_ token: String, client: String) throws {
        let data = Data(token.utf8)
        let q = query(client)
        let status = SecItemUpdate(q as CFDictionary, [kSecValueData as String: data] as CFDictionary)
        if status == errSecItemNotFound {
            var item = q
            item[kSecValueData as String] = data
            item[kSecAttrAccessible as String] = kSecAttrAccessibleAfterFirstUnlockThisDeviceOnly
            let added = SecItemAdd(item as CFDictionary, nil)
            guard added == errSecSuccess else { throw NSError(domain: NSOSStatusErrorDomain, code: Int(added)) }
        } else if status != errSecSuccess {
            throw NSError(domain: NSOSStatusErrorDomain, code: Int(status))
        }
    }
    static func remove(_ client: String) { SecItemDelete(query(client) as CFDictionary) }
}

@MainActor final class MicrosoftAccount: ObservableObject {
    @Published var clientID = UserDefaults.standard.string(forKey: "microsoftClientID") ?? "0447776a-ff9e-45ae-833f-ac3fce5a0d9b" {
        didSet { UserDefaults.standard.set(clientID, forKey: "microsoftClientID") }
    }
    @Published private(set) var session: MinecraftSession?
    @Published private(set) var userCode: String?
    @Published private(set) var verificationURL: URL?
    @Published private(set) var busy = false
    @Published var error: String?
    private struct Reply {
        let status: Int
        let json: [String: Any]
        func string(_ key: String) throws -> String {
            guard let value = json[key] as? String, !value.isEmpty else { throw URLError(.cannotDecodeContentData) }
            return value
        }
    }
    private func post(_ url: String, form: [String: String]? = nil,
                      json: [String: Any]? = nil) async throws -> Reply {
        var request = URLRequest(url: URL(string: url)!)
        request.httpMethod = "POST"
        if let form {
            var allowed = CharacterSet.alphanumerics
            allowed.insert(charactersIn: "-._~")
            request.setValue("application/x-www-form-urlencoded", forHTTPHeaderField: "Content-Type")
            request.httpBody = form.map { key, value in
                (key.addingPercentEncoding(withAllowedCharacters: allowed) ?? "") + "=" +
                (value.addingPercentEncoding(withAllowedCharacters: allowed) ?? "")
            }.joined(separator: "&").data(using: .utf8)
        } else if let json {
            request.setValue("application/json", forHTTPHeaderField: "Content-Type")
            request.httpBody = try JSONSerialization.data(withJSONObject: json)
        }
        return try await send(request)
    }
    private func send(_ request: URLRequest) async throws -> Reply {
        let (data, response) = try await URLSession.shared.data(for: request)
        guard let http = response as? HTTPURLResponse,
              let json = try JSONSerialization.jsonObject(with: data) as? [String: Any] else {
            throw URLError(.cannotDecodeContentData)
        }
        return Reply(status: http.statusCode, json: json)
    }
    private func checked(_ reply: Reply) throws -> [String: Any] {
        guard (200..<300).contains(reply.status) else { throw URLError(.userAuthenticationRequired) }
        return reply.json
    }
    private func exchange(_ token: String, client: String) async throws -> MinecraftSession {
        let xbl = try await post("https://user.auth.xboxlive.com/user/authenticate", json: [
            "Properties": ["AuthMethod": "RPS", "SiteName": "user.auth.xboxlive.com", "RpsTicket": "d=" + token],
            "RelyingParty": "http://auth.xboxlive.com", "TokenType": "JWT"])
        _ = try checked(xbl)
        let xsts = try await post("https://xsts.auth.xboxlive.com/xsts/authorize", json: [
            "Properties": ["SandboxId": "RETAIL", "UserTokens": [try xbl.string("Token")]] as [String: Any],
            "RelyingParty": "rp://api.minecraftservices.com/", "TokenType": "JWT"])
        _ = try checked(xsts)
        guard let claims = (xsts.json["DisplayClaims"] as? [String: Any])?["xui"] as? [[String: Any]],
              let claim = claims.first, let uhs = claim["uhs"] as? String else { throw URLError(.cannotDecodeContentData) }
        let minecraft = try await post("https://api.minecraftservices.com/authentication/login_with_xbox", json: [
            "identityToken": "XBL3.0 x=" + uhs + ";" + (try xsts.string("Token"))])
        _ = try checked(minecraft)
        let access = try minecraft.string("access_token")
        func get(_ url: String) async throws -> [String: Any] {
            var req = URLRequest(url: URL(string: url)!)
            req.setValue("Bearer " + access, forHTTPHeaderField: "Authorization")
            return try checked(await send(req))
        }
        let rights = try await get("https://api.minecraftservices.com/entitlements/mcstore")
        guard let items = rights["items"] as? [[String: Any]], !items.isEmpty else {
            throw URLError(.noPermissionsToReadFile)
        }
        let profile = try await get("https://api.minecraftservices.com/minecraft/profile")
        guard let name = profile["name"] as? String, let uuid = profile["id"] as? String else {
            throw URLError(.cannotDecodeContentData)
        }
        let expires = Date().addingTimeInterval(max(0, min(86400, (minecraft.json["expires_in"] as? Double ?? 0) - 60)))
        return MinecraftSession(name: name, uuid: uuid, accessToken: access, xuid: claim["xid"] as? String ?? "",
                                clientID: client, expires: expires)
    }
    func login() async {
        guard !busy else { return }
        let client = clientID
        guard UUID(uuidString: client) != nil else { error = "Client ID 无效。"; return }
        busy = true
        defer { busy = false; userCode = nil; verificationURL = nil }
        do {
            let device = try await post("https://login.microsoftonline.com/consumers/oauth2/v2.0/devicecode",
                                        form: ["client_id": client, "scope": "XboxLive.signin offline_access"])
            _ = try checked(device)
            let code = try device.string("device_code")
            let url = URL(string: try device.string("verification_uri"))
            guard let url, url.scheme == "https",
                  let host = url.host?.lowercased(), host == "microsoft.com" || host.hasSuffix(".microsoft.com") ||
                    host == "microsoftonline.com" || host.hasSuffix(".microsoftonline.com") || host == "aka.ms"
            else { throw URLError(.badURL) }
            verificationURL = url
            userCode = try device.string("user_code")
            let deadline = Date().addingTimeInterval(device.json["expires_in"] as? Double ?? 900)
            var interval = max(2, device.json["interval"] as? Int ?? 5)
            while Date() < deadline {
                try await Task.sleep(nanoseconds: UInt64(interval) * 1_000_000_000)
                let oauth = try await post("https://login.microsoftonline.com/consumers/oauth2/v2.0/token", form: [
                    "grant_type": "urn:ietf:params:oauth:grant-type:device_code", "client_id": client, "device_code": code])
                if oauth.status == 200 {
                    let refresh = try oauth.string("refresh_token")
                    try AccountKeychain.save(refresh, client: client)
                    session = try await exchange(oauth.string("access_token"), client: client)
                    error = nil
                    return
                }
                switch oauth.json["error"] as? String {
                case "authorization_pending": continue
                case "slow_down": interval += 5
                default: throw URLError(.userAuthenticationRequired)
                }
            }
            throw URLError(.timedOut)
        } catch is CancellationError { }
        catch { self.error = "登录失败，请检查账号授权、游戏资格和网络后重试。" }
    }
    func refresh() async throws -> MinecraftSession {
        if let session, session.clientID == clientID, session.expires > Date() { return session }
        let client = clientID
        guard let token = AccountKeychain.read(client) else { throw URLError(.userAuthenticationRequired) }
        let oauth = try await post("https://login.microsoftonline.com/consumers/oauth2/v2.0/token", form: [
            "client_id": client, "grant_type": "refresh_token", "refresh_token": token, "scope": "XboxLive.signin offline_access"])
        _ = try checked(oauth)
        if let rotated = oauth.json["refresh_token"] as? String { try AccountKeychain.save(rotated, client: client) }
        let restored = try await exchange(oauth.string("access_token"), client: client)
        session = restored
        return restored
    }
    func logout() {
        AccountKeychain.remove(clientID)
        session = nil
        error = nil
    }
}
