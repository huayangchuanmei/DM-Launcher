import Foundation
import CryptoKit

struct LaunchArguments {
    static func offlineUUID(_ name: String) -> String {
        var bytes = Array(Insecure.MD5.hash(data: Data(("OfflinePlayer:" + name).utf8)))
        bytes[6] = (bytes[6] & 0x0f) | 0x30
        bytes[8] = (bytes[8] & 0x3f) | 0x80
        return bytes.map { String(format: "%02x", $0) }.joined()
    }
    // Offline game arguments. Authenticated sessions require a separate adapter.
    static func legacy(metadata: Data, plan: GameLaunchPlan, version: String,
                       player: String, width: Int, height: Int, session: MinecraftSession? = nil) throws -> [String] {
        guard player.range(of: "^[A-Za-z0-9_]{1,16}$", options: .regularExpression) != nil,
              width > 0, height > 0,
              let json = try JSONSerialization.jsonObject(with: metadata) as? [String: Any]
        else { throw URLError(.cannotDecodeContentData) }
        let values = [
            "auth_player_name": session?.name ?? player, "auth_uuid": session?.uuid ?? offlineUUID(player),
            "auth_access_token": session?.accessToken ?? "0", "auth_session": session?.accessToken ?? "0",
            "user_type": session == nil ? "legacy" : "msa", "user_properties": "{}",
            "auth_xuid": session?.xuid ?? "", "clientid": session?.clientID ?? "",
            "version_name": version, "version_type": "release",
            "game_directory": plan.gameDirectory.path,
            "assets_root": plan.assetDirectory.path, "assets_index_name": plan.assetIndex,
            "resolution_width": String(width), "resolution_height": String(height),
            "launcher_name": "DM Launcher", "launcher_version": "0.1"
        ]
        var arguments: [String] = []
        if let game = (json["arguments"] as? [String: Any])?["game"] as? [Any] {
            for item in game {
                if let text = item as? String { arguments.append(text); continue }
                guard let entry = item as? [String: Any], let rules = entry["rules"] as? [[String: Any]]
                else { throw URLError(.cannotDecodeContentData) }
                var allowed = false
                for rule in rules {
                    if let os = rule["os"] as? [String: Any] {
                        if let name = os["name"] as? String, name != "osx" { continue }
                        if os["version"] != nil { continue }
                    }
                    if let features = rule["features"] as? [String: Bool],
                       features.contains(where: { key, required in (key == "has_custom_resolution") != required }) { continue }
                    allowed = (rule["action"] as? String) == "allow"
                }
                if allowed {
                    if let value = entry["value"] as? String { arguments.append(value) }
                    else if let value = entry["value"] as? [String] { arguments += value }
                    else { throw URLError(.cannotDecodeContentData) }
                }
            }
        } else if let template = json["minecraftArguments"] as? String {
            arguments = template.split(whereSeparator: { $0.isWhitespace }).map(String.init)
        } else { throw URLError(.cannotDecodeContentData) }
        // Substitute after splitting so paths containing spaces remain one argument.
        return try arguments.map { part in
            var value = part
            for (key, replacement) in values {
                value = value.replacingOccurrences(of: "${" + key + "}", with: replacement)
            }
            guard !value.contains("${") else { throw URLError(.unsupportedURL) }
            return value
        }
    }
}
