"""Offline speech for Freefall. Raw 16 kHz mono PCM on stdin, one JSON line per caption on stdout.

A neural voice detector finds speech in room noise and Parakeet turns it into text on the CPU, so the
graphics card stays free for the agent. Audio is never written to disk.

python speech.py             listen on stdin
python speech.py --download  fetch the speech model once, with progress
"""
import hashlib
import collections
import json
from pathlib import Path
import re
import sys
import threading
import time
import urllib.request

HERE=Path(__file__).resolve().parent/"speech"
BASE="https://huggingface.co/csukuangfj/sherpa-onnx-nemo-parakeet-tdt-0.6b-v2-int8/resolve/main/"
FILES={
    "encoder.int8.onnx":(BASE,652282309,"92a10bd9c23936ea0566c29f963bc57c2a5df4261b6a8921c39abea66557ca8b"),
    "decoder.int8.onnx":(BASE,7257753,"4d097bae3bac5c96018d5293ba39f1b657296102b142affda40378f38b020f41"),
    "joiner.int8.onnx":(BASE,1739080,"77a29f3e5ac7d37074e0af465391b80f314015d5b97f0f90c6c7767f1d56f428"),
    "tokens.txt":(BASE,9384,"ec182b70dd42113aff6c5372c75cac58c952443eb22322f57bbd7f53977d497d"),
    "silero_vad.onnx":("https://github.com/k2-fsa/sherpa-onnx/releases/download/asr-models/",643854,
                       "9e2449e1087496d8d4caba907f23e0bd3f78d91fa552479bb9c23ac09cbb1fd6"),
}
RATE,FRAME=16000,512

# One-word replies should act at once. Unfinished sentences deserve more patience.
CONTROL=re.compile(r"^(stop|stop it|cancel|cancel (that|task)|approved?|don'?t do it|no|yes|done|i'?ve done it|continue|"
                   r"stop listening|pause listening|resume listening|confirm action|scroll (up|down)|go back|click here)$")
DANGLING=re.compile(r"\b(and|to|for|from|in|on|at|of|with|under|over|between|the|a|an|my|then|write|saying|say|says|type|search|"
                    r"open|book|find|send|named|called|about|by|or|that|is)$")
# Words this app hears every day that a general model spells its own way.
FIXES=[(re.compile(r"\b(in|and|on|using|with) (?:breathe|brey|bray|grey|gray|breve|grave|braves|breathing)\b(?=[.!?]?$)",re.I),"in Brave"),
       (re.compile(r"^open (?:breathe|brey|bray|breve|grave|braves)\b",re.I),"Open Brave"),
       (re.compile(r"\b(?:free fall|fall free|three fall|freefold)\b",re.I),"Freefall"),
       (re.compile(r"\byou tube\b",re.I),"YouTube"),(re.compile(r"\bwhats? app\b",re.I),"WhatsApp"),
       (re.compile(r"\bn[eo]t?[ -]?pad\b",re.I),"Notepad"),(re.compile(r"^((?:open|play|search|find) (?!chrome|edge|firefox|opera).+?) (?:and|in) (?:brave|bre|brave browser)\b(?=[.!?]?$)",re.I),r"\1 in Brave"),
       (re.compile(r"\bnote ?pad\b|\bnot bad and (?=write|right|type)",re.I),lambda m:"Notepad and " if "and" in m[0].lower() else "Notepad"),
       (re.compile(r"^(open notepad and) right\b",re.I),r"\1 write"),(re.compile(r"\bg ?mail\b",re.I),"Gmail"),
       (re.compile(r"^(?:a )?proof\b(?=[.!?]?$)",re.I),"Approve")]

FILLER=re.compile(r"^(uh+|um+|hm+|mm+|ah+|oh|er+|huh|yeah|okay|ok|so|the|and|a|i)[.!?,]*$",re.I)

def tidy(text):
    text=" ".join(text.split())
    if FILLER.match(text):
        return ""
    for pattern,to in FIXES:
        text=pattern.sub(to,text)
    return text

def missing():
    return [n for n,(_,size,_) in FILES.items() if not (HERE/n).is_file() or (HERE/n).stat().st_size!=size]

def download(report):
    """Fetch what is missing, resume broken downloads and check every file."""
    HERE.mkdir(parents=True,exist_ok=True)
    need=missing()
    total=sum(FILES[n][1] for n in need) or 1
    before=0
    for name in need:
        base,size,digest=FILES[name]
        part=HERE/(name+".part")
        for attempt in range(6):
            have=part.stat().st_size if part.exists() else 0
            if have>=size:
                break
            try:
                ask=urllib.request.Request(base+name,headers={"User-Agent":"Freefall","Range":f"bytes={have}-"})
                with urllib.request.urlopen(ask,timeout=30) as r,part.open("ab" if r.status==206 else "wb") as f:
                    if r.status!=206:
                        have=0
                    while block:=r.read(1<<18):
                        f.write(block)
                        have+=len(block)
                        report(int(100*(before+have)/total),total)
            except OSError:
                time.sleep(1+attempt)
        with part.open("rb") as f:
            if hashlib.file_digest(f,"sha256").hexdigest()!=digest:
                part.unlink()
                raise OSError(f"{name} did not download correctly. Check your connection and try again.")
        part.replace(HERE/name)
        before+=size

