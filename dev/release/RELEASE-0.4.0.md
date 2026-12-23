Install from the Steam Workshop, and play mods made for CatCar Lib too.

## New
- **No zip needed.** Subscribe to [SOD Extender](https://steamcommunity.com/sharedfiles/filedetails/?id=3841436986) and paste one line into the Steam launch options. The line is on the Workshop page.
- **Mods made for CatCar Lib work.** You do not need CatCar Lib itself. SOD.Common is included and loads only when a mod needs it.
- **The SOD Extender panel shows these mods too**, with their errors and on/off settings.

## Fixed
- A click in the black log window could freeze the game. The window is now off by default, and a click in it no longer stops the game. To show it, set `Show = true` in section `[Console]` of `BepInEx/config/sod.extender.cfg`.

## Install from the zip
1. Steam → Shadows of Doubt → Manage → Browse local files. Unpack the whole zip there.
2. Start the game. The first start takes 1–2 minutes longer and needs the internet once.
3. Subscribe to the Workshop item. It keeps the extender up to date.

**You have 0.3.0?** You do not need this zip if you are subscribed: the Workshop updates your extender.

Tested on Windows with Shadows of Doubt v42.04 (Steam build 26483926). The Linux script is not tested in the game yet.
