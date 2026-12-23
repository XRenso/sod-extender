SOD Extender - code mods for Shadows of Doubt
=============================================

INSTALL FROM THE STEAM WORKSHOP (recommended)
Subscribe to https://steamcommunity.com/sharedfiles/filedetails/?id=3841436986
and paste the line from that page into the Steam launch options of the game. Nothing to unpack.

INSTALL FROM THE ZIP
1. Steam > Shadows of Doubt > right click > Manage > Browse local files.
2. Unpack this whole archive into that folder (next to "Shadows of Doubt.exe").
3. Start the game from Steam.
4. Subscribe to the Workshop item above. It keeps the extender up to date without a new zip.
   Without it the extender still works, with the version from this zip.

The FIRST start takes 1-2 minutes longer and needs the internet once: BepInEx downloads Unity
libraries and builds wrappers for this game version. This repeats once after each game update.

MODS
Subscribe to code mods on the Steam Workshop: mods made for SOD Extender and mods made for
CatCar Lib. Turn them on in the game's Mods menu. The "SOD Extender" button on the Mods screen
shows which mods loaded and which failed. A change to a CatCar Lib mod works from the next start.

SAFETY
Code mods run with no sandbox and with your user rights, like any program. Install only mods
you trust.

USE ONLY THE INSTALLED VERSION, NOT THE WORKSHOP ONE
In BepInEx/config/sod.extender.cfg set   UseWorkshop = false   (section [Core]).

TURN OFF FOR ONE SESSION
In the game folder, open doorstop_config.ini and set   enabled = false

LOG WINDOW
The black BepInEx window is off. To see it, set   Show = true   in section [Console] of
BepInEx/config/sod.extender.cfg. It opens from the next start.

UNINSTALL
Clear the Steam launch option if you set one. Delete from the game folder: winhttp.dll,
doorstop_config.ini, .doorstop_version, the folders BepInEx and dotnet, and this README.
Then in Steam: Properties > Installed Files > Verify integrity. Your saves are not touched.
Mod settings are in BepInEx/config/SodMods; mod save data are *.sodmods files next to your saves.

PROBLEMS
Logs: BepInEx/LogOutput.log (game folder) and the extender report:
%USERPROFILE%/AppData/LocalLow/ColePowered Games/Shadows of Doubt/SodExtender/report.txt
