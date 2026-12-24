"""Exercise the repository's room directory on loopback with an isolated build."""
import json
import os
from pathlib import Path
import secrets
import shutil
import socket
import subprocess
import tempfile
import time
import urllib.error
import urllib.request

ROOT = Path(__file__).resolve().parents[2]


def main():
    with tempfile.TemporaryDirectory() as tmp:
        root = Path(tmp)
        source = ROOT / "tools/RoomRelay"
        for name in ("RoomRelay.csproj", "Program.cs", "PeerDirectory.cs"):
            shutil.copyfile(source / name, root / name)
        (root / "NuGet.Config").write_text(
            "<configuration><packageSources><clear /></packageSources></configuration>", encoding="utf8")
        env = dict(os.environ, DM_RELAY_SECRET=secrets.token_hex(32),
                   DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_NOLOGO="1")
        subprocess.run(["dotnet", "build", "--nologo", "-c", "Release"], cwd=root, env=env, check=True)
        with socket.socket() as sock:
            sock.bind(("127.0.0.1", 0))
            port = sock.getsockname()[1]
        with (root / "server.log").open("w", encoding="utf8") as log:
            process = subprocess.Popen(["dotnet", str(root / "bin/Release/net9.0/RoomRelay.dll"),
                                        "--urls", f"http://127.0.0.1:{port}"],
                                       cwd=root, env=env, stdout=log, stderr=subprocess.STDOUT)
            try:
                origin = f"http://127.0.0.1:{port}"
                def request(path, method="GET", body=None, owner=None):
                    headers = {"Accept": "application/json"}
                    if body is not None:
                        headers["Content-Type"] = "application/json"
                    if owner:
                        headers["Authorization"] = "Bearer " + owner
                    req = urllib.request.Request(origin + path, method=method, headers=headers,
                        data=json.dumps(body).encode() if body is not None else None)
                    with urllib.request.urlopen(req, timeout=3) as response:
                        return response.read()
                for _ in range(100):
                    if process.poll() is not None:
                        raise RuntimeError("RoomRelay exited")
                    try:
                        request("/health")
                        break
                    except OSError:
                        time.sleep(0.1)
                else:
                    raise RuntimeError("RoomRelay did not start")
                lease = json.loads(request("/peer-rooms", "POST",
                    {"Invitation": "DMJOIN1.fixture", "Password": "test"}))
                code = lease.get("code", lease.get("Code"))
                owner = lease.get("owner", lease.get("Owner"))
                assert isinstance(code, str) and isinstance(owner, str)
                path = "/peer-rooms/" + code
                try:
                    request(path + "/resolve", "POST", {"Password": "wrong"})
                    raise AssertionError("Invalid password accepted")
                except urllib.error.HTTPError as error:
                    assert error.code == 401
                assert json.loads(request(path + "/resolve", "POST", {"Password": "test"})) == "DMJOIN1.fixture"
                request(path, "PUT", owner=owner)
                request(path, "DELETE", owner=owner)
                try:
                    request(path + "/resolve", "POST", {"Password": "test"})
                    raise AssertionError("Deleted room resolved")
                except urllib.error.HTTPError as error:
                    assert error.code == 404
                print("PASS: room directory publish, password, resolve, renew and delete")
            finally:
                process.terminate()
                process.wait(timeout=10)


if __name__ == "__main__":
    main()
