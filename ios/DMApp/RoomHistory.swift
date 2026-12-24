import Foundation

enum RoomHistory {
    struct Entry: Codable, Identifiable {
        let id: UUID
        let name: String
        let environment: RoomInvitation.RoomEnvironment
        let joinedAt: Date
    }
    private static let key = "DM.roomHistory.v1"
    static func entries() -> [Entry] {
        guard let data = UserDefaults.standard.data(forKey: key),
              let saved = try? JSONDecoder().decode([Entry].self, from: data) else { return [] }
        return Array(saved.prefix(20))
    }
    private static func save(_ entries: [Entry]) throws {
        UserDefaults.standard.set(try JSONEncoder().encode(entries), forKey: key)
    }
    static func record(_ room: RoomInvitation) throws {
        let entry = Entry(id: room.Session, name: room.Name, environment: room.Environment, joinedAt: Date())
        try save([entry] + Array(entries().filter { $0.id != entry.id }.prefix(19)))
    }
    static func remove(_ id: UUID) throws { try save(entries().filter { $0.id != id }) }
}
