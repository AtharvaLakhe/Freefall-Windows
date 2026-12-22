# Contributing

Bug reports, fixes and tested ideas are welcome.

## Report a problem

[Open an issue](https://github.com/AtharvaLakhe/Freefall-Windows/issues/new/choose) with your Windows version, graphics card, what you asked for and what happened. Remove private screenshots, names and keys first. For anything that lets Freefall act without approval, follow [SECURITY.md](SECURITY.md) instead.

## Change the code

1. Follow [BUILD.md](BUILD.md) to set up.
2. Keep the change small and match the style of the file you are in.
3. Run the checks before you open a pull request:

```powershell
& .\desktop\Build.ps1 -Destination .\dist
python -X utf8 desktop\check_agent.py .\dist
python -X utf8 desktop\check_speech.py
```

| Part | File |
| --- | --- |
| What the agent sees, does and refuses | `desktop/agent.py` |
| Speech recognition | `desktop/speech.py` |
| Floating bar | `desktop/Agent.cs`, `desktop/AgentBar.xaml` |
| Home window | `desktop/Freefall.cs`, `desktop/Main.xaml` |
| Installer | `desktop/Setup.cs`, `desktop/Setup.xaml` |
| Updates | `desktop/Update.cs` |

## Rules that do not bend

- Sending, posting, booking, buying, paying and deleting wait for the user. This is enforced in code, never only in the prompt.
- Passwords, one-time codes and card numbers are never typed.
- The default setup stays free, needs no account and keeps the screen on the PC.
- If you change how the agent decides, say how you measured it. One good run proves little with a small model, so repeat it.
