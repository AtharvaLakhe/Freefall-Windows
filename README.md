<div align="center">

# Freefall Voice

**Say “Fallfree, open YouTube tab in Brave.” Then “scroll down.” Then “open Notepad.”**

[**Download for Windows x64**](https://github.com/AtharvaLakhe/freefall-voice/releases/download/v0.4.0/Freefall-Voice-0.4.0-win-x64.zip) · [Release notes and checksum](https://github.com/AtharvaLakhe/freefall-voice/releases/tag/v0.4.0) · [Build from source](BUILD.md)

<img src="media/preview.gif" width="730" alt="Freefall Voice previews a voice request for YouTube in Brave and demonstrates typing into the practice pad."/>

Actual Windows app running on synthesized speech. The test intercepts browser launch to show the intended URL. [Full-size screenshot](media/browser.png)

</div>

### Try it in a minute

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

### Ask a vision model

Choose an engine and enter the vision model ID before starting a session. Bring the intended app to the front, then say **“Ask”** followed by a task such as **“Ask what is on this page.”** This can send that app's windows and controls to the selected service and allow background actions in the app. Wait for completion or say **“cancel task.”** The model works within the selected process for each request. It cannot guarantee completion in every app.

### Practice or work in one selected app

Use the **Freefall** wake word for each spoken request in these modes. For a dry run inside Freefall, choose **Practice pad** and say **“Freefall, type hello.”**


Stop listening, open an app and pick its process under **Control**. Start with a blank document and **Preview**. The selection stays bound to that process until you change it. If the app restarts, select it again.

| Mode | What happens |
| --- | --- |
| Practice pad | Type and clear text inside Freefall. No other window or AI service is involved. |
| Preview | See planned steps for the selected app without clicking or typing. |
| Guide | Ask a vision model for instructions and follow them yourself. |
| Background | Allow input to the chosen app. Try “Freefall, type hello” with a text field focused. Some apps ignore background input. |

Wait for a task to finish before speaking the next one. Say **“Freefall, cancel task”** to interrupt a task and keep listening. Stopping cannot undo changes already made. Nearby voices and speaker audio can trigger commands. The app asks once per listening session before working with another app. Drive mode is disabled. The model bridge declines requests requiring a separate action confirmation. Shortcuts with modifier keys may fail in Background.

### Choose an engine

- **Offline commands** handle short instructions such as “scroll down”, “press tab” and “type hello” without a model account.
- **Ollama** and **LM Studio** use local endpoints on ports 11434 and 1234 respectively. Start your server and enter the exact vision model ID.
- **OpenAI** and **OpenRouter** use the corresponding Windows environment variable, `OPENAI_API_KEY` or `OPENROUTER_API_KEY`. Restart the app after setting it. Provider charges may apply.

When you target another process, Freefall can read its visible windows and accessible controls, including in Preview. A selected AI service may receive those images, controls and the task text. The desktop app does not save microphone recordings. Check how your chosen model provider handles requests.

### Compatibility

This unsigned Windows x64 preview uses .NET Framework 4.8, a default microphone and an English Windows desktop speech recognizer. The ZIP includes the native client and Python runtime. If speech is unavailable, check the input device, microphone access for desktop apps and installed speech language components. Typed input still works. Dictation support varies by speech pack.

[Report a problem](https://github.com/AtharvaLakhe/freefall-voice/issues) with your Windows version, mode and a reproducible example. Leave out private screenshots, keys and transcripts.

### Credits

Freefall Voice is an independent Windows edition based on [Freefall by Walid Boulanouar and contributors](https://github.com/walidboulanouar/freefall/tree/4367cb87f6538fa871664f6d35cdc65d4464c33f). This repository contains the relevant upstream source, Windows client changes, a WPF desktop interface, continuous speech support and packaging tools. [MIT license](LICENSE). [Nunito font license](desktop/fonts/OFL.txt).
