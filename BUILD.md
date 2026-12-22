# Building Freefall

## The app, for everyday changes

You need Windows x64 and Python 3.12. The app compiles with the C# compiler that ships with Windows, so there is nothing else to install.

```powershell
& .\desktop\Build.ps1 -Destination .\dist
```

This writes `Freefall.exe` and copies the Python files into `dist\runtime`. To run it, `dist\runtime` also needs Python and its packages. The quickest way is to unpack the [latest portable ZIP](https://github.com/AtharvaLakhe/Freefall-Windows/releases/latest) into `dist` once and build over it.

## Checks

```powershell
python -X utf8 desktop\check_agent.py .\dist     # safety rules, sends no input
python -X utf8 desktop\check_speech.py            # speech rules, needs no model
& .\desktop\Build.ps1 -Destination .\dist -Checks # windows and voice, with generated speech
```

`check_agent.py --live` books a table on a bundled sample page with the real mouse and the local model, in a throwaway Edge profile. `--decline` checks that a refused booking stays unbooked and is not asked for twice. Leave the mouse alone while it runs.

`-Checks` needs Brave, an English Windows voice and the voice model. It never opens a browser and never listens to your microphone.

| Setting | Effect |
| --- | --- |
| `FREEFALL_TRACE=1` | Print every model reply |
| `FREEFALL_THINK=0`, `auto` or `1` | Reasoning never, only when stuck, or on every step (default) |
| `FREEFALL_SIDE=1120` | Longest side of the screenshot the local model gets |

## A full release from source

This also needs [uv](https://docs.astral.sh/uv/), Rust stable for `x86_64-pc-windows-gnu` and MinGW-w64. Use a short, clean checkout and stop if a command fails.

```powershell
uv python install 3.12.13
$python = uv python find 3.12.13 --managed-python
uv pip install --python $python --target .\packages --only-binary :all: --require-hashes -r scripts/brain-lock-windows.txt
$env:CARGO_TARGET_DIR = "$PWD\target"
$env:RUSTFLAGS = "--remap-path-prefix=$env:USERPROFILE=/build"
cargo +stable-x86_64-pc-windows-gnu test --manifest-path clients/Cargo.toml --locked --release -p freefall-windows -p freefall-client-core
cargo +stable-x86_64-pc-windows-gnu build --manifest-path clients/Cargo.toml --locked --release -p freefall-windows --bins
$cargo = if ($env:CARGO_HOME) { $env:CARGO_HOME } else { "$env:USERPROFILE\.cargo" }
& $python desktop/stage.py .\app (Split-Path $python) .\packages .\target\release $cargo
& .\desktop\Build.ps1 -Destination .\app
Copy-Item desktop\START.txt, desktop\THIRD-PARTY.txt .\app
& .\desktop\Release.ps1 -App .\app -Out .\out -Version 0.7.1
```

`Release.ps1` writes the portable ZIP, the installer and `SHA256SUMS.txt`. It then unpacks the installer's copy and starts it, so a missing file stops the build.

The Rust client is used by the Adaptive and single-app modes only. The agent does not need it.
