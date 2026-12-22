"""Local Windows front end for Freefall. One authenticated loopback server per request."""
import asyncio

import hmac
import os
from pathlib import Path

import re
import secrets
import subprocess
import sys
import tempfile
import threading
import json

from http import HTTPStatus

ROOT = Path(__file__).resolve().parent
CLIENT = ROOT / "freefall-windows.exe"
ENGINES = {"Offline demo":"fake", "Offline commands":"offline", "Ollama":"ollama", "LM Studio":"lmstudio", "OpenAI":"openai", "OpenRouter":"openrouter"}
ENGINES["ChatGPT (Codex)"]="chatgpt"
ENGINES["Free on this PC"]="ollama"
MODES = {"Preview":"dry-run", "Guide":"guide", "Background":"background", "Adaptive":"drive"}
KEYS = {"openai":"OPENAI_API_KEY", "openrouter":"OPENROUTER_API_KEY"}
PORTS = {"ollama":11434, "lmstudio":1234}

def options(engine, model, app, mode, task):
    if engine not in ENGINES or mode not in MODES:
        raise ValueError("Choose an engine and mode.")
    vendor = ENGINES[engine]
    if mode=="Adaptive" and (vendor in ("fake","offline") or not os.environ.get("FREEFALL_VOICE_TARGET")
        or os.environ.get("FREEFALL_DRIVE_TARGET")!=os.environ["FREEFALL_VOICE_TARGET"]):
        raise ValueError("Start an Adaptive session and approve screen and cursor control first.")
    if vendor=="chatgpt":
        model="default"
    if engine=="Free on this PC":
        model="qwen3.5:4b-mtp-q4_K_M"
    if vendor == "fake":
        return "fake:demo", "", "dry-run", "show me a dry run"
    model, app, task = model.strip(), app.strip(), task.strip()
    if vendor=="offline":
        model="instant"
        from freefall import instant
        if not instant.match(task,platform="windows",app=app):
            raise ValueError("Use a short command like zoom in, scroll down or type Hello. For longer tasks choose a vision model.")
    if not re.fullmatch(r'[\w./:-]{1,160}', model):
        raise ValueError("Enter your vision model ID.")
    if not app or len(app)>180 or any(c in app for c in '\\/:*?"<>|\r\n') or app.lower()==".exe":
        raise ValueError("Enter a running app’s executable name, such as notepad.exe.")
    if not task or len(task.encode()) > 32768:
        raise ValueError("Enter a task of up to 32 KiB.")
    if vendor in KEYS and not os.getenv(KEYS[vendor]):
        raise ValueError("Set "+KEYS[vendor]+" in Windows and reopen Freefall. No screen was captured.")
    return vendor+":"+model, app, MODES[mode], task

async def run_task(*args, **kwargs):
    from freefall.providers._http import aclose_all
    try:
        return await _session(*args, **kwargs)
    finally:
        if "freefall.providers.chatgpt" in sys.modules:
            await sys.modules["freefall.providers.chatgpt"].close_all()
        await aclose_all()

