# EasyTier standalone component
Upstream: https://github.com/EasyTier/EasyTier/tree/v2.6.4
License: LGPL-3.0. See LICENSE and GPL-3.0.txt. The launcher invokes separate executables; modified component source and patches are included in EasyTier-DM-no-pcap-source.zip.

DM modifications: pnet_datalink 0.35.0 raw packet capture entry points return null/unsupported; OS adapter enumeration skips Npcap filtering. No Npcap DLL is bundled. Legacy Windows 7 thunk linking is removed: Windows 10+ is required. The MSVC runtime is statically linked.

Build: install Rust MSVC, Microsoft C++ build tools and protoc 28.3. Set ASCII PROTOC, PROTOC_INCLUDE and CARGO_TARGET_DIR paths. Set RUSTFLAGS=-C target-feature=+crt-static, CARGO_PROFILE_RELEASE_LTO=false, CARGO_PROFILE_RELEASE_CODEGEN_UNITS=16. Unpack the included source and run:
 cargo build -p easytier --release --bin easytier-core --bin easytier-cli --no-default-features --features aes-gcm,smoltcp,socks5,websocket -j 4

Scope: no TUN interface, routing change, packet capture or service registration. Only game TCP and read-only manifest ports are forwarded. The socks5 feature supplies the port-forward implementation; no SOCKS5 listener is enabled by the launcher. EasyTier manages encrypted peer transport. The launcher only stops processes assigned to its own Windows Job.

Bundled SHA256:
{'easytier-cli.exe': '511E27334EE614DFFDF2D94215889A14772E4B3C3E865AAA9C3EFFD2DE8200A5', 'easytier-core.exe': 'FFCA2225EFA3AFC46856507FDA38C28D0397DD3630A7C18FF349FD1234269535'}
