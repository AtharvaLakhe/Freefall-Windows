<div align="center">

# Freefall Windows

**Voice control for Windows. Use quick offline commands or give Adaptive mode a goal.**

[**Download for Windows x64**](https://github.com/AtharvaLakhe/Freefall-Windows/releases/download/v0.6.1/Freefall-Voice-0.6.1-win-x64.zip) · [Release notes and checksum](https://github.com/AtharvaLakhe/Freefall-Windows/releases/tag/v0.6.1) · [Build from source](BUILD.md)

<img src="media/preview.gif" width="730" alt="Freefall Voice previews a voice request for YouTube in Brave and demonstrates typing into the practice pad."/>

Actual Windows app running on synthesized speech. The test intercepts browser launch to show the intended URL. [Full-size screenshot](media/browser.png)

</div>

### Check your microphone first

<img src="media/brave-caption.png" width="552" alt="Rounded floating bar showing the caption Open Brave with a separate Stop button"/>

Select your input, click **Test mic**, say **“Open Brave”** and pause. The meter shows audio strength. The caption shows the words the recognizer heard. No commands run during this test. If the words are wrong, click **End test** and try a different microphone.

To control your PC, click **End test**, then **Start listening** and approve the session. The rounded bar shows interim words while you speak and scrolls as the phrase grows. Only a completed phrase can run a command. Click a final caption to stop listening and edit it in Freefall. If the input field already contains a draft, Freefall preserves it. A click cannot undo a command already sent.

In **My desktop**, the portable build runs [Whisper](https://github.com/openai/whisper) locally using [whisper.cpp](https://github.com/ggml-org/whisper.cpp) and a quantized English model. Use an AVX2-capable CPU. Audio passes through memory and is never written to a recording file. Adaptive requests can still send recognized text and the selected app's screen to the chosen model. The speech model downloads during the build and is included in the ZIP.

### Try a voice conversation

<img src="media/new-tab.png" width="552" alt="Windows preview recognizing Open a new tab in Brave and showing its new tab plan"/>

Say **“Freefall, open a new tab in Brave.”** After the reply, say **“Open another one.”** For 90 seconds, browser requests can use the browser from your last spoken browser command. Named new tabs open a blank page. You can also combine a request into one step, like **“Open Brave and search YouTube for jazz.”**

**“Freefall, what time is it?”** works offline. With **Adaptive** and **ChatGPT (Codex)**, try **“Freefall, explain why the sky is blue.”** General questions such as this send the question text to Codex with no screenshot or desktop controls. Answers can be wrong and have no live web access. For a task involving the screen, give a direct instruction.

Use **Freefall**, **Hey Freefall** or **Fallfree** for spoken replies in the bundled desktop recognizer. The app suppresses microphone input during playback. Wait for **LISTENING** before speaking again. Use the **STOP** button to interrupt playback. Freefall uses a British English Windows voice if installed, otherwise your default system voice.

### Give Freefall a goal

1. Extract the entire ZIP and open **Freefall Voice.exe**. Pick the microphone you actually use, including your headset if applicable.
2. Keep **My desktop** and choose **Adaptive** under **Mode**. This selects **ChatGPT (Codex)**. You need the signed-in Microsoft Store version of Codex on Windows. You can also select another vision engine.
3. Click **Start listening** and review the request for screen and cursor control. The meter should move when you speak. Bring your target app to the front and keep it there.
4. Say **“Freefall, make this photo warmer using a new adjustment layer.”** Or **“Ask the app to center this heading and make it bold.”** These are example requests. The model decides which controls to use from the screen.
5. Follow progress on the floating bar. Say **“cancel task”** to interrupt or **“stop listening”** to switch off the mic. Press **Esc twice** during a task to interrupt the native client.

[See the Adaptive controls](media/adaptive.png). For a typed request, select the running app under **Control**, choose **Adaptive**, enter your goal and click **Run**.

After a verified spoken task, try **“Freefall, now soften the shadows.”** Follow-ups starting with words such as “now” or “also” can include your last verified request in that same app window for up to two minutes. Pausing or stopping clears this context and the remembered browser. Changing documents inside a window can change the target, so check the document before speaking.

**What Adaptive can do.** It can inspect one app's visible windows and accessible controls, use the real mouse and keyboard, and plan again from an updated view. Each task is bound to an app process, with a limit of 24 planning turns or five minutes. Routine actions run after session approval. Actions flagged for additional confirmation are declined. Simple direct commands retain their own confirmation rules.

**Before you use it.** Work on a copy and stay at the PC. A vision provider can receive screenshots of the app's windows, interface text and your task. Model errors, nearby voices or unexpected UI changes can cause unwanted edits. A final visual check compares the initial and latest view when the planner claims success. This can miss mistakes. Review the result before saving. An unverified result may already include changes.

### Try offline commands

1. Extract the full ZIP and open **Freefall Voice.exe**. Keep **My desktop** and **Offline** selected.
2. Click **Start listening** or press **F8** with Freefall in focus. Read the prompt and choose **OK**.
3. Say **“Fallfree, open YouTube tab in Brave.”** Wait for Brave, then say **“scroll down.”** You can substitute Chrome, Edge or Firefox.
4. Say **“open Notepad.”** With a blank document in front, say **“type hello.”**
5. Say **“stop listening”** or click **STOP** on the floating bar. **Ctrl+Alt+F8** also works when the global shortcut is available.

The mic starts off. In **My desktop**, both *Fallfree* and *Freefall* are optional. Speak one command at a time. The bar shows the current action, even when another window has focus. **Pause listening** keeps the microphone on for **resume listening** and **stop listening**. Nearby speech and speaker audio can trigger actions. Stop before opening sensitive content.

### What can I say?

| Goal | Try saying |
| --- | --- |
| Browse | “Open GitHub in Chrome”, “search YouTube for jazz”, “search Google for train times” |
| Navigate tabs | “New tab”, “next tab”, “previous tab”, “go back”, “reopen tab” |
| Change windows | “Open Calculator”, “switch to Brave”, “switch window”, “maximize window” |
| Edit the focused field | “Type good morning”, “press tab”, “select all”, “copy”, “paste” |
| Activate a visible control | “Click Play”, then “confirm action” |
| Stop or get help | “Cancel action”, “pause listening”, “show commands”, “stop listening” |

**Click by position.** Say **“show grid”** to divide the front window into nine squares. Say **“grid five”** to narrow in on the middle square, or choose another number. Repeat until the target is at the center. Say **“click here”**, check the position and say **“confirm action”**. Say **“hide grid”** to dismiss it.

Clicks, Enter, paste, closing a tab and several editing shortcuts require **“confirm action”** within 12 seconds in the same foreground window. Check the target before confirming. Stopping cannot undo an action already sent. Typing and most navigation act immediately.

Offline mode uses local English speech recognition and a set of supported commands. Opening sites and searching still use the internet. Site shortcuts include YouTube, Google, GitHub, Gmail, Google Docs, Drive, Reddit, Wikipedia, Netflix and Spotify. Specify your browser to choose it explicitly. Without a browser name Freefall tries Brave first, followed by Chrome, Edge and Firefox. App launches depend on installation and Windows registration. For switching, an exact running process name may also work. Named clicks require a unique enabled control exposed through Windows UI Automation. Some windows reject simulated input.

### Practice or work in one selected app

Use the **Freefall** wake word for each spoken request in these modes. For a dry run inside Freefall, choose **Practice pad** and say **“Freefall, type hello.”**


Stop listening, open an app and pick its process under **Control**. Start with a blank document and **Preview**. The selection stays bound to that process until you change it. If the app restarts, select it again.

| Mode | What happens |
| --- | --- |
| Practice pad | Type and clear text inside Freefall. No other window or AI service is involved. |
| Preview | See planned steps for the selected app without clicking or typing. |
| Guide | Ask a vision model for instructions and follow them yourself. |
| Background | Allow input to the chosen app. Try “Freefall, type hello” with a text field focused. Some apps ignore background input. |

Wait for a task to finish before speaking the next one. Say **“Freefall, cancel task”** to interrupt a task and keep listening. Stopping cannot undo changes already made. Nearby voices and speaker audio can trigger commands. The app asks once per listening session before working with another app. The model bridge declines requests requiring a separate action confirmation. Shortcuts with modifier keys may fail in Background.

### Choose an engine

- **ChatGPT (Codex)** uses a signed Windows Store installation and its existing sign-in. Usage counts against your account limits. Freefall validates the package and CLI signature before connecting. It uses the CLI for model planning with shell execution and MCP servers disabled.
- **Offline commands** handle short instructions such as “scroll down”, “press tab” and “type hello” without a model account.
- **Ollama** and **LM Studio** use local endpoints on ports 11434 and 1234 respectively. Start your server and enter the exact vision model ID.
- **OpenAI** and **OpenRouter** use the corresponding Windows environment variable, `OPENAI_API_KEY` or `OPENROUTER_API_KEY`. Restart the app after setting it. Provider charges may apply.

When you target another process, Freefall can read its visible windows and accessible controls, including in Preview. A selected AI service may receive those images, controls and the task text. The desktop app does not save microphone recordings. Check how your chosen model provider handles requests.

### Compatibility

This unsigned Windows x64 preview uses .NET Framework 4.8. Practice pad and single-app voice sessions use the Windows English desktop speech recognizer. The ZIP includes the native client and Python runtime. Choose the specific headset under **Microphone** if the Windows default hears the wrong device. A flat meter means you should check the selected input, hardware mute and connection. If the meter moves but words are missed, try **“Open Notepad”** first. Use **“Freefall”** or **“Ask”** for open-ended goals in Adaptive. If speech is unavailable, check the input device, microphone access for desktop apps and installed speech language components. Typed input still works. Dictation support varies by speech pack.

[Report a problem](https://github.com/AtharvaLakhe/Freefall-Windows/issues) with your Windows version, mode and a reproducible example. Leave out private screenshots, keys and transcripts.

### Credits

Freefall Voice is an independent Windows edition based on [Freefall by Walid Boulanouar and contributors](https://github.com/walidboulanouar/freefall/tree/4367cb87f6538fa871664f6d35cdc65d4464c33f). This repository contains the relevant upstream source, Windows client changes, a WPF desktop interface, continuous speech support and packaging tools. [MIT license](LICENSE). [Nunito font license](desktop/fonts/OFL.txt).
