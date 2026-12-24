import Foundation

// R42 room directory. Credentials are sent only to the configured HTTPS origin.
enum RoomDirectory {
    enum Failure: LocalizedError {
        case password, missing, limited
        var errorDescription: String? {
            switch self {
            case .password: return "房间密码无效。"
            case .missing: return "未找到房间，请确认房主仍在分享。"
            case .limited: return "请求过于频繁，请稍后重试。"
            }
        }
    }
    struct Lease: Decodable {
        let Code: String
        let Owner: String
        private enum CodingKeys: String, CodingKey { case Code, Owner, code, owner }
        init(from decoder: Decoder) throws {
            let values = try decoder.container(keyedBy: CodingKeys.self)
            if let code = try values.decodeIfPresent(String.self, forKey: .code),
               let owner = try values.decodeIfPresent(String.self, forKey: .owner) {
                Code = code
                Owner = owner
            } else {
                Code = try values.decode(String.self, forKey: .Code)
                Owner = try values.decode(String.self, forKey: .Owner)
            }
        }
    }
    private final class NoRedirect: NSObject, URLSessionTaskDelegate {
        func urlSession(_ session: URLSession, task: URLSessionTask,
                        willPerformHTTPRedirection response: HTTPURLResponse,
                        newRequest request: URLRequest, completionHandler: @escaping (URLRequest?) -> Void) {
            completionHandler(nil)
        }
    }
    private static let delegate = NoRedirect()
    private static let session = URLSession(configuration: .ephemeral, delegate: delegate, delegateQueue: nil)

    private static func request(_ endpoint: String, suffix: String, method: String,
                                body: Data? = nil, owner: String? = nil) async throws -> Data {
        guard let origin = URLComponents(string: endpoint.trimmingCharacters(in: .whitespacesAndNewlines)),
              origin.scheme?.lowercased() == "https", let host = origin.host, !host.isEmpty,
              origin.user == nil, origin.password == nil, origin.fragment == nil,
              (body?.count ?? 0) <= 1_048_576 else { throw URLError(.badURL) }
        var target = URLComponents()
        target.scheme = "https"
        target.host = host
        target.port = origin.port
        target.path = "/peer-rooms" + suffix
        guard let url = target.url else { throw URLError(.badURL) }
        var request = URLRequest(url: url, timeoutInterval: 10)
        request.httpMethod = method
        request.httpBody = body
        request.setValue("application/json", forHTTPHeaderField: "Accept")
        if body != nil { request.setValue("application/json; charset=utf-8", forHTTPHeaderField: "Content-Type") }
        if let owner { request.setValue("Bearer " + owner, forHTTPHeaderField: "Authorization") }
        let (stream, response) = try await session.bytes(for: request)
        if let http = response as? HTTPURLResponse {
            if http.statusCode == 401 { throw Failure.password }
            if http.statusCode == 404 { throw Failure.missing }
            if http.statusCode == 429 { throw Failure.limited }
        }
        guard let http = response as? HTTPURLResponse, (200..<300).contains(http.statusCode) else {
            throw URLError(.badServerResponse)
        }
        var data = Data()
        for try await byte in stream {
            guard data.count < 1_048_576 else { throw URLError(.dataLengthExceedsMaximum) }
            data.append(byte)
        }
        return data
    }

    private static func validCode(_ code: String) -> Bool {
        code.range(of: #"^[A-Za-z0-9-]{1,64}$"#, options: .regularExpression) != nil
    }
    static func publish(_ endpoint: String, invitation: String) async throws -> Lease {
        let body = try JSONEncoder().encode(["Invitation": invitation, "Password": ""])
        let data = try await request(endpoint, suffix: "", method: "POST", body: body)
        let lease = try JSONDecoder().decode(Lease.self, from: data)
        guard validCode(lease.Code), !lease.Owner.isEmpty, lease.Owner.utf8.count <= 4096,
              lease.Owner.rangeOfCharacter(from: .controlCharacters) == nil else { throw URLError(.cannotDecodeContentData) }
        return lease
    }
    static func renew(_ endpoint: String, lease: Lease) async throws {
        _ = try await request(endpoint, suffix: "/" + lease.Code, method: "PUT", owner: lease.Owner)
    }
    static func remove(_ endpoint: String, lease: Lease) async throws {
        _ = try await request(endpoint, suffix: "/" + lease.Code, method: "DELETE", owner: lease.Owner)
    }
    static func resolve(_ endpoint: String, code: String, password: String) async throws -> RoomInvitation {
        guard validCode(code), password.utf16.count <= 128 else { throw RoomInvitation.Invalid.invitation }
        let body = try JSONEncoder().encode(["Password": password])
        let data = try await request(endpoint, suffix: "/" + code + "/resolve", method: "POST", body: body)
        let invitation = try JSONDecoder().decode(String.self, from: data)
        return try RoomInvitation.parse(invitation)
    }
}
