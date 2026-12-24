import Foundation

@main struct RoomDirectoryCheck {
    static func main() throws {
        for json in [#"{"code":"12345678","owner":"token"}"#, #"{"Code":"12345678","Owner":"token"}"#] {
            let lease = try JSONDecoder().decode(RoomDirectory.Lease.self, from: Data(json.utf8))
            guard lease.Code == "12345678", lease.Owner == "token" else { fatalError("Invalid lease") }
        }
        print("PASS: room directory lease response casing")
    }
}
