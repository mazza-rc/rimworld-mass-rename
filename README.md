# Mass Rename

A RimWorld mod: select several colonists and give them all the same nickname at once.

Select two or more colonists and click the **Set nickname** button. Leave the box empty to clear their nicknames.

- Supports RimWorld 1.6 and 1.7
- No Harmony required; safe to add to or remove from existing saves
- Steam Workshop: https://steamcommunity.com/sharedfiles/filedetails/?id=3848536374

## Installing from GitHub

Download or clone this repo into your RimWorld `Mods` folder. The compiled DLL is included, so no build is needed.

## Building

Targets .NET Framework 4.7.2 and references the game's own assemblies (no Harmony). From `Source/`:

```
dotnet build -c Release -p:RimWorldManaged=<RimWorld>/RimWorldLinux_Data/Managed
```

Use `RimWorldWin64_Data/Managed` on Windows or `RimWorldMac.app/Contents/Resources/Data/Managed` on macOS. The DLL is written to `1.6/Assemblies/`, which `loadFolders.xml` loads for both 1.6 and 1.7.

## Forking

Delete `About/PublishedFileId.txt` and change `packageId` in `About/About.xml` before uploading your own version to the Steam Workshop; otherwise the upload will try to update the original item.

## License

MIT, see [LICENSE](LICENSE).
