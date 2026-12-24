#!/usr/bin/env python3
"""Validate a pinned Amethyst iOS ARM64 Java runtime ZIP and nested tar.xz."""
import hashlib
import io
import pathlib
import struct
import sys
import tarfile
import zipfile
from typing import Optional

RUNTIMES = {
    "17": ("75e19f724afb6ffc86635fcbccc43e1e8b7345f0794261c745b16678561fe76f", "17.0.20"),
    "21": ("64043966e5e67e47bd244bb1e27f52367895674699f46693703ebd9a120b73fa", "21.0.8"),
}
REQUIRED = {"./release", "./lib/server/libjvm.dylib", "./lib/libjli.dylib"}


def safe_link(member: tarfile.TarInfo) -> bool:
    if member.islnk():
        target = pathlib.PurePosixPath(member.linkname)
    elif member.issym():
        target = pathlib.PurePosixPath(member.name).parent / member.linkname
    else:
        return True
    parts = []
    for part in target.parts:
        if part in ("", "."):
            continue
        if part == "..":
            if not parts:
                return False
            parts.pop()
        else:
            parts.append(part)
    return not target.is_absolute()


def verify_macho(data: bytes, path: str) -> None:
    if len(data) < 32 or data[:4] != bytes.fromhex("cffaedfe"):
        raise SystemExit(path + " is not a 64-bit Mach-O file")
    header = struct.unpack_from("<IiiIIIII", data)
    if header[1] != 0x0100000C:
        raise SystemExit(path + " is not ARM64")
    count, command_bytes = header[4], header[5]
    if count > 4096 or 32 + command_bytes > len(data):
        raise SystemExit(path + " has invalid load commands")
    offset = 32
    ios_device = False
    for _ in range(count):
        if offset + 8 > len(data):
            raise SystemExit(path + " has truncated load commands")
        command, size = struct.unpack_from("<II", data, offset)
        if size < 8 or offset + size > len(data):
            raise SystemExit(path + " has invalid load command size")
        if command == 0x32 and size >= 12:
            ios_device = struct.unpack_from("<I", data, offset + 8)[0] == 2
        elif command == 0x25:
            ios_device = True
        offset += size
    if not ios_device:
        raise SystemExit(path + " is not marked for iOS device")


def main(path: pathlib.Path, major: str, extract_to: Optional[pathlib.Path] = None) -> None:
    if major not in RUNTIMES:
        raise SystemExit("Supported Java runtime majors: " + ", ".join(RUNTIMES))
    expected_hash, expected_version = RUNTIMES[major]
    digest = hashlib.sha256(path.read_bytes()).hexdigest()
    if digest != expected_hash:
        raise SystemExit("Java " + major + " runtime ZIP SHA-256 mismatch")

    with zipfile.ZipFile(path) as outer:
        names = [item.filename for item in outer.infolist() if not item.is_dir()]
        if len(names) != 1 or ".." in pathlib.PurePosixPath(names[0]).parts or names[0].startswith("/"):
            raise SystemExit("Unexpected Java " + major + " runtime ZIP layout")
        with tarfile.open(fileobj=io.BytesIO(outer.read(names[0])), mode="r:xz") as archive:
            members = archive.getmembers()
            if len(members) > 4096 or sum(max(member.size, 0) for member in members) > 1024 * 1024 * 1024:
                raise SystemExit("Java " + major + " runtime exceeds limits")
            listed = set()
            for member in members:
                parts = pathlib.PurePosixPath(member.name).parts
                if (member.name in listed or (member.name != "." and not member.name.startswith("./"))
                        or ".." in parts or not safe_link(member)):
                    raise SystemExit("Unsafe or duplicate Java runtime archive path: " + member.name)
                listed.add(member.name)
                if not (member.isdir() or member.isfile() or member.issym() or member.islnk()):
                    raise SystemExit("Unsupported Java runtime archive entry: " + member.name)
            missing = REQUIRED - listed
            if missing:
                raise SystemExit("Java runtime missing: " + ", ".join(sorted(missing)))
            release = archive.extractfile("./release")
            details = release.read().decode("utf-8", "strict") if release else ""
            for expected in (f'JAVA_VERSION="{expected_version}"', 'OS_ARCH="aarch64"', 'OS_NAME="Darwin"'):
                if expected not in details:
                    raise SystemExit("Java runtime release metadata mismatch: " + expected)
            for name in ("./lib/server/libjvm.dylib", "./lib/libjli.dylib"):
                stream = archive.extractfile(name)
                if stream is None:
                    raise SystemExit("Cannot read " + name)
                verify_macho(stream.read(128 * 1024 * 1024 + 1), name)
            if extract_to is not None:
                extract_to.mkdir(parents=True, exist_ok=True)
                archive.extractall(path=extract_to, members=members)
    print(f"PASS: Java {major} {expected_version}, pinned SHA-256, iOS ARM64 JVM/JLI and safe archive paths")


if __name__ == "__main__":
    if len(sys.argv) not in (3, 4):
        raise SystemExit("Usage: check-ios-jre.py ARCHIVE.zip JAVA_MAJOR [EXTRACT_DIRECTORY]")
    main(pathlib.Path(sys.argv[1]), sys.argv[2], pathlib.Path(sys.argv[3]) if len(sys.argv) == 4 else None)
