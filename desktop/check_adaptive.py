"""Optional live model integration check. The native example links only fake backends."""
import argparse
import asyncio
import os
from pathlib import Path
import threading
import bridge

async def run():
    parser=argparse.ArgumentParser()
    parser.add_argument("example",type=Path)
    parser.add_argument("--engine",default="ChatGPT (Codex)")
    parser.add_argument("--model",default="")
    args=parser.parse_args()
    fixture=args.example.resolve(strict=True)
    if fixture.name!="voice_fixture.exe":
        raise ValueError("Use the fake desktop example only")
    os.environ["FREEFALL_VOICE_TARGET"]="4242:1"
    os.environ.pop("FREEFALL_DRIVE_TARGET",None)
    request=(args.engine,args.model,"editor.exe","Adaptive",
             "Turn the blue tile green. Click the blue tile once, then look again. If it has moved and is "
             "still blue, click it at its new position. Stop when the tile is green.")
    try:
        bridge.options(*request)
        raise AssertionError("Missing consent was accepted")
    except ValueError as exc:
        assert "consent" in str(exc) or "approve" in str(exc)
    os.environ["FREEFALL_DRIVE_TARGET"]="4242:1"
    result=await bridge.run_task(*bridge.options(*request),threading.Event(),client=fixture)
    print(result)
    assert "Fake frames" in result and "stage 2 clicks 2" in result

if __name__=="__main__":
    asyncio.run(run())
