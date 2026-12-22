<div align="center">

<a href="https://atharvalakhe.github.io/Freefall-Windows/"><img src="docs/media/hero.webp" width="100%" alt="Say it. Then let go. A mouse cursor glides down under a parachute and presses a button on a floating web page"></a>

<br><br>

<a href="https://github.com/AtharvaLakhe/Freefall-Windows/releases/latest/download/Freefall-Setup.exe"><img src="docs/media/download.png" width="300" alt="Download for Windows"></a>

[**Website**](https://atharvalakhe.github.io/Freefall-Windows/) &nbsp;&nbsp; [**Watch the film**](https://atharvalakhe.github.io/Freefall-Windows/#film) &nbsp;&nbsp; [**Voice commands**](docs/voice-commands.md) &nbsp;&nbsp; [**Build it yourself**](BUILD.md)

[![Release](https://img.shields.io/github/v/release/AtharvaLakhe/Freefall-Windows?include_prereleases&label=release&color=2C6CB0)](https://github.com/AtharvaLakhe/Freefall-Windows/releases/latest)
[![Checks](https://github.com/AtharvaLakhe/Freefall-Windows/actions/workflows/ci.yml/badge.svg)](https://github.com/AtharvaLakhe/Freefall-Windows/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-2C6CB0)](LICENSE)

</div>

# Freefall for Windows

**A free agent that sees your screen, clicks, types and finishes the job.** Hold **Ctrl + Alt + Space** in any app, say what you want done, and let go. It runs on your own graphics card, so there is no account, no key and no bill.

## See it work

**“Find the cheapest direct flight from Pune to Delhi on Friday 8 January 2027.”** It searched live fares, kept the direct ones and answered in 16 seconds.

<img src="docs/media/run-flight.webp" width="100%" alt="Recording: Freefall opens Google Flights filtered to direct flights, reads the list and reports the cheapest one">

**“Book the best rated Indian place for 4 people at 19:30 under the name Asha Rao.”** It compared ratings, filled in the form and stopped for a yes before the last click.

<img src="docs/media/run-booking.webp" width="100%" alt="Recording: Freefall picks a restaurant, fills in the booking form, shows an approval card and confirms">

<sub>Both are recordings of real runs in our automated test browser, sped up two and three times. The bar and pointer are drawn on top from the run's own log. The restaurant site is a sample we made. The test gave the approval, so the pause on that card was added for reading.</sub>

**More things to try**

```text
Find a hotel in Goa for 10 to 12 January under 4000 rupees
Find a wireless mouse under 700 rupees and add it to my cart
Look up on Wikipedia in which year the Shaniwar Wada was built
Open Calculator and work out 48 times 365
```

## What you get

<img src="docs/media/what-you-get.webp" width="100%" alt="Seven features: a short answer when the job is done, nothing to pay, speech understood over noise in 46 of 48 test commands, a screen that stays on your PC, a mouse that always wins, an adjustable bar, and 20 of 21 test tasks finished">

## Watch the film

<a href="https://atharvalakhe.github.io/Freefall-Windows/#film"><img src="docs/media/film-preview.webp" width="100%" alt="Preview of the Freefall film: a cursor falls, a parachute opens and it glides through apps to finish a booking. Select to watch it with sound"></a>

## Install

<img src="docs/media/home.png" width="100%" alt="The Freefall home window asking: What would you like done?">


1. Download [**Freefall-Setup.exe**](https://github.com/AtharvaLakhe/Freefall-Windows/releases/latest/download/Freefall-Setup.exe) and open it.
2. Click **Install**. It sets up the app, then downloads the free parts and picks up where it left off if your connection drops.
3. Open Freefall, click **Allow** and give it a job.

| | |
| --- | --- |
| **Windows** | 10 or 11, 64-bit |
| **Graphics card** | NVIDIA with 6 GB or more recommended. Without one it works, but slowly. |
| **Download** | Up to 7 GB: Ollama 2.1 GB, agent model 4.1 GB, voice model 0.7 GB |
| **Memory** | 16 GB recommended |

> [!NOTE]
> Windows will warn that the installer is from an unknown publisher, because it is not code signed. Compare it with `SHA256SUMS.txt` on the release page, choose **More info**, then **Run anyway**.

## You stay in charge

<img align="right" src="docs/media/agent-approve.png" width="400" alt="The approval card: Book Saffron Yard for 5 people tonight at 19:30, with Approve and Don't do it buttons">

**It asks before anything final.** Sending, posting, booking, buying, paying and deleting wait for your approval, and so does every PowerShell command. A no lasts for the rest of the task.

**Your hands come first.** Move the mouse and Freefall waits. Type or speak during a task to change it. Press **Esc twice** to stop.

**It reports what it saw.** If an answer contains a number that never appeared on screen, Freefall looks again or tells you it could not confirm it.

**It never types secrets.** For passwords, one-time codes, card numbers and CAPTCHAs it hands the PC to you.

**The microphone starts off.** It switches off again after each task, so voices in the room or a video cannot start one.

**Your screen stays on your PC.** The model and speech recognition run locally, and audio is never written to disk. If you pick a cloud model in Settings, your screen goes to that provider.

## How it works

<img src="docs/media/how.webp" width="100%" alt="A loop: you say it, it looks at a screenshot and the names of the controls, the model picks one step, code checks whether that step needs your approval, then it acts, and looks again until the screen shows it is done">

The model only suggests the next step. Ordinary code decides whether that step is allowed, asks you when it must, and carries it out. That keeps the safety rules out of the model's hands. The agent is in [`desktop/agent.py`](desktop/agent.py), the voice in [`desktop/speech.py`](desktop/speech.py) and the window in [`desktop/Agent.cs`](desktop/Agent.cs).

## How well does it work?

It runs a small model, so expect good results on clear tasks and some misses. These are our own tests, not an independent benchmark, and they are the tasks we built it on. Expect more misses on tasks it has never seen.

| Task, run three times each | Finished, average time |
| --- | --- |
| Fill in and confirm a restaurant booking (sample page) | 3 of 3, 43 s |
| Fill in and confirm a train booking, seven details (sample page) | 3 of 3, 42 s |
| Find a date on Wikipedia | 3 of 3, 32 s |
| Find the cheapest direct flight on Google Flights | 3 of 3, 23 s |
| Search YouTube | 3 of 3, 4 s |
| Find a hotel under a price on Google Hotels | 3 of 3, 47 s |
| Find a mouse under a price and add it to an Amazon cart | 2 of 3, 107 s |
| **Total** | **20 of 21, 43 seconds on average** |

<sub>Tested on 23 December 2026 with version 0.7.1 in an automated browser, on an RTX 5050 laptop with 8 GB. Each result was compared with the live page: the flight had to match the lowest direct fare, the hotel name and price had to appear together, and the mouse had to be in the cart. In the one miss, it went in circles on Amazon's results until the time limit.</sub>

| Voice commands understood in full | Version 0.6.1 | Now |
| --- | --- | --- |
| Quiet room | 29 of 48 | **44 of 48** |
| Fan and keyboard noise | 0 of 48 | **46 of 48** |
| Quiet speaker | 23 of 48 | **46 of 48** |

<sub>48 commands in Indian and American English. The voices were generated by a computer, not recorded from people.</sub>

> [!IMPORTANT]
> **Known limits.** It can misread a page or choose badly, so read the approval card before you agree. Approval depends on button names, and an unlabelled or oddly named button can be missed. We have not tested it on a real payment. Stay at the PC while it works and keep sensitive windows closed.

## Questions

<details>
<summary><b>Is it really free?</b></summary>
<br>

Yes. The app is MIT licensed, and the model and speech recognition are free downloads that run on your PC. You only pay if you choose a paid cloud model yourself.
</details>

<details>
<summary><b>How is it different from a cloud agent?</b></summary>
<br>

A cloud agent runs on a much larger model and will handle harder, longer jobs better. Freefall trades some of that ability for privacy and price: your screen stays on your PC, there are no usage limits, and it uses the browser and apps you already have.
</details>

<details>
<summary><b>Can I use a different model?</b></summary>
<br>

| Engine | Cost | Your screen goes to |
| --- | --- | --- |
| **Free on this PC** (default) | Free | Nowhere |
| LM Studio | Free | Nowhere |
| OpenRouter | Depends on the model | OpenRouter and the model's provider |
| OpenAI | Paid | OpenAI |

If `qwen3.5:9b` is installed in Ollama, Freefall uses it instead of the smaller model. Cloud engines read `OPENROUTER_API_KEY` or `OPENAI_API_KEY` from Windows.
</details>

<details>
<summary><b>How do I move or resize the bar?</b></summary>
<br>

Click the three dots to set transparency, size and width. Drag the dotted handle to move it. Freefall remembers all of it.
</details>

<details>
<summary><b>How does it update?</b></summary>
<br>

Freefall looks for a new release when it starts and shows an **Update** button if there is one. One click downloads it, checks it against the checksum GitHub recorded, and reopens the app with your settings and models in place. You can switch the check off in **Settings**.
</details>

<details>
<summary><b>How do I remove it?</b></summary>
<br>

Open **Settings > Apps** in Windows and uninstall Freefall. Ollama and its models are separate, so remove those there too if you no longer need them.
</details>

## Contribute

Found a task it gets wrong? [Tell us the exact words you used](https://github.com/AtharvaLakhe/Freefall-Windows/issues/new/choose). Those reports help most. To change the code, start with [CONTRIBUTING.md](CONTRIBUTING.md). Report security problems privately, as described in [SECURITY.md](SECURITY.md). Changes are listed in the [changelog](CHANGELOG.md).

## Credits

Freefall for Windows is an independent edition based on [Freefall by Walid Boulanouar and contributors](https://github.com/walidboulanouar/freefall). It uses [Ollama](https://ollama.com), [Qwen 3.5](https://huggingface.co/Qwen/Qwen3.5-4B), [NVIDIA Parakeet](https://huggingface.co/nvidia/parakeet-tdt-0.6b-v2) (CC BY 4.0), [sherpa-onnx](https://github.com/k2-fsa/sherpa-onnx), [Silero VAD](https://github.com/snakers4/silero-vad) and [Hanken Grotesk](https://github.com/marcologous/hanken-grotesk). See [THIRD-PARTY.txt](desktop/THIRD-PARTY.txt). The film uses the real interface on sample pages, with original music and CC0 sounds from [Kenney](https://kenney.nl) and [OpenGameArt](https://opengameart.org).

[MIT license](LICENSE). Not affiliated with OpenAI.
