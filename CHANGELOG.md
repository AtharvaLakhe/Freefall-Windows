# Changelog

## 0.7.1

### Fixed
- **Flight searches keep "direct".** The model sometimes dropped the word from its search, so the page listed flights with stops too. Freefall now takes it from what you asked.
- **Cheapest really means cheapest.** Freefall sorts every flight on the page itself, so it no longer depends on a results tab that often fails to load. If Google advertises a lower fare that is not listed, it tells you.

### Changed
- Test results are compared with the live page, not only with the agent's own words.
- New website and README with recordings of real runs.

## 0.7.0

### Added
- **Agent.** Give Freefall a job in plain words and it works across your apps and browser until it is done.
- **Free and local by default.** Runs Qwen 3.5 through Ollama on your PC. No account or key.
- **Answers you can trust.** Numbers that never appeared on screen are not reported as results.
- **Approval card.** Sending, booking, buying, paying, deleting and PowerShell commands wait for you. A no lasts for the rest of the task.
- **Floating bar.** Opens with Ctrl + Alt + Space. Transparency, size, width and position are adjustable and remembered.
- **Hold to talk.** Hold Ctrl + Alt + Space, speak and let go. Your words appear before they run, and you can correct or cancel them.
- **Updates.** Freefall offers new releases and installs them with one click.
- **Installer.** One file sets up the app, Ollama and both models, and resumes broken downloads.
- New home window, logo and icon.

### Changed
- **New speech engine.** Voice detection now works with background noise, a pause no longer cuts a sentence in two, and it keeps up when the PC is busy.
- The microphone switches off after each task.
- Safety checks run on every push.

### Removed
- Spoken replies. Freefall answers on screen only.
- The Whisper speech worker and its C++ build.
- Codex is no longer the default. It remains an optional engine for Adaptive mode.

## 0.6.1 and earlier

See the [release notes](https://github.com/AtharvaLakhe/Freefall-Windows/releases).
