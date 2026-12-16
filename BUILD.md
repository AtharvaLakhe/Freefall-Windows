# Building Freefall Voice

Use Windows x64 with .NET Framework 4.8, uv, Rust stable for x86_64-pc-windows-gnu, and MinGW-w64 on PATH. The desktop build uses the .NET Framework C# compiler. The portable distribution was built with CPython 3.12.13 and Rust 1.100.1. Start in a short, fresh checkout in PowerShell. Stop if any command fails.

~~~powershell
uv python install 3.12.13
$python = uv python find 3.12.13 --managed-python
uv pip install --python $python --target .\packages --only-binary :all: --require-hashes -r scripts/brain-lock-windows.txt
$env:FREEFALL_PYTHON = $python
$env:PYTHONPATH = "$PWD\src;$PWD\packages"
$env:CARGO_TARGET_DIR = "$PWD\target"
$env:RUSTFLAGS = "--remap-path-prefix=$env:USERPROFILE=/build"
cargo +stable-x86_64-pc-windows-gnu test --manifest-path clients/Cargo.toml --locked --release -p freefall-windows -p freefall-client-core
cargo +stable-x86_64-pc-windows-gnu build --manifest-path clients/Cargo.toml --locked --release -p freefall-windows --bins
& .\desktop\Build.ps1 -Destination .\build -Checks
$cargoPath = if ($env:CARGO_HOME) { $env:CARGO_HOME } else { "$env:USERPROFILE\.cargo" }
& $python desktop/stage.py .\dist (Split-Path $python) .\packages .\target\release $cargoPath
& .\desktop\Build.ps1 -Destination .\dist
Copy-Item desktop\START.txt dist\
& $python desktop/check_bridge.py .\dist .\target\release\freefall-fixture.exe
~~~

Package the entire dist folder together. The staging script includes dependency notices from the Cargo registry, so use a clean dedicated Cargo cache for distribution. It expects an empty output directory and the uv standalone Python layout.

## What the checks cover

The core and Windows suites exercise the protocol, privacy filters, keyboard and mouse planning, process selection and the local Python service. Four gated live desktop tests are omitted from the count of 112. The desktop speech checks require Brave installed, a compatible English voice and an English desktop speech recognizer. The voice test sends synthesized English audio to Windows Speech Recognition in continuous mode. It tests wake phrase filtering, eleven successive commands, grid coordinates, cancellation and the local Brave launch request. The preview build intercepts browser launch before it can open a tab. The preview harness runs the WPF application with generated speech, captures its actual views in media, and checks that text reaches the practice pad and listening stops. The bridge test opens only the bundled Win32 fixture, verifies a preview and checks rejection of a changed process identity.

These tests do not exercise a physical microphone, real browser navigation, desktop clicks, external AI accounts, every speech pack or general compatibility with arbitrary Windows apps. The Windows release is unsigned. The original Freefall packaging scripts and macOS notes are historical upstream material. Use the instructions above for this edition.
