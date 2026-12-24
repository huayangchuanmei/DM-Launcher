import Foundation
import zlib

// ZIP archives used for world saves. ZIP64, encryption and links are unsupported.
enum WorldArchive {
    private struct Entry {
        let path: String
        let directory: Bool
        let method: UInt16
        let crc: UInt32
        let compressed: Int
        let size: Int
        let offset: Int
    }
    private static func u16(_ data: Data, _ offset: Int) throws -> UInt16 {
        guard offset >= 0, offset + 2 <= data.count else { throw CocoaError(.fileReadCorruptFile) }
        return UInt16(data[offset]) | UInt16(data[offset + 1]) << 8
    }
    private static func u32(_ data: Data, _ offset: Int) throws -> UInt32 {
        UInt32(try u16(data, offset)) | UInt32(try u16(data, offset + 2)) << 16
    }
    private static func read(_ file: FileHandle, at offset: Int, count: Int) throws -> Data {
        guard offset >= 0, count >= 0 else { throw CocoaError(.fileReadCorruptFile) }
        try file.seek(toOffset: UInt64(offset))
        let data = try file.read(upToCount: count) ?? Data()
        guard data.count == count else { throw CocoaError(.fileReadCorruptFile) }
        return data
    }
    private static func unpack(_ file: FileHandle, at offset: Int, entry: Entry, to target: URL) throws {
        try Data().write(to: target, options: .withoutOverwriting)
        let output = try FileHandle(forWritingTo: target)
        defer { try? output.close() }
        try file.seek(toOffset: UInt64(offset))
        var remaining = entry.compressed
        var written = 0
        var checksum: uLong = 0
        func write(_ data: Data) throws {
            written += data.count
            guard written <= entry.size else { throw CocoaError(.fileReadCorruptFile) }
            checksum = data.withUnsafeBytes { crc32(checksum, $0.bindMemory(to: Bytef.self).baseAddress, uInt($0.count)) }
            try output.write(contentsOf: data)
        }
        if entry.method == 0 {
            guard remaining == entry.size else { throw CocoaError(.fileReadCorruptFile) }
            while remaining > 0 {
                try Task.checkCancellation()
                let chunk = try file.read(upToCount: min(65536, remaining)) ?? Data()
                guard !chunk.isEmpty else { throw CocoaError(.fileReadCorruptFile) }
                remaining -= chunk.count
                try write(chunk)
            }
        } else {
            guard entry.method == 8, remaining > 0 else { throw CocoaError(.fileReadCorruptFile) }
        var stream = z_stream()
        guard inflateInit2_(&stream, -MAX_WBITS, ZLIB_VERSION, Int32(MemoryLayout<z_stream>.size)) == Z_OK else {
            throw CocoaError(.fileReadCorruptFile)
        }
        defer { inflateEnd(&stream) }
            let capacity = 65536
            var buffer = [UInt8](repeating: 0, count: capacity)
            var finished = false
            while remaining > 0 && !finished {
                try Task.checkCancellation()
                let chunk = try file.read(upToCount: min(capacity, remaining)) ?? Data()
                guard !chunk.isEmpty else { throw CocoaError(.fileReadCorruptFile) }
                remaining -= chunk.count
                try chunk.withUnsafeBytes { (input: UnsafeRawBufferPointer) in
                    stream.next_in = UnsafeMutablePointer(mutating: input.bindMemory(to: Bytef.self).baseAddress)
                    stream.avail_in = uInt(input.count)
                    var produced: Int
                    repeat {
                        let result = buffer.withUnsafeMutableBytes { (dest: UnsafeMutableRawBufferPointer) -> Int32 in
                            stream.next_out = dest.bindMemory(to: Bytef.self).baseAddress
                            stream.avail_out = uInt(capacity)
                            return inflate(&stream, Z_NO_FLUSH)
                        }
                        produced = capacity - Int(stream.avail_out)
                        if produced > 0 { try write(Data(buffer.prefix(produced))) }
                        guard result == Z_OK || result == Z_STREAM_END || (result == Z_BUF_ERROR && produced == 0 && stream.avail_in == 0)
                        else { throw CocoaError(.fileReadCorruptFile) }
                        if result == Z_STREAM_END {
                            guard stream.avail_in == 0, remaining == 0 else { throw CocoaError(.fileReadCorruptFile) }
                            finished = true
                        }
                    } while !finished && (stream.avail_in > 0 || produced == capacity)
                }
            }
            guard finished else { throw CocoaError(.fileReadCorruptFile) }
        }
        guard written == entry.size, UInt32(truncatingIfNeeded: checksum) == entry.crc else {
            throw CocoaError(.fileReadCorruptFile)
        }
    }
    static func importWorld(_ source: URL, into saves: URL) throws {
        try extract(source, into: saves, name: source.deletingPathExtension().lastPathComponent, world: true)
    }
    static func extractInstance(_ source: URL, to destination: URL) throws {
        try extract(source, into: destination.deletingLastPathComponent(), name: destination.lastPathComponent, world: false)
    }
    private static func extract(_ source: URL, into saves: URL, name: String, world: Bool) throws {
        let access = source.startAccessingSecurityScopedResource()
        defer { if access { source.stopAccessingSecurityScopedResource() } }
        let file = try FileHandle(forReadingFrom: source)
        defer { try? file.close() }
        let length = try file.seekToEnd()
        guard length >= 22, length <= 2_147_483_648 else { throw CocoaError(.fileReadCorruptFile) }
        let tailSize = min(Int(length), 65_557)
        let tail = try read(file, at: Int(length) - tailSize, count: tailSize)
        var end: Int?
        for pos in stride(from: tailSize - 22, through: 0, by: -1) {
            if try u32(tail, pos) == 0x06054b50, pos + 22 + Int(try u16(tail, pos + 20)) == tailSize {
                end = pos
                break
            }
        }
        guard let end, try u16(tail, end + 4) == 0, try u16(tail, end + 6) == 0,
              try u16(tail, end + 8) == u16(tail, end + 10) else { throw CocoaError(.fileReadCorruptFile) }
        let count = Int(try u16(tail, end + 10))
        let centralSize = Int(try u32(tail, end + 12))
        let centralOffset = Int(try u32(tail, end + 16))
        guard count > 0, count < 60_000, centralSize <= 32 * 1024 * 1024,
              centralOffset + centralSize <= Int(length) - tailSize + end else { throw CocoaError(.fileReadCorruptFile) }
        let central = try read(file, at: centralOffset, count: centralSize)
        var entries: [Entry] = []
        var names = Set<String>()
        var cursor = 0
        var total = 0
        for _ in 0..<count {
            guard try u32(central, cursor) == 0x02014b50 else { throw CocoaError(.fileReadCorruptFile) }
            let flags = try u16(central, cursor + 8)
            let method = try u16(central, cursor + 10)
            let crc = try u32(central, cursor + 16)
            let compressed = Int(try u32(central, cursor + 20))
            let size = Int(try u32(central, cursor + 24))
            let nameLength = Int(try u16(central, cursor + 28))
            let extra = Int(try u16(central, cursor + 30))
            let comment = Int(try u16(central, cursor + 32))
            let mode = (try u32(central, cursor + 38) >> 16) & 0xf000
            let offset = Int(try u32(central, cursor + 42))
            let start = cursor + 46
            guard flags & 1 == 0, method == 0 || method == 8, mode != 0xa000,
                  start + nameLength + extra + comment <= central.count,
                  let name = String(data: central.subdata(in: start..<(start + nameLength)), encoding: .utf8),
                  !name.hasPrefix("/"), !name.contains("\\"), !name.contains(":"),
                  name.rangeOfCharacter(from: .controlCharacters) == nil,
                  size <= 512 * 1024 * 1024, compressed <= 512 * 1024 * 1024 else { throw CocoaError(.fileReadCorruptFile) }
            let directory = name.hasSuffix("/")
            let path = directory ? String(name.dropLast()) : name
            let parts = path.split(separator: "/", omittingEmptySubsequences: false)
            guard !parts.isEmpty, parts.allSatisfy({ !$0.isEmpty && $0 != "." && $0 != ".." }),
                  names.insert(path.lowercased()).inserted else { throw CocoaError(.fileReadCorruptFile) }
            total += size
            guard total <= 2_147_483_648 else { throw CocoaError(.fileReadTooLarge) }
            entries.append(Entry(path: path, directory: directory, method: method, crc: crc,
                                 compressed: compressed, size: size, offset: offset))
            cursor = start + nameLength + extra + comment
        }
        var prefix = ""
        if world {
            let levels = entries.filter { !$0.directory && ($0.path == "level.dat" || $0.path.hasSuffix("/level.dat")) }
            guard levels.count == 1, let level = levels.first else { throw CocoaError(.fileReadCorruptFile) }
            prefix = String(level.path.dropLast("level.dat".count))
        }
        guard !name.isEmpty, name != ".", name != ".." else { throw CocoaError(.fileWriteInvalidFileName) }
        let destination = saves.appendingPathComponent(name, isDirectory: true)
        guard !FileManager.default.fileExists(atPath: destination.path) else { throw CocoaError(.fileWriteFileExists) }
        let stage = saves.appendingPathComponent(".import-" + UUID().uuidString, isDirectory: true)
        try FileManager.default.createDirectory(at: stage, withIntermediateDirectories: true)
        defer { try? FileManager.default.removeItem(at: stage) }
        for entry in entries where entry.path.hasPrefix(prefix) {
            let relative = String(entry.path.dropFirst(prefix.count))
            if relative.isEmpty { continue }
            let target = stage.appendingPathComponent(relative, isDirectory: entry.directory)
            if entry.directory {
                try FileManager.default.createDirectory(at: target, withIntermediateDirectories: true)
                continue
            }
            let header = try read(file, at: entry.offset, count: 30)
            guard try u32(header, 0) == 0x04034b50 else { throw CocoaError(.fileReadCorruptFile) }
            let payload = entry.offset + 30 + Int(try u16(header, 26)) + Int(try u16(header, 28))
            guard payload + entry.compressed <= centralOffset else { throw CocoaError(.fileReadCorruptFile) }
            try FileManager.default.createDirectory(at: target.deletingLastPathComponent(), withIntermediateDirectories: true)
            try unpack(file, at: payload, entry: entry, to: target)
        }
        try FileManager.default.moveItem(at: stage, to: destination)
    }

