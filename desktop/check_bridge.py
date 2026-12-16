"""Run a preview against the Win32 test fixture, then verify mismatched identity is rejected."""
import ctypes, json, os, subprocess, sys
from pathlib import Path
from ctypes import wintypes
rt = Path(sys.argv[1]).resolve()/"runtime"
fixture = subprocess.Popen([sys.argv[2]],stdout=subprocess.PIPE,creationflags=subprocess.CREATE_NO_WINDOW)
try:
    assert b"ready pid=" in fixture.stdout.readline()
    times=[wintypes.FILETIME() for _ in range(4)]
    if not ctypes.windll.kernel32.GetProcessTimes(wintypes.HANDLE(int(fixture._handle)),*[ctypes.byref(t) for t in times]):
        raise ctypes.WinError()
    created=(times[0].dwHighDateTime<<32)+times[0].dwLowDateTime
    for offset in (0,1):
        env=dict(os.environ,FREEFALL_VOICE_TARGET=f"{fixture.pid}:{created+offset}")
        with subprocess.Popen([str(rt/'python.exe'),'-I','-B','-X','utf8','bridge.py'],cwd=rt,env=env,
            stdin=subprocess.PIPE,stdout=subprocess.PIPE,stderr=subprocess.PIPE,creationflags=subprocess.CREATE_NO_WINDOW) as p:
            p.stdin.write((json.dumps(['Offline commands','','freefall-fixture.exe','Preview','zoom in'])+'\n').encode())
            p.stdin.flush()
            try:
                p.wait(20)
            except subprocess.TimeoutExpired:
                p.kill()
                raise
            result=p.stdout.read().decode()
            print(result)
            assert (p.returncode==0 and 'control' in result) if not offset else (p.returncode!=0 and 'restarted' in result),result
finally:
    fixture.kill()
    fixture.wait()
