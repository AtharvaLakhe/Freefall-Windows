# Security

Freefall controls the mouse and keyboard, so a mistake in its guards matters.

## Report privately

Use [Report a vulnerability](https://github.com/AtharvaLakhe/Freefall-Windows/security/advisories/new). Please do not open a public issue. Useful reports include:

- a way to send, buy, pay, delete or run a command without the approval card
- a web page or document that makes Freefall follow its instructions
- Freefall typing into a password field, terminal, password manager or system prompt
- the installer running or keeping something it should not

Only the latest release gets fixes.

## What Freefall does to protect you

- **Approval in code.** Clicks and keys are checked against the real control name just before they happen. A no lasts for the rest of the task.
- **Off limits.** Terminals, password managers, the Run dialog, Registry Editor and Windows security prompts are never controlled.
- **PowerShell.** Every command is shown first. Permanent deletion, shutdown and downloaded scripts are blocked outright.
- **Secrets.** Password fields and card numbers are refused.
- **Local by default.** The model and speech recognition run on the PC. Audio is never written to disk.
- **Updates.** An update must come from this repository's releases and match the SHA-256 GitHub recorded. It only replaces files in a folder that already holds Freefall, and only after you click.
- **Downloads.** The voice model is checked against a fixed SHA-256. Ollama's installer must carry a valid Ollama signature. Ollama checks its own model files.

## Known limits

- Approval relies on button names. An unlabelled, misleading or unusual button can be missed.
- Text on a page can still influence a small model, even though it is told to ignore instructions there.
- Releases are not code signed, so Windows SmartScreen warns about them. Compare the file with `SHA256SUMS.txt` from the release page.
