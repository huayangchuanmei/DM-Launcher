import Foundation

struct RoomSkinEntry: Codable {
    let Name: String
    let Png: String
}

enum RoomSkinWire {
    static let requestLimit = 90_000
    static let responseLimit = 1_500_000

    static func frame(_ data: Data) -> Data {
        var length = UInt32(data.count).bigEndian
        var result = withUnsafeBytes(of: &length) { Data($0) }
        result.append(data)
        return result
    }

    static func size(_ header: Data, limit: Int) throws -> Int {
        guard header.count == 4 else { throw URLError(.cannotDecodeContentData) }
        let size = Int(header.reduce(UInt32(0)) { ($0 << 8) | UInt32($1) })
        guard size > 0, size <= limit else { throw URLError(.cannotDecodeContentData) }
        return size
    }
}
