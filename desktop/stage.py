"""Stage the runtime from the locked packages and native client in a clean folder."""
from pathlib import Path
import shutil, sys
root=Path(__file__).resolve().parents[1]
out, runtime, deps, target, cargo = [Path(p).resolve() for p in sys.argv[1:]]
rt=out/'runtime'
rt.mkdir(parents=True,exist_ok=True)
skip=shutil.ignore_patterns('__pycache__','*.pyc','site-packages','.git','*.pdb','__editable__*')
for name in ('DLLs','Lib'):
    shutil.copytree(runtime/name,rt/name,ignore=skip)
for name in ('python.exe','python312.dll','python3.dll','vcruntime140.dll','vcruntime140_1.dll','LICENSE.txt'):
    shutil.copy2(runtime/name,rt/name)
def packages(folder,names):
    excluded=skip(folder,names)
    if Path(folder)==deps:
        excluded.update({'bin','.lock'})
    return excluded
dest=rt/'Lib/site-packages'
shutil.copytree(deps,dest,ignore=packages)
shutil.copytree(root/'src/freefall',dest/'freefall',ignore=skip)
shutil.copy2(root/'LICENSE',out/'LICENSE.txt')
shutil.copy2(target/'freefall-windows.exe',rt/'freefall-windows.exe')
notices=rt/'Rust-licenses'
for folder in (cargo/'registry/src').glob('*/*'):
    for f in folder.iterdir():
        if f.is_file() and f.name.upper().startswith(('LICENSE','COPYING','NOTICE')):
            (notices/folder.name).mkdir(parents=True,exist_ok=True)
            shutil.copy2(f,notices/folder.name/f.name)
if not notices.exists():
    raise RuntimeError("Cargo license files missing")
