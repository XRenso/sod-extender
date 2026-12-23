"""Updates the EXISTING Workshop item of the extender. Run it only when the user asks for an upload.

Usage: py dev/tools/workshop/ws_update.py "change note"      (the game must be up: sod.py launch; package-core before)
       py dev/tools/workshop/ws_update.py --check            (compiles the snippets, sends nothing)
The Private guard of the dev bridge sets the item to Private in the same update; the user makes it public on Steam."""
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

START = '''ForcePrivateWorkshopUploads();
var h = Steamworks.SteamUGC.StartItemUpdate(new Steamworks.AppId_t(986130), new Steamworks.PublishedFileId_t(@ITEM@UL));
if (!Steamworks.SteamUGC.SetItemTitle(h, @"@TITLE@")) throw new Exception("title");
if (!Steamworks.SteamUGC.SetItemDescription(h, @"@DESC@")) throw new Exception("description");
if (!Steamworks.SteamUGC.SetItemContent(h, @"@FOLDER@")) throw new Exception("content");
if (!Steamworks.SteamUGC.SetItemPreview(h, @"@PREVIEW@")) throw new Exception("preview");
var before = PrivateUploads;
var call = Steamworks.SteamUGC.SubmitItemUpdate(h, @"@NOTE@");
return "call=" + call.m_SteamAPICall + " guard=" + (PrivateUploads - before);'''

POLL = '''var call = new Steamworks.SteamAPICall_t(@CALL@UL);
bool failed;
if (!Steamworks.SteamUtils.IsAPICallCompleted(call, out failed)) return "running";
var p = System.Runtime.InteropServices.Marshal.AllocHGlobal(64);
var got = Steamworks.SteamUtils.GetAPICallResult(call, p, @SIZE@, 3404, out failed);
var result = System.Runtime.InteropServices.Marshal.ReadInt32(p);
var legal = System.Runtime.InteropServices.Marshal.ReadByte(p, 4);
System.Runtime.InteropServices.Marshal.FreeHGlobal(p);
return "done got=" + got + " failed=" + failed + " result=" + result + " needsLegalAgreement=" + legal;'''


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
    poll = fill(POLL, SIZE=16)
    if note == "--check":
        ok = all(sod.compile_snippet(s) for s in (start, poll.replace("@CALL@", "1")))
        print("snippets compile" if ok else "COMPILE ERROR")
        return 0 if ok else 1
    out = sod.run_snippet(start)
    print(out)
    call = re.search(r"call=(\d+) guard=1", out)
    if not call or call.group(1) == "0":
        sod.die("the update did not start or the Private guard did not run")
    for _ in range(100):
        time.sleep(3)
        state = sod.run_snippet(poll.replace("@CALL@", call.group(1)))
        if state != "running":
            print(state, "(result 1 = OK)")
            return 0 if "result=1 " in state else 1
    print("no result in 5 min: look at the item page. Do not start a second update")
    return 1


if __name__ == "__main__":
    sys.exit(main())
