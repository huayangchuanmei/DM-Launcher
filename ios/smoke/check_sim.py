import os
import subprocess
import tempfile
import time
from pathlib import Path

device = os.environ.get("DM_DEVICE", "booted")
out = Path(os.environ.get("DM_RESULTS", "ci-results")).resolve()
out.mkdir(parents=True, exist_ok=True)
log = out / "console.log"
with log.open("wb") as stream:
    proc = subprocess.Popen(
        ["xcrun", "simctl", "launch", "--terminate-running-process", "--console",
         device, "org.dmlauncher.probe"], stdout=stream, stderr=subprocess.STDOUT)
    try:
        deadline = time.monotonic() + 120
        while time.monotonic() < deadline:
            data = log.read_bytes()
            if b"[DM] PASS   Java 8 Zero + external JAR" in data:
                subprocess.run(["xcrun", "simctl", "io", device, "screenshot",
                                str(out / "simulator.png")], check=True)
                print(data.decode(errors="replace"), flush=True)
                break
            if proc.poll() is not None:
                raise RuntimeError("Simulator console exited before PASS")
            time.sleep(1)
        else:
            raise TimeoutError("No PASS within 120 seconds")
    finally:
        proc.terminate()
        try:
            proc.wait(timeout=5)
        except subprocess.TimeoutExpired:
            proc.kill()
            proc.wait()
        print(log.read_text(errors="replace"), flush=True)
