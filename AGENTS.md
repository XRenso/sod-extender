# AGENTS.md

SOD Extender loads C# code mods in Shadows of Doubt (Unity 2021.3, IL2CPP). BepInEx 6.0.0-be.788 is the engine. Plugins target `net6.0`.

## Setup
- The repository root is the game folder. `.gitignore` lets in only our files.
- Windows, Python 3 (`py`), .NET SDK 8 in `%LOCALAPPDATA%/Microsoft/dotnet`.
- Install SOD Extender in the game and start the game once. The first start creates `BepInEx/interop`, and the build needs it.
- `sod.py ref` also needs `ilspycmd` 9.1 in `dev/toolchain/ilspy/`.

## Layout
| Path | What |
|---|---|
| `extender/SodExtender/` | the core: finds, loads and isolates mods; the `SodMod` API; the panel in the Mods menu |
| `extender/SodExtender/Pure/` | rules without game types, covered by offline tests |
| `extender/SodExtender.Loader/` | the small plugin that picks the newest core. Players rarely get a new one: keep it small |
| `extender/launcher/` | the scripts behind the Steam launch option |
| `mods/ExampleMod/` | the example mod |
| `mods/Test*/` | fixtures for the in-game tests, some fail on purpose. Never ship them |
| `dev/SodDevBridge/` | dev-only plugin: runs C# and tests in the game. Never ship it |
| `dev/tests/` | `offline/` runs without the game, `ingame/` runs in it |

## Commands
```
py dev/tools/sod.py build            # compile everything
py dev/tools/sod.py unit             # offline tests, no game
py dev/tools/sod.py test --compile-only
py dev/tools/launcher-check.py       # after a change in extender/launcher
py dev/tools/sod.py deploy           # the game must be closed
py dev/tools/sod.py launch           # start the game with the bridge, muted
py dev/tools/sod.py load "save name"
py dev/tools/sod.py test             # all in-game tests; needs the fixtures and a loaded save
py dev/tools/sod.py exec "return Player.Instance != null;"
py dev/tools/sod.py log --errors
py dev/tools/sod.py kill             # always close the game this way: it restores the screen settings
py dev/tools/sod.py ref TypeName     # names and signatures of a game type
```
Some in-game tests turn a fixture off. Restart the game before you run the full set again.

## Rules
- Do not edit game files, `BepInEx/core`, `BepInEx/interop` or `dotnet/`.
- Do not write to or delete the player's saves. Tests use their own folder.
- Do not break the `SodMod` API: published mods depend on it.
- One mod's failure must not stop the game or the other mods. Catch and log at each entry point.
- Put a risky change behind a config flag that is off by default.
- Keep logic that needs no game types in `Pure/`, with an offline test.

## IL2CPP facts
- The bodies of the wrapper methods are stubs. They show signatures, not game logic. Check behaviour in the running game.
- Use `GetComponent<T>()`, not `as`. `Transform` is not enumerable: use `GetChild(i)`.
- `Player.Instance` exists in the menu too. For gameplay, check `SessionData.Instance.startedGame`.
- When you clone a game button, give it a new `Button.ButtonClickedEvent`. Turning the old listeners off is not enough.
- `onClick.Invoke()` is not a real click. Test UI with `ExecuteEvents` pointer events.

## Pull requests
- One change per pull request. Say what changes for the player or the mod author.
- `build` and `unit` must pass. Say which in-game tests you ran, or that you ran none.
