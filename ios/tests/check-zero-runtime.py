#!/usr/bin/env python3
"""Validate the pinned iOS Java 8 Zero archive without extracting it."""
import hashlib
import pathlib
import struct
import sys
import tarfile


EXPECTED_SHA256 = "d1ab7ea3860d0a50878a6786cafbb1336a3f44381538cb5a5d6c897a36a72559"
ROOT = "java-8-openjdk"
REQUIRED = {
    "java-8-openjdk/lib/server/libffi.8.dylib",
    "java-8-openjdk/lib/server/libjvm.dylib",
    "java-8-openjdk/lib/jli/libjli.dylib",
}
IOS_MACHOS = REQUIRED


def verify_ios_arm64_macho(data: bytes, path: str) -> None:
    if len(data) < 32 or data[:4] != bytes.fromhex("cffaedfe"):
        raise SystemExit(path + " is not a 64-bit Mach-O file")
    header = struct.unpack_from("<IiiIIIII", data)
    if header[1] != 0x0100000C:
        raise SystemExit(path + " is not ARM64")
    command_count, command_bytes = header[4], header[5]
    if command_count > 4096 or 32 + command_bytes > len(data):
        raise SystemExit(path + " has invalid Mach-O load commands")
    offset = 32
    ios_device = False
    for _ in range(command_count):
        if offset + 8 > len(data):
            raise SystemExit(path + " has truncated Mach-O load commands")
        command, size = struct.unpack_from("<II", data, offset)
        if size < 8 or offset + size > len(data):
            raise SystemExit(path + " has invalid Mach-O load command size")
        if command == 0x32 and size >= 12:
            ios_device = struct.unpack_from("<I", data, offset + 8)[0] == 2
        elif command == 0x25:
            ios_device = True
        offset += size
    if not ios_device:
        raise SystemExit(path + " is not marked for iOS device")


def main(path: pathlib.Path) -> None:
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for chunk in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(chunk)
    if digest.hexdigest() != EXPECTED_SHA256:
        raise SystemExit("Java Zero archive checksum mismatch")

    with tarfile.open(path, mode="r:xz") as archive:
        members = archive.getmembers()
        if len(members) > 4096 or sum(member.size for member in members) > 512 * 1024 * 1024:
            raise SystemExit("Java Zero archive exceeds limits")
        names = set()
        for member in members:
            parts = pathlib.PurePosixPath(member.name).parts
            if not parts or parts[0] != ROOT or ".." in parts or member.name.startswith("/"):
                raise SystemExit("Unexpected Java Zero archive path")
            if member.name in names:
                raise SystemExit("Duplicate Java Zero archive path")
            names.add(member.name)
            if not (member.isdir() or member.isfile()):
                raise SystemExit("Unsupported Java Zero archive entry")
        missing = REQUIRED - names
        if missing:
            raise SystemExit("Java Zero archive is missing " + ", ".join(sorted(missing)))
        for name in IOS_MACHOS:
            stream = archive.extractfile(name)
            if stream is None:
                raise SystemExit("Cannot read " + name)
            verify_ios_arm64_macho(stream.read(128 * 1024 * 1024 + 1), name)
    print("PASS: pinned Java 8 Zero archive, iOS ARM64 Mach-O files and paths")


if __name__ == "__main__":
    if len(sys.argv) != 2:
        raise SystemExit("Usage: check-zero-runtime.py ARCHIVE")
    main(pathlib.Path(sys.argv[1]))
