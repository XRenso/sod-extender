"""Updates the EXISTING Workshop item of the extender. Run it only when the user asks for an upload.

Usage: py dev/tools/workshop/ws_update.py "change note"      (the game must be up: sod.py launch; package-core before)
       py dev/tools/workshop/ws_update.py --check            (compiles the snippet, sends nothing)
It does not touch the visibility: a public page stays public (user's decision, 2026-12-24)."""
import re
import sys
import time
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import sod

ITEM = "3841436986"
TITLE = "SOD Extender"
FOLDER = sod.BUILD / "packages" / "SodExtenderCore"
PREVIEW = sod.ROOT / "dev" / "release" / "art" / "logo.png"
DESCRIPTION = sod.ROOT / "dev" / "release" / "workshop-description.txt"

START = '''var submit = HarmonyLib.AccessTools.Method(typeof(Steamworks.SteamUGC), "SubmitItemUpdate");
var info = HarmonyLib.Harmony.GetPatchInfo(submit);
if (info != null && info.Prefixes.Any(p => p.owner == "dev.sod.bridge.private")) throw new Exception("the Private guard is on in this session: restart the game");
var h = Steamworks.SteamUGC.StartItemUpdate(new Steamworks.AppId_t(986130), new Steamworks.PublishedFileId_t(@ITEM@UL));
if (!Steamworks.SteamUGC.SetItemTitle(h, @"@TITLE@")) throw new Exception("title");
if (!Steamworks.SteamUGC.SetItemDescription(h, @"@DESC@")) throw new Exception("description");
if (!Steamworks.SteamUGC.SetItemContent(h, @"@FOLDER@")) throw new Exception("content");
if (!Steamworks.SteamUGC.SetItemPreview(h, @"@PREVIEW@")) throw new Exception("preview");
var call = Steamworks.SteamUGC.SubmitItemUpdate(h, @"@NOTE@");
return "call=" + call.m_SteamAPICall;'''

STEAM_LOG = sod.STEAM.parent / "logs" / "workshop_log.txt"  # the game consumes the API result, so Steam's own log is the proof


def fill(text: str, **values) -> str:
    for key, value in values.items():
        text = text.replace(f"@{key}@", str(value).replace('"', '""'))
    return text


def main() -> int:
    note = sys.argv[1] if len(sys.argv) > 1 else sod.die("give a change note", 1)
    description = DESCRIPTION.read_text(encoding="utf-8")
    if len(description.encode()) >= 8000 or PREVIEW.stat().st_size >= 1_000_000:
        sod.die("Steam limits: description under 8000 bytes, preview under 1 MB")
    version = sod.core_versions()[0]
    if f'"version": "{version}"' not in (FOLDER / "Core" / "core.json").read_text(encoding="utf-8"):
        sod.die("the package is old: run sod.py package-core")
    start = fill(START, ITEM=ITEM, TITLE=TITLE, DESC=description, FOLDER=FOLDER, PREVIEW=PREVIEW, NOTE=note)
    if note == "--check":
        ok = bool(sod.compile_snippet(start))
        print("snippet compiles" if ok else "COMPILE ERROR")
        return 0 if ok else 1
    seen = STEAM_LOG.stat().st_size
    out = sod.run_snippet(start)
    print(out)
    call = re.search(r"call=(\d+)", out)
    if not call or call.group(1) == "0":
        sod.die("the update did not start")
    for _ in range(150):
        time.sleep(2)
        with STEAM_LOG.open("rb") as f:
            f.seek(seen if STEAM_LOG.stat().st_size >= seen else 0)  # Steam can start a new log file
            new = f.read().decode("utf-8", "replace")
        done = re.search(rf"Upload finished for workshop item {ITEM} : (.+)", new)
        if done:
            print(new.strip())
            return 0 if done.group(1).strip() == "OK" else 1
    print("no result in 5 min: look at the item page. Do not start a second update")
    return 1


if __name__ == "__main__":
    sys.exit(main())
