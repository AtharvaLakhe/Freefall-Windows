"""Exercise the text-only endpoint with a synthetic question in a staged build."""
import json
from pathlib import Path
import subprocess
import sys
import os

runtime = Path(sys.argv[1]).resolve() / "runtime"
request = ["ChatGPT (Codex)", "default", "", "Question", "What is twelve plus seven?"]
for targeted in (True, False):
    env = os.environ.copy()
    for key in ("FREEFALL_VOICE_TARGET", "FREEFALL_DRIVE_TARGET"):
        env.pop(key, None)
    if targeted:
        env["FREEFALL_VOICE_TARGET"] = "4242:1"
    with subprocess.Popen([str(runtime/"python.exe"), "-I", "-B", "-X", "utf8", "bridge.py"],
                          cwd=runtime, env=env, stdin=subprocess.PIPE, stdout=subprocess.PIPE,
                          stderr=subprocess.PIPE, creationflags=subprocess.CREATE_NO_WINDOW) as proc:
        proc.stdin.write((json.dumps(request)+"\n").encode())
        proc.stdin.flush()
        try:
            proc.wait(90)
        except subprocess.TimeoutExpired:
            proc.kill()
            raise
        result = proc.stdout.read().decode("utf-8").strip()
        print(result)
        if targeted:
            assert proc.returncode != 0 and "no desktop target" in result
        else:
            assert proc.returncode == 0 and ("19" in result or "nineteen" in result.lower())
