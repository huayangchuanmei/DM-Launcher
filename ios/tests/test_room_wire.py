"""Exercise Android's actual manifest wire implementation against byte-level fixtures."""
import base64
import hashlib
import json
from pathlib import Path
import socket
import struct
import subprocess
import tempfile
import threading
import uuid

HERE = Path(__file__).resolve().parent
ANDROID = HERE.parents[1] / "android/app/src/main/java/com/dm/launcher/RoomWire.java"`n# The public upstream mirror may omit the separate Android tree. Keep an exact`n# protocol-source fixture so CI exercises the same R42 implementation either way.`nif not ANDROID.exists():`n    ANDROID = HERE / "fixtures/android/com/dm/launcher/RoomWire.java"
SESSION = uuid.UUID("00112233-4455-6677-8899-aabbccddeeff")


def receive(sock, count):
    data = b""
    while len(data) < count:
        part = sock.recv(count - len(data))
        if not part:
            raise EOFError()
        data += part
    return data


def main():
    with tempfile.TemporaryDirectory() as tmp:
        subprocess.run(["javac", "-encoding", "UTF-8", "-source", "8", "-target", "8", "-d", tmp,
                        str(ANDROID), str(HERE / "RoomModSync.java"),
                        str(HERE / "RoomWireInterop.java")], check=True)
        java = ["java", "-cp", tmp, "com.dm.launcher.RoomWireInterop"]
        def run(*args):
            return subprocess.check_output(java + list(args), text=True).strip()

        assert base64.b64decode(run("bytes")) == SESSION.bytes_le
        expected = hashlib.sha256(("A" * 64 + "B" * 64).encode()).hexdigest().upper()
        assert run("digest") == expected
        host = subprocess.Popen(java + ["host"], stdout=subprocess.PIPE, text=True)
        try:
            port = int(host.stdout.readline())
            with socket.create_connection(("127.0.0.1", port), timeout=5) as client:
                client.sendall(SESSION.bytes_le)
                size, = struct.unpack(">i", receive(client, 4))
                assert receive(client, size) == b"[]"
            with socket.create_connection(("127.0.0.1", port), timeout=5) as client:
                client.sendall(bytes(16))
                assert struct.unpack(">i", receive(client, 4))[0] == -1
        finally:
            host.terminate()
            host.wait(timeout=5)
            host.stdout.close()

        # Exercise Android's actual session discriminator and TCP handler with
        # the same length-prefixed JSON sent by the iOS skin exchange.
        host = subprocess.Popen(java + ["skin-host"], stdout=subprocess.PIPE, text=True)
        try:
            port = int(host.stdout.readline())
            skin_id = bytearray(SESSION.bytes_le)
            skin_id[0] ^= 0x10
            entry = {"Name": "Steve", "Png": base64.b64encode(b"fixture").decode()}
            payload = json.dumps(entry, separators=(",", ":")).encode()
            with socket.create_connection(("127.0.0.1", port), timeout=5) as client:
                client.sendall(skin_id + struct.pack(">I", len(payload)) + payload)
                size, = struct.unpack(">I", receive(client, 4))
                assert json.loads(receive(client, size)) == [entry]
        finally:
            host.terminate()
            host.wait(timeout=5)
            host.stdout.close()

        with socket.socket() as server:
            server.bind(("127.0.0.1", 0))
            server.listen(1)
            server.settimeout(5)
            errors = []
            def serve():
                try:
                    with server.accept()[0] as client:
                        assert receive(client, 16) == SESSION.bytes_le
                        payload = b'[{"Name":"example.jar","Hash":"abc"}]'
                        client.sendall(struct.pack(">i", len(payload)) + payload)
                except Exception as error:
                    errors.append(error)
            worker = threading.Thread(target=serve)
            worker.start()
            result = base64.b64decode(run("fetch", str(server.getsockname()[1])))
            worker.join(timeout=6)
            assert not worker.is_alive() and not errors
            assert result == b'[{"Name":"example.jar","Hash":"abc"}]'
    print("PASS: Android manifest framing, UUID byte order and digest fixtures")


if __name__ == "__main__":
    main()