async def _session(spec, app, mode, task, stop, *, client=CLIENT):
    from websockets.asyncio.server import serve
    from freefall.server import Hub
    from freefall.config import Config
    from freefall.providers import get_provider
    vendor = spec.partition(":")[0]
    if vendor not in ENGINES.values() or mode not in MODES.values():
        raise ValueError("Unsupported engine or mode.")
    demo = spec == "fake:demo"
    if not demo and not app.strip():
        raise ValueError("Select one app first.")
    if vendor == "fake" and mode != "dry-run":
        raise ValueError("The demo is preview only.")
    if vendor in PORTS:
        try:
            _, writer = await asyncio.wait_for(asyncio.open_connection("127.0.0.1",PORTS[vendor]), 3)
            writer.close()
            await writer.wait_closed()
        except OSError as exc:
            raise ValueError(f"Start the local model server on port {PORTS[vendor]} and try again. No screen was captured.") from exc
    token = secrets.token_hex(32)
    def authenticate(conn, req):
        values = req.headers.get_all("x-freefall-launch")
        if len(values)!=1 or not hmac.compare_digest(values[0].encode(),token.encode()):
            return conn.respond(HTTPStatus.FORBIDDEN,"Access denied\n")
    drive=mode=="drive"
    if drive and (not os.getenv("FREEFALL_VOICE_TARGET") or os.getenv("FREEFALL_DRIVE_TARGET")!=os.getenv("FREEFALL_VOICE_TARGET")):
        raise ValueError("Missing session consent for this app.")
    with tempfile.TemporaryDirectory(prefix="Freefall-",ignore_cleanup_errors=True) as data:
        cfg = Config(provider=spec, decider="fake" if demo else "local", stt="fake:search",
                     data_dir=data, runs_dir=data, log_sessions=False, confirmations=True,
                     drive_allowed=drive, max_seconds=300 if drive else 120, max_turns=24 if drive else 0)
        if vendor in PORTS:
            cfg.base_urls[vendor]=f"http://127.0.0.1:{PORTS[vendor]}/v1"
            cfg.key_envs[vendor]=[]
        if cfg.base_url(vendor) != cfg.base_urls.get(vendor, "").rstrip("/"):
            raise ValueError("Custom provider URLs are disabled in the desktop build.")
        if vendor!="offline":
            provider=get_provider(spec, cfg)
            if vendor=="chatgpt":
                await provider.warm()
                cfg.codex_bin=provider.codex_bin
        if stop.is_set():
            return "Stopped."
        hub = Hub(cfg)
        async with serve(hub.websocket,"127.0.0.1",0,origins=[None],max_size=8<<20,
                         close_timeout=1,process_request=authenticate) as srv:
            port = srv.sockets[0].getsockname()[1]
            args = [str(client),"--stdin-text","--brain",f"ws://127.0.0.1:{port}/v1/session",
                    "--mode",mode,"--seconds",str(cfg.max_seconds+15)]
            args += ["--fake"] if demo else ["--private",app]
            env = {k:v for k,v in os.environ.items() if k.upper() in
                   ("SYSTEMROOT","WINDIR","TEMP","TMP","LOCALAPPDATA","USERPROFILE","SYSTEMDRIVE")}
            env["FREEFALL_LAUNCH_TOKEN"] = token
            if drive:
                env["FREEFALL_DRIVE_TARGET"]=os.environ["FREEFALL_DRIVE_TARGET"]
            if "FREEFALL_VOICE_TARGET" in os.environ:
                env["FREEFALL_VOICE_TARGET"] = os.environ["FREEFALL_VOICE_TARGET"]
            if stop.is_set():
                return "Stopped."
            proc = await asyncio.create_subprocess_exec(*args, stdin=subprocess.PIPE,
                stdout=subprocess.PIPE,stderr=subprocess.PIPE,cwd=ROOT,env=env,creationflags=subprocess.CREATE_NO_WINDOW)
            io = asyncio.create_task(proc.communicate(task.encode("utf-8")))
            try:
                async with asyncio.timeout(cfg.max_seconds+30):
                    while not io.done():
                        if stop.is_set():
                            return "Stopped."
                        await asyncio.wait([io],timeout=.1)
                    out, err = await io
            finally:
                if proc.returncode is None:
                    # Closing the socket lets the client release held keys and buttons.
                    srv.close()
                    await asyncio.wait([io],timeout=3)
                if proc.returncode is None:
                    try:
                        proc.kill()
                    except ProcessLookupError:
                        pass
                    await proc.wait()
                await asyncio.gather(io,return_exceptions=True)
                if vendor=="chatgpt":
                    from freefall.providers.chatgpt import close_all
                    await close_all()
            lines = out.decode("utf-8","replace").splitlines()
            if proc.returncode:
                errors = [s for s in err.decode("utf-8","replace").splitlines() if not s.startswith("Freefall is sharing")]
                raise RuntimeError("\n".join(errors[-4:]) or f"Windows client stopped with code {proc.returncode}.")
            if any(s.startswith("stopped:") for s in lines):
                return "Stopped with Esc."
            result = [s.removeprefix("say: ") for s in lines if not s.startswith("session ") and " ok=true" not in s]
            return "\n".join(result) or "Task finished."


async def read_answer(provider, question):
    from freefall.types import Message
    messages=[
        Message("system", 'Answer a general knowledge question for a voice assistant. Your only allowed '
                'output is one line of the form say "answer" with one plain spoken sentence of at most '
                '30 words. Use calm British English, with understated humour when appropriate. Use Sir sparingly. '
                'You have no screen, live data or desktop controls. Never claim to perform an action.'),
        Message("user",question),
    ]
    # This endpoint has no Hub, planner, native client, images, or action dispatch.
    result="".join([part async for part in provider.stream(messages,images=())]).strip()
    match=re.fullmatch(r'say "([^"\r\n]{1,280})"',result)
    if not match:
        raise ValueError("I couldn't get a short spoken answer. Try rephrasing the question.")
    return match.group(1)

async def question_only(question,stop):
    from freefall.config import Config
    from freefall.providers import chatgpt
    if not question.strip() or len(question)>2000:
        raise ValueError("Please ask a shorter question.")
    with tempfile.TemporaryDirectory(prefix="Freefall-answer-",ignore_cleanup_errors=True) as folder:
        provider=chatgpt.create("default",Config(data_dir=folder,log_sessions=False))
        answer=asyncio.create_task(read_answer(provider,question))
        try:
            async with asyncio.timeout(75):
                while not answer.done():
                    if stop.is_set():
                        return "Stopped."
                    await asyncio.wait([answer],timeout=.15)
                return answer.result()
        finally:
            answer.cancel()
            await asyncio.gather(answer,return_exceptions=True)
            await chatgpt.close_all()

def main():
    # A closed command pipe means the desktop closed unexpectedly.
    request = json.loads(sys.stdin.buffer.readline().decode("utf-8-sig"))
    question=request[:4]==["ChatGPT (Codex)","default","","Question"] and len(request)==5
    if not question and not re.fullmatch(r"[0-9]+:[0-9]+", os.environ.get("FREEFALL_VOICE_TARGET","")):
        raise ValueError("Select a running window first.")
    stop = threading.Event()
    def watch():
        try:
            os.read(0, 1)
        finally:
            stop.set()
    threading.Thread(target=watch, daemon=True).start()
    if question:
        if os.getenv("FREEFALL_DRIVE_TARGET") or os.getenv("FREEFALL_VOICE_TARGET"):
            raise ValueError("Questions must have no desktop target.")
        print(asyncio.run(question_only(request[4],stop)))
        return
    args = options(*request)
    print(asyncio.run(run_task(*args, stop)))

if __name__ == "__main__":
    try:
        main()
    except Exception as error:
        print(str(error) or type(error).__name__)
        sys.exit(1)



