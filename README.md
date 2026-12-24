<p align="center">
  <img src="dev/release/art/banner.png" alt="SOD Extender: code mods for Shadows of Doubt" width="100%">
</p>

<p align="center">
  <a href="https://steamcommunity.com/sharedfiles/filedetails/?id=3841436986"><img src="https://img.shields.io/badge/Steam_Workshop-subscribe-C8281C?style=flat-square&labelColor=17150F" alt="Steam Workshop"></a>
  <a href="../../releases/latest"><img src="https://img.shields.io/github/v/release/XRenso/sod-extender?style=flat-square&label=release&labelColor=17150F&color=D79A1E" alt="Latest release"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/licence-MIT%20%2B%20credit-E9E1CF?style=flat-square&labelColor=17150F" alt="Licence: MIT with a visible credit"></a>
</p>

SOD Extender loads code mods for **Shadows of Doubt** from the Steam Workshop. Set it up once. After that every code mod is a normal Workshop subscription, and you turn it on and off in the game's own Mods menu. You never install BepInEx by hand.

## Install

**From the Workshop (Windows)**

1. Subscribe to [SOD Extender](https://steamcommunity.com/sharedfiles/filedetails/?id=3841436986) and wait for the download.
2. In Steam, open Shadows of Doubt → Properties → General → Launch Options and paste:
   ```
   "C:\Windows\System32\cmd.exe" /d /s /c ""..\..\workshop\content\986130\3841436986\SodExtender-Steam.cmd" %command%"
   ```
3. Start the game from Steam. The first start takes 1–2 minutes longer and needs the internet once.

**Linux / Steam Deck (Proton), not tested yet**

Use this launch option instead:
```
bash "../../workshop/content/986130/3841436986/SodExtender-Steam.sh" %command%
```

**From the zip**

Download `SodExtender-<version>.zip` from [Releases](../../releases/latest) and unpack it next to `Shadows of Doubt.exe`. Subscribe to the Workshop item too, and the extender updates itself.

To check the install, open Mods in the main menu. The **SOD Extender** button shows which mods loaded, which failed and why. The cog next to a mod opens its settings. The switch turns a mod on or off, and **Load order** sets which mod loads first. Both apply after a restart.

## Which mods work

| Mod | Works | What you get |
|---|---|---|
| Made for SOD Extender (`Code/`) | yes | game events, settings, data in saves, failure isolation |
| Made for CatCar Lib (`plugins/`) | yes, without CatCar Lib | loads as an ordinary BepInEx plugin; SOD.Common is included |

Code mods are programs. They run with your user rights. SOD Extender stops ordinary mod code from changing files outside the game's folders and from starting programs. This limits damage, it is not a sandbox: a mod can still read files and use the network, and a harmful mod can go around the block. Install only mods you trust.

## Make a mod

A code mod is a normal game mod folder with `ModSettings.txt` and a `Code/` folder. `Code/` holds one DLL with a `SodMod` class, and the libraries it needs:

```csharp
public class Mod : SodMod
{
    public override void OnLoad() => Log.LogInfo("hello");
    public override void OnGameStarted(bool isNewGame) { /* gameplay ready */ }
}
```

The extender applies the mod's `[HarmonyPatch]` classes, then calls `OnLoad`.

- **Events:** `OnGameStarted`, `OnMainMenu`, `OnHourChanged`, `OnDayChanged`, `OnPauseChanged`
- **Settings:** `Config`, `Setting()`. The player changes them in the SOD Extender window: on/off, numbers, enums and keys
- **Data in saves:** `SaveData`
- **Failure isolation:** a mod that keeps throwing is turned off, the other mods keep working
- **Conflicts:** the panel lists methods patched by more than one mod

Create a mod with `py dev/tools/sod.py new-mod Name`, or start from [`mods/ExampleMod`](mods/ExampleMod). Add the Workshop item to your mod's Required Items.

An existing BepInEx plugin works without changes: put its DLLs in `plugins/` and add a `workshop-loader.json` ([example](mods/TestPluginMod)). It gets no `SodMod` API and no failure isolation at run time.

## Work on the extender

The repository lives inside the Steam game folder, and `.gitignore` lets in only our files. A build needs the game with BepInEx 6.0.0-be.788.

| Path | What |
|---|---|
| `extender/SodExtender/` | the core: finds, loads and isolates mods; the mod API |
| `extender/SodExtender.Loader/` | the small BepInEx plugin that picks the newest core |
| `extender/launcher/` | the scripts behind the Steam launch option |
| `mods/` | the example mod and `Test*` fixtures |
| `dev/tools/sod.py` | the CLI: build, launch, test, package, release |
| `dev/tests/` | offline and in-game tests |

Pull requests are welcome. [`AGENTS.md`](AGENTS.md) has the commands, the rules and the IL2CPP facts, for people and for AI tools.

Tested on Windows with Shadows of Doubt v42.04 (Steam build 26483926).

## Licence

MIT with one more condition, see [LICENSE](LICENSE). If you ship our code in your own project, name SOD Extender by XRenso and link this repository on your download page. Mods that only use the `SodMod` API do not need this. Versions 0.4.1 and earlier are plain MIT.

The packages include BepInEx, the .NET runtime and SOD.Common under their own licences: see [THIRD-PARTY-NOTICES](dev/release/THIRD-PARTY-NOTICES.txt). Not affiliated with ColePowered Games.