    private static func append16(_ value: UInt16, to data: inout Data) {
        var value = value.littleEndian
        withUnsafeBytes(of: &value) { data.append(contentsOf: $0) }
    }
    private static func append32(_ value: UInt32, to data: inout Data) {
        var value = value.littleEndian
        withUnsafeBytes(of: &value) { data.append(contentsOf: $0) }
    }
    // Store entries without compression to keep memory usage bounded.
    static func exportWorld(_ world: URL, to archive: URL) throws {
        let manager = FileManager.default
        var enumerationError: Error?
        guard manager.fileExists(atPath: world.appendingPathComponent("level.dat").path),
              let enumerator = manager.enumerator(at: world, includingPropertiesForKeys: [.isRegularFileKey,
                  .isDirectoryKey, .isSymbolicLinkKey, .fileSizeKey], options: [], errorHandler: { _, error in
                      enumerationError = error
                      return false
              }) else { throw CocoaError(.fileWriteUnknown) }
        try Data().write(to: archive, options: .withoutOverwriting)
        var complete = false
        defer { if !complete { try? manager.removeItem(at: archive) } }
        let output = try FileHandle(forWritingTo: archive)
        defer { try? output.close() }
        var central = Data()
        var offset: UInt32 = 0
        var count: UInt16 = 0
        let base = world.standardizedFileURL.path + "/"
        while let file = enumerator.nextObject() as? URL {
            let values = try file.resourceValues(forKeys: [.isRegularFileKey, .isDirectoryKey, .isSymbolicLinkKey, .fileSizeKey])
            guard values.isSymbolicLink != true, file.standardizedFileURL.path.hasPrefix(base) else {
                throw CocoaError(.fileWriteNoPermission)
            }
            if values.isDirectory == true { continue }
            guard values.isRegularFile == true, let size = values.fileSize, size >= 0, size <= 512 * 1024 * 1024,
                  count < 59_999 else { throw CocoaError(.fileReadTooLarge) }
            let name = Data((world.lastPathComponent + "/" + String(file.standardizedFileURL.path.dropFirst(base.count))).utf8)
            guard name.count <= 65535, UInt64(offset) + UInt64(size) + UInt64(name.count) + 46 <= 2_147_483_648 else {
                throw CocoaError(.fileReadTooLarge)
            }
            let start = offset
            var header = Data()
            append32(0x04034b50, to: &header)
            for value in [UInt16(20), 0x0808, 0, 0, 33] { append16(value, to: &header) }
            for value in [UInt32(0), 0, 0] { append32(value, to: &header) }
            append16(UInt16(name.count), to: &header)
            append16(0, to: &header)
            header.append(name)
            try output.write(contentsOf: header)
            let input = try FileHandle(forReadingFrom: file)
            defer { try? input.close() }
            var checksum: uLong = 0
            var written = 0
            while let chunk = try input.read(upToCount: 65536), !chunk.isEmpty {
                written += chunk.count
                guard written <= size else { throw CocoaError(.fileReadCorruptFile) }
                checksum = chunk.withUnsafeBytes { crc32(checksum, $0.bindMemory(to: Bytef.self).baseAddress, uInt($0.count)) }
                try output.write(contentsOf: chunk)
            }
            guard written == size else { throw CocoaError(.fileReadCorruptFile) }
            var descriptor = Data()
            for value in [UInt32(0x08074b50), UInt32(truncatingIfNeeded: checksum), UInt32(size), UInt32(size)] {
                append32(value, to: &descriptor)
            }
            try output.write(contentsOf: descriptor)
            let next = UInt64(offset) + UInt64(header.count + size + descriptor.count)
            guard next <= 2_147_483_648 else { throw CocoaError(.fileReadTooLarge) }
            offset = UInt32(next)
            append32(0x02014b50, to: &central)
            for value in [UInt16(20), 20, 0x0808, 0, 0, 33] { append16(value, to: &central) }
            for value in [UInt32(truncatingIfNeeded: checksum), UInt32(size), UInt32(size)] { append32(value, to: &central) }
            for value in [UInt16(name.count), 0, 0, 0, 0] { append16(value, to: &central) }
            append32(0, to: &central)
            append32(start, to: &central)
            central.append(name)
            guard central.count <= 32 * 1024 * 1024 else { throw CocoaError(.fileReadTooLarge) }
            count += 1
        }
        if let enumerationError { throw enumerationError }
        guard UInt64(offset) + UInt64(central.count) + 22 <= 2_147_483_648 else {
            throw CocoaError(.fileReadTooLarge)
        }
        try output.write(contentsOf: central)
        var end = Data()
        append32(0x06054b50, to: &end)
        for value in [UInt16(0), 0, count, count] { append16(value, to: &end) }
        append32(UInt32(central.count), to: &end)
        append32(offset, to: &end)
        append16(0, to: &end)
        try output.write(contentsOf: end)
        complete = true
    }
}
