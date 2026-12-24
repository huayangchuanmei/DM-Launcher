import Foundation

@main struct RoomSkinWireCheck {
    static func main() throws {
        let json = Data(#"{"Name":"Steve","Png":"Zml4dHVyZQ=="}"#.utf8)
        let frame = RoomSkinWire.frame(json)
        guard try RoomSkinWire.size(Data(frame.prefix(4)), limit: RoomSkinWire.requestLimit) == json.count,
              Data(frame.dropFirst(4)) == json else { fatalError("Invalid frame") }
        let decoded = try JSONDecoder().decode(RoomSkinEntry.self, from: json)
        guard decoded.Name == "Steve", decoded.Png == "Zml4dHVyZQ==" else { fatalError("Invalid entry") }
        for header in [Data(), Data([0, 0, 0, 0]), Data([255, 255, 255, 255])] {
            do {
                _ = try RoomSkinWire.size(header, limit: RoomSkinWire.requestLimit)
                fatalError("Accepted invalid frame")
            } catch {}
        }
        print("PASS: room skin JSON and length framing")
    }
}
