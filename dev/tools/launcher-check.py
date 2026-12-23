"""Checks the Steam launch scripts on a fake Steam library in a temp folder. The real game folder is not touched.
Usage: py dev/tools/launcher-check.py   (first: sod.py package-core)"""
import os
import shutil
import subprocess
import sys
import tempfile
import time
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
ITEM = ROOT / "dev" / "build" / "packages" / "SodExtenderCore"
CSC = Path(os.environ["SystemRoot"]) / "Microsoft.NET" / "Framework64" / "v4.0.30319" / "csc.exe"
BASH = Path(r"C:\Program Files\Git\bin\bash.exe")
FAKE = 'using System.IO; class P { static void Main(string[] a) { File.WriteAllText("ran.tmp", Directory.GetCurrentDirectory() + "|" + string.Join("|", a)); File.Move("ran.tmp", "ran.txt"); } }'
MARK = "sodextender-engine.txt"
OURS = "BepInEx/plugins/SodExtender"


class Lib:
    def __init__(self, base: Path, name: str, exe: Path, kind: str, runtime: bool = True):
        self.kind = kind
        self.game = base / name / "Steam (x86)" / "steamapps" / "common" / "Shadows of Doubt"
        item = base / name / "Steam (x86)" / "steamapps" / "workshop" / "content" / "986130" / "1"
        self.game.mkdir(parents=True)
        shutil.copytree(ITEM, item, ignore=None if runtime else shutil.ignore_patterns("Runtime"))
        self.item = item
        shutil.copy2(exe, self.game / "Shadows of Doubt.exe")

    def start(self, *args):
        (self.game / "ran.txt").unlink(missing_ok=True)
        exe = str(self.game / "Shadows of Doubt.exe")
        tail = " ".join(args)
        if self.kind == "cmd":  # the exact launch option, as Steam expands it
            line = rf'C:\Windows\System32\cmd.exe /d /s /c ""..\..\workshop\content\986130\1\SodExtender-Steam.cmd" "{exe}" {tail}"'
            subprocess.run(line, cwd=self.game, timeout=60, capture_output=True)
        else:
            subprocess.run([str(BASH), "../../workshop/content/986130/1/SodExtender-Steam.sh", exe.replace("\\", "/"), *args],
                           cwd=self.game, timeout=100, capture_output=True)
        for _ in range(100):
            if (self.game / "ran.txt").exists():
                return (self.game / "ran.txt").read_text()
            time.sleep(0.1)
        return "the game did not start"


class Results(list):
    def __init__(self, kind):
        super().__init__()
        self.kind = kind

    def __call__(self, cond, text):
        self.append((bool(cond), f"{self.kind}: {text}"))


def case_own(kind, base, exe, ok):
    a = Lib(base, kind + "-fresh", exe, kind)
    ran = a.start("-novid", "--x=1")
    ok(ran == f"{a.game}|-novid|--x=1", f"clean install starts the game with its arguments [{ran[-40:]}]")
    want = {p.relative_to(a.item / "Runtime") for p in (a.item / "Runtime").rglob("*") if p.is_file()} - {Path(MARK)}
    ok(all((a.game / p).exists() and (a.game / p).stat().st_size == (a.item / "Runtime" / p).stat().st_size for p in want), f"all {len(want)} files copied")
    ok((a.game / OURS / MARK).exists() and not (a.game / MARK).exists(), "marker in our folder only")

    loader = a.game / OURS / "SodExtender.Loader.dll"
    loader.write_bytes(b"changed")
    a.start()
    ok(loader.read_bytes() == b"changed", "second start copies nothing")
    (a.game / "doorstop_config.ini").write_text("enabled = false")
    ok("Enabled = false" in (a.game / "BepInEx/config/BepInEx.cfg").read_text(), "the log window is off after a clean install")
    (a.game / "BepInEx/config/BepInEx.cfg").write_bytes(b"[mine]\r\n\r\n")
    (a.game / "BepInEx" / "config" / "mine.cfg").write_text("x")
    (a.item / "Runtime" / MARK).write_text("new")
    a.start()
    ok(loader.stat().st_size > 100, "a new runtime is installed")
    ok((a.game / "doorstop_config.ini").read_text() == "enabled = false", "the player's doorstop_config.ini is kept")
    ok((a.game / "BepInEx/config/BepInEx.cfg").read_bytes() == b"[mine]\r\n\r\n", "the player's BepInEx.cfg is kept")
    ok((a.game / "BepInEx" / "config" / "mine.cfg").exists(), "the player's settings are kept")
    (a.game / "winhttp.dll").unlink()
    a.start()
    ok((a.game / "winhttp.dll").exists(), "a missing winhttp.dll is restored")


def case_foreign(kind, base, exe, ok):
    f = Lib(base, kind + "-foreign", exe, kind)
    (f.game / "BepInEx" / "core").mkdir(parents=True)
    (f.game / "dotnet").mkdir()
    for name in ("BepInEx/core/BepInEx.Core.dll", "winhttp.dll", "dotnet/coreclr.dll"):
        (f.game / name).write_text("foreign")
    f.start()
    ok((f.game / "BepInEx/core/BepInEx.Core.dll").read_text() == "foreign" and (f.game / "winhttp.dll").read_text() == "foreign", "another BepInEx is not changed")
    ok((f.game / OURS / "SodExtender.Loader.dll").exists() and (f.game / OURS / "core/SodExtender.dll").exists(), "our plugin is added to it")


def case_incomplete(kind, base, exe, ok):
    n = Lib(base, kind + "-broken", exe, kind, runtime=False)
    ok(str(n.game) in n.start("-a"), "the game still starts when the item is incomplete")


def main():
    if not ITEM.exists():
        sys.exit("run first: py dev/tools/sod.py package-core")
    base = Path(tempfile.mkdtemp(prefix="sod-launcher-"))
    try:
        (base / "fake.cs").write_text(FAKE)
        subprocess.run([str(CSC), "/nologo", f"/out:{base / 'fake.exe'}", str(base / "fake.cs")], check=True, capture_output=True)
        with ThreadPoolExecutor(4) as pool:
            def run(job):
                case, kind = job
                ok = Results(kind)
                case(kind, base, base / "fake.exe", ok)
                return ok
            jobs = [(c, k) for k in ("cmd", "sh") for c in (case_own, case_foreign, case_incomplete)]
            results = [r for part in pool.map(run, jobs) for r in part]
    finally:
        shutil.rmtree(base, ignore_errors=True)
    for good, text in results:
        print("PASS" if good else "FAIL", text)
    print(f"{sum(g for g, _ in results)}/{len(results)} passed")
    return 0 if all(g for g, _ in results) else 1


sys.exit(main())
