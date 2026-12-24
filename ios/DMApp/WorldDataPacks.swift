import Foundation
import zlib

enum WorldDataPacks {
    private static let invalid = CocoaError(.fileReadCorruptFile)
    private struct Reader {
        let bytes: [UInt8]
        var pos = 0
        var lists: [String: (Range<Int>, [Data])] = [:]
        mutating func take(_ count: Int) throws -> [UInt8] {
            guard count >= 0, pos <= bytes.count, count <= bytes.count - pos else { throw WorldDataPacks.invalid }
            defer { pos += count }
            return Array(bytes[pos..<(pos + count)])
        }
        mutating func number(_ count: Int) throws -> Int {
            try take(count).reduce(0) { ($0 << 8) | Int($1) }
        }
        mutating func string() throws -> Data {
            let length = try number(2)
            return Data(try take(length))
        }
        mutating func payload(_ tag: Int, path: [String], depth: Int) throws {
            guard depth <= 64 else { throw WorldDataPacks.invalid }
            switch tag {
            case 1: _ = try take(1)
            case 2: _ = try take(2)
            case 3, 5: _ = try take(4)
            case 4, 6: _ = try take(8)
            case 7, 11, 12:
                let count = try number(4)
                let width = tag == 7 ? 1 : tag == 11 ? 4 : 8
                guard count <= 16 * 1024 * 1024 / width else { throw WorldDataPacks.invalid }
                _ = try take(count * width)
            case 8: _ = try string()
            case 9:
                let start = pos
                let element = try number(1)
                let count = try number(4)
                guard count <= 1_000_000, element != 0 || count == 0 else { throw WorldDataPacks.invalid }
                if (element == 8 || (element == 0 && count == 0)) &&
                    (path == ["Data", "DataPacks", "Enabled"] || path == ["Data", "DataPacks", "Disabled"]) {
                    var values: [Data] = []
                    for _ in 0..<count { values.append(try string()) }
                    lists[path.last!] = (start..<pos, values)
                } else {
                    for _ in 0..<count { try payload(element, path: [], depth: depth + 1) }
                }
            case 10:
                while true {
                    let child = try number(1)
                    if child == 0 { break }
                    let name = String(decoding: try string(), as: UTF8.self)
                    try payload(child, path: path + [name], depth: depth + 1)
                }
            default: throw WorldDataPacks.invalid
            }
        }
        mutating func parse() throws {
            guard try number(1) == 10 else { throw WorldDataPacks.invalid }
            _ = try string()
            try payload(10, path: [], depth: 0)
            guard lists["Enabled"] != nil, lists["Disabled"] != nil else { throw WorldDataPacks.invalid }
        }
    }
    private static func transform(_ data: Data, compress: Bool) throws -> Data {
        guard !data.isEmpty, data.count <= 32 * 1024 * 1024 else { throw WorldDataPacks.invalid }
        var stream = z_stream()
        let size = Int32(MemoryLayout<z_stream>.size)
        let initialized = compress
            ? deflateInit2_(&stream, Z_DEFAULT_COMPRESSION, Z_DEFLATED, MAX_WBITS + 16, 8, Z_DEFAULT_STRATEGY, ZLIB_VERSION, size)
            : inflateInit2_(&stream, MAX_WBITS + 16, ZLIB_VERSION, size)
        guard initialized == Z_OK else { throw WorldDataPacks.invalid }
        defer { if compress { deflateEnd(&stream) } else { inflateEnd(&stream) } }
        var output = Data()
        var buffer = [UInt8](repeating: 0, count: 65536)
        try data.withUnsafeBytes { (input: UnsafeRawBufferPointer) in
            stream.next_in = UnsafeMutablePointer(mutating: input.bindMemory(to: Bytef.self).baseAddress)
            stream.avail_in = uInt(input.count)
            while true {
                let result = buffer.withUnsafeMutableBytes { (dest: UnsafeMutableRawBufferPointer) -> Int32 in
                    stream.next_out = dest.bindMemory(to: Bytef.self).baseAddress
                    stream.avail_out = 65536
                    return compress ? deflate(&stream, Z_FINISH) : inflate(&stream, Z_NO_FLUSH)
                }
                let produced = 65536 - Int(stream.avail_out)
                output.append(contentsOf: buffer.prefix(produced))
                guard output.count <= 32 * 1024 * 1024 else { throw WorldDataPacks.invalid }
                if result == Z_STREAM_END {
                    guard stream.avail_in == 0 else { throw WorldDataPacks.invalid }
                    break
                }
                guard result == Z_OK, produced > 0 else { throw WorldDataPacks.invalid }
            }
        }
        return output
    }
    // Java NBT strings use modified UTF-8.
    private static func encoded(_ text: String) -> Data {
        var bytes: [UInt8] = []
        for unit in text.utf16 {
            if unit > 0 && unit <= 0x7f { bytes.append(UInt8(unit)) }
            else if unit <= 0x7ff {
                bytes += [UInt8(0xc0 | (unit >> 6)), UInt8(0x80 | (unit & 0x3f))]
            } else {
                bytes += [UInt8(0xe0 | (unit >> 12)), UInt8(0x80 | ((unit >> 6) & 0x3f)), UInt8(0x80 | (unit & 0x3f))]
            }
        }
        return Data(bytes)
    }
    private static func list(_ values: [Data]) throws -> [UInt8] {
        guard values.count <= 1_000_000 else { throw WorldDataPacks.invalid }
        let count = UInt32(values.count).bigEndian
        var bytes: [UInt8] = [8]
        withUnsafeBytes(of: count) { bytes.append(contentsOf: $0) }
        for value in values {
            guard value.count <= 65535 else { throw WorldDataPacks.invalid }
            bytes += [UInt8(value.count >> 8), UInt8(value.count & 255)]
            bytes.append(contentsOf: value)
        }
        return bytes
    }
    private static func read(_ world: URL) throws -> ([UInt8], [String: (Range<Int>, [Data])]) {
        let file = world.appendingPathComponent("level.dat")
        let size = try file.resourceValues(forKeys: [.fileSizeKey, .isSymbolicLinkKey])
        guard size.isSymbolicLink != true, let count = size.fileSize, count <= 32 * 1024 * 1024 else { throw WorldDataPacks.invalid }
        let bytes = Array(try transform(Data(contentsOf: file), compress: false))
        var reader = Reader(bytes: bytes)
        try reader.parse()
        return (bytes, reader.lists)
    }
    static func enabled(_ world: URL, pack: String) throws -> Bool {
        let (_, lists) = try read(world)
        return lists["Enabled"]?.1.contains(encoded("file/" + pack)) == true
    }
    static func enabled(_ world: URL, packs: [String]) throws -> Set<String> {
        let (_, lists) = try read(world)
        let values = Set(lists["Enabled"]?.1 ?? [])
        return Set(packs.filter { values.contains(encoded("file/" + $0)) })
    }
    static func setEnabled(_ world: URL, pack: String, enabled: Bool, backup: URL) throws {
        guard pack == URL(fileURLWithPath: pack).lastPathComponent, pack != ".", pack != "..",
              !pack.contains("\\"), !pack.contains(":") else { throw WorldDataPacks.invalid }
        var (bytes, lists) = try read(world)
        guard let on = lists["Enabled"], let off = lists["Disabled"] else { throw WorldDataPacks.invalid }
        let value = encoded("file/" + pack)
        var enabledList = on.1.filter { $0 != value }
        var disabledList = off.1.filter { $0 != value }
        if enabled { enabledList.append(value) } else { disabledList.append(value) }
        let changes = [(on.0, try list(enabledList)), (off.0, try list(disabledList))].sorted { $0.0.lowerBound > $1.0.lowerBound }
        for (range, replacement) in changes { bytes.replaceSubrange(range, with: replacement) }
        let result = try transform(Data(bytes), compress: true)
        guard !FileManager.default.fileExists(atPath: backup.path) else { throw CocoaError(.fileWriteFileExists) }
        try FileManager.default.createDirectory(at: backup.deletingLastPathComponent(), withIntermediateDirectories: true)
        do {
            try WorldArchive.exportWorld(world, to: backup)
            try result.write(to: world.appendingPathComponent("level.dat"), options: .atomic)
        } catch {
            try? FileManager.default.removeItem(at: backup)
            throw error
        }
    }
    static func restore(_ world: URL, from archive: URL, backup: URL) throws {
        let manager = FileManager.default
        let parent = world.deletingLastPathComponent()
        let stage = parent.appendingPathComponent(".restore-" + UUID().uuidString, isDirectory: true)
        let old = parent.appendingPathComponent(".previous-" + UUID().uuidString, isDirectory: true)
        try manager.createDirectory(at: stage, withIntermediateDirectories: true)
        defer { try? manager.removeItem(at: stage) }
        try WorldArchive.importWorld(archive, into: stage)
        let restored = stage.appendingPathComponent(archive.deletingPathExtension().lastPathComponent, isDirectory: true)
        _ = try read(restored)
        guard !manager.fileExists(atPath: backup.path) else { throw CocoaError(.fileWriteFileExists) }
        try manager.createDirectory(at: backup.deletingLastPathComponent(), withIntermediateDirectories: true)
        try WorldArchive.exportWorld(world, to: backup)
        try manager.moveItem(at: world, to: old)
        do { try manager.moveItem(at: restored, to: world) }
        catch {
            try manager.moveItem(at: old, to: world)
            throw error
        }
        try? manager.removeItem(at: old)
    }
    static func importPack(_ source: URL, world: URL, backup: URL) throws {
        let manager = FileManager.default
        let access = source.startAccessingSecurityScopedResource()
        defer { if access { source.stopAccessingSecurityScopedResource() } }
        let name = source.lastPathComponent
        let values = try source.resourceValues(forKeys: [.isRegularFileKey, .isSymbolicLinkKey])
        guard values.isRegularFile == true, values.isSymbolicLink != true,
              source.pathExtension.lowercased() == "zip", !name.contains("\\"), !name.contains(":") else {
            throw WorldDataPacks.invalid
        }
        let stage = manager.temporaryDirectory.appendingPathComponent(UUID().uuidString, isDirectory: true)
        defer { try? manager.removeItem(at: stage) }
        try manager.createDirectory(at: stage, withIntermediateDirectories: true)
        let contents = stage.appendingPathComponent("contents", isDirectory: true)
        try WorldArchive.extractInstance(source, to: contents)
        let metadata = contents.appendingPathComponent("pack.mcmeta")
        guard manager.fileExists(atPath: metadata.path),
              ((try metadata.resourceValues(forKeys: [.fileSizeKey])).fileSize ?? Int.max) <= 1024 * 1024,
              (try JSONSerialization.jsonObject(with: Data(contentsOf: metadata))) as? [String: Any] != nil else {
            throw WorldDataPacks.invalid
        }
        let folder = world.appendingPathComponent("datapacks", isDirectory: true)
        try manager.createDirectory(at: folder, withIntermediateDirectories: true)
        let target = folder.appendingPathComponent(name)
        guard !manager.fileExists(atPath: target.path) else { throw CocoaError(.fileWriteFileExists) }
        let copy = stage.appendingPathComponent("pack.zip")
        try manager.copyItem(at: source, to: copy)
        let level = world.appendingPathComponent("level.dat")
        let original = try Data(contentsOf: level)
        try setEnabled(world, pack: name, enabled: true, backup: backup)
        do { try manager.moveItem(at: copy, to: target) }
        catch {
            try original.write(to: level, options: .atomic)
            throw error
        }
    }
}