class Listener:
    """Feed it frames. It calls heard(text, final) for live captions and finished phrases."""
    def __init__(self,heard,folder=HERE,threads=6):
        import numpy, sherpa_onnx
        self.np,self.heard=numpy,heard
        self.model=sherpa_onnx.OfflineRecognizer.from_transducer(encoder=str(folder/"encoder.int8.onnx"),decoder=str(folder/"decoder.int8.onnx"),
            joiner=str(folder/"joiner.int8.onnx"),tokens=str(folder/"tokens.txt"),num_threads=threads,model_type="nemo_transducer")
        config=sherpa_onnx.VadModelConfig()
        config.silero_vad.model=str(folder/"silero_vad.onnx")
        config.silero_vad.threshold=.5
        config.silero_vad.min_silence_duration=.05
        config.silero_vad.min_speech_duration=.1
        config.sample_rate=RATE
        self.vad=sherpa_onnx.VoiceActivityDetector(config,buffer_size_in_seconds=30)
        self.floor,self.loud=.004,.02
        self.reset()

    behind=staticmethod(lambda:0.0)                       # seconds of audio still waiting
    cost=.15                                              # how long recognition takes on this PC right now

    def reset(self):
        self.audio,self.speaking,self.quiet,self.voiced,self.shown,self.text=[],False,0,0,0,None
        self.caption,self.steady="",0

    def level(self,frame):
        """Bring quiet microphones up to a normal level without lifting the room noise over it."""
        rms=float(self.np.sqrt(self.np.mean(frame*frame)))+1e-6
        self.floor=min(rms,self.floor*1.004)              # drops at once, creeps up slowly
        self.loud=max(rms,self.loud*.998)
        return frame*max(1.0,min(14.0,.09/self.loud,.013/self.floor))

    def decode(self):
        began=time.monotonic()
        audio=self.np.concatenate(self.audio)
        audio=audio*min(8.0,.6/max(1e-3,float(self.np.abs(audio).max())))
        stream=self.model.create_stream()
        stream.accept_waveform(RATE,self.np.concatenate([audio,self.np.zeros(RATE//5,"float32")]))
        self.model.decode_stream(stream)
        self.cost=.6*self.cost+.4*(time.monotonic()-began)
        return tidy(stream.result.text)

    def patience(self,text):
        words=re.sub(r"[^a-z' ]","",text.lower().replace("’","'")).strip()
        if CONTROL.match(words):
            return .4
        return 1.9 if DANGLING.search(words) else .95

    def feed(self,frame):
        frame=self.level(frame)
        self.vad.accept_waveform(frame)
        while not self.vad.empty():
            self.vad.pop()                                # only its live yes or no is used
        self.audio.append(frame)
        step=FRAME/RATE
        if self.vad.is_speech_detected():
            self.speaking=True
            self.quiet,self.text=0,None
            self.voiced+=step
            # Live captions are a courtesy. They never delay the finished phrase.
            if self.voiced-self.shown>=max(.35,3*self.cost) and self.behind()<.2:
                since,self.shown=self.voiced-self.shown,self.voiced
                text=self.decode()
                # In a noisy room the detector can keep hearing speech. Words that stopped changing mean it is over.
                self.steady=self.steady+since if text==self.caption else 0
                self.caption=text
                if text and self.steady>=self.patience(text)-.1:
                    self.reset()
                    self.heard(text,True)
                elif text:
                    self.heard(text,False)
        elif not self.speaking:
            self.audio=self.audio[-14:]                   # keep 0.45 s of lead-in
            return
        else:
            self.quiet+=step
            if self.quiet>=.35 and self.text is None:
                self.text=self.decode()
            if self.text is not None and self.quiet>=self.patience(self.text):
                text,tail=self.text,self.audio[-14:]
                self.reset()
                self.audio=tail                           # the next words may already have begun
                if text:
                    self.heard(text,True)
        if len(self.audio)*step>28:                       # never run a phrase that was cut off
            self.reset()

    def flush(self):
        """The user let go of the key. Whatever was said is the whole phrase."""
        text=self.decode() if self.speaking and self.voiced>.12 else ""
        self.reset()
        if text:
            self.heard(text,True)

def main():
    sys.stdout.reconfigure(encoding="utf-8")
    def say(**data):
        sys.stdout.write(json.dumps(data,ensure_ascii=False)+"\n")
        sys.stdout.flush()
    try:
        last=[-1]
        def progress(percent,total):
            if percent!=last[0]:
                last[0]=percent
                say(loading=percent,size=total)
        if missing():
            download(progress)
        if "--download" in sys.argv:
            say(ready=True)
            return
        listener=Listener(lambda text,final:say(text=text,final=final))
    except Exception as exc:
        say(error=str(exc)[:300] or type(exc).__name__)
        return
    import numpy
    # A separate thread empties the pipe, so the microphone never has to wait for recognition and drop words.
    waiting,arrived,ended=collections.deque(),threading.Event(),threading.Event()
    def listen():
        while len(block:=sys.stdin.buffer.read(FRAME*2))==FRAME*2:
            waiting.append(block)
            arrived.set()
        ended.set()
        arrived.set()
    listener.behind=lambda:len(waiting)*FRAME/RATE
    if sys.platform=="win32":
        import ctypes
        ctypes.windll.kernel32.SetPriorityClass(ctypes.windll.kernel32.GetCurrentProcess(),0x8000)     # stay responsive when the PC is busy
    listener.audio=[numpy.zeros(FRAME,"float32")]*20
    listener.decode()                                     # the first run is slow, so do it before anyone speaks
    listener.reset()
    threading.Thread(target=listen,daemon=True).start()
    say(ready=True)
    while True:
        while waiting:
            listener.feed(numpy.frombuffer(waiting.popleft(),"<i2").astype("float32")/32768)
        if ended.is_set():
            listener.flush()
            return
        arrived.wait(.5)
        arrived.clear()

if __name__=="__main__":
    main()
