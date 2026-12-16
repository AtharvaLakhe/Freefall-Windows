<div align="center">

# Freefall Voice

**Give a Windows app a voice command. Keep your hands where they are.**

[**Download for Windows x64**](https://github.com/AtharvaLakhe/freefall-voice/releases/download/v0.3.0/Freefall-Voice-0.3.0-win-x64.zip) · [Release notes and checksum](https://github.com/AtharvaLakhe/freefall-voice/releases/tag/v0.3.0) · [Build from source](BUILD.md)

<img src="media/preview.gif" width="730" alt="The Freefall Voice Windows app starts listening, types hello world into its practice pad, and turns off the microphone."/>

Actual Windows interface captured during a test with synthesized speech. [Full-size screenshot](media/practice.png)

</div>

### Try it in a minute

1. Extract the full ZIP and open **Freefall Voice.exe**. Leave the **Practice pad** selected.
2. Click **Start listening** once, or press **F8** with Freefall in focus.
3. Say **“Freefall, type hello”**, pause, then say **“Freefall, new line”**. Try **“Freefall, type good morning”** next.
4. Say **“Freefall, stop listening”** or press **Esc** in the Freefall window.

The mic starts off. The session keeps listening between commands, including when another app has focus. Start every request with *Freefall*. Windows recognizes English speech on the device. You can also type commands and press Enter.

### Work in another app

Stop listening, open an app and pick its process under **Control**. Start with a blank document and **Preview**. The selection stays bound to that process until you change it. If the app restarts, select it again.

| Mode | What happens |
| --- | --- |
| Practice pad | Type and clear text inside Freefall. No other window or AI service is involved. |
| Preview | See planned steps for the selected app without clicking or typing. |
| Guide | Ask a vision model for instructions and follow them yourself. |
| Background | Allow input to the chosen app. Try “Freefall, type hello” with a text field focused. Some apps ignore background input. |

Wait for a task to finish before speaking the next one. Say **“Freefall, cancel task”** to interrupt a task and keep listening. Stopping cannot undo changes already made. Nearby voices and speaker audio can trigger commands. The app asks once per listening session before working with another app. Drive mode is disabled, and requests requiring a separate action confirmation are declined. Shortcuts with modifier keys may fail in Background.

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
