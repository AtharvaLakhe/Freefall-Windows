"""Speech checks. Default: text rules only, no model needed.

python -X utf8 desktop/check_speech.py [CLIP.wav "expected words"]
With a 16 kHz mono clip it also runs the real recognizer from runtime/speech beside speech.py.
"""
import re
import sys
import wave
import speech

def rules():
    for heard,want in (("Open YouTube and breathe.","Open YouTube in Brave."),("open brey","Open Brave"),("free fall open you tube","Freefall open YouTube"),
                       ("A proof.","Approve."),("Open YouTube and Brave.","Open YouTube in Brave."),("Open Chrome and Brave.","Open Chrome and Brave."),("Open Nepad and write a note","Open Notepad and write a note"),("Uh.",""),("Take a deep breath and breathe out","Take a deep breath and breathe out"),("Send a whats app message","Send a WhatsApp message")):
        assert speech.tidy(heard)==want,(heard,speech.tidy(heard))
    patience=lambda text:speech.Listener.patience(None,text)
    assert patience("Stop.")<.5 and patience("Don’t do it")<.5 and patience("Approve")<.5,"One-word replies must act at once"
    assert patience("Open Notepad and write")>1.5 and patience("Find a hotel in")>1.5,"Unfinished sentences must wait"
    assert .8<patience("Book a table for four tonight")<1.3
    print("Speech rules passed.")

def clip(path,want):
    import numpy
    with wave.open(path) as w:
        assert w.getframerate()==16000 and w.getnchannels()==1 and w.getsampwidth()==2,"Use a 16 kHz mono 16-bit WAV"
        audio=numpy.frombuffer(w.readframes(w.getnframes()),"<i2").astype("float32")/32768
    heard=[]
    listener=speech.Listener(lambda text,final:heard.append(text) if final else None)
    audio=numpy.concatenate([audio,numpy.zeros(speech.RATE*3,"float32")])
    for i in range(0,len(audio)-speech.FRAME,speech.FRAME):
        listener.feed(audio[i:i+speech.FRAME])
    plain=lambda t:re.sub(r"[^a-z0-9 ]","",t.lower())
    assert plain(" ".join(heard))==plain(want),heard
    print("Recognized:",heard[0])

if __name__=="__main__":
    rules()
    if len(sys.argv)==3:
        clip(sys.argv[1],sys.argv[2])
