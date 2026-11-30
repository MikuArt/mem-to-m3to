# MEM → M3TO Converter (Mass Effect Legendary Edition)

Converts **.mem** texture mods (MassEffectModder) into **M3TO** mods (ME3Tweaks Mod Manager Texture Override) for Mass Effect 1, 2 and 3 Legendary Edition.

![Screenshot](docs/capture.png)

## Download

Get the `.zip` of the latest version from the **Releases** tab, extract it anywhere and run `MemToM3TO.exe`. Nothing else to install.

## Usage

The interface is available in English, French, German, Spanish, Italian, Polish and Russian. It follows the Windows language on first launch; the selector at the top right changes it, and the choice is remembered.

1. Choose the game (LE1, LE2 or LE3). It is preselected from the first .mem you add.
2. Add one or more `.mem` files, or `.zip` / `.7z` archives containing them (button or drag and drop). The `.mem` files of an archive are extracted to a temporary folder that is deleted when the app closes. Order matters: when files conflict, the last one wins, like a MEM install.
3. Set the **Mass Effect Legendary Edition** install folder (detected automatically when possible). The game must be installed: the original textures are read from it.
4. The mod name is taken from the first file added (the archive or the .mem); you can change it, and your name is then kept. Choose the output folder, then click **Convert to M3TO**.
5. Optional, **Advanced**: set the DLC mount priority (load order) and the TLK string ID of the DLC name. Leave them empty to use automatic values, derived from the mod name, so converting the same mod again gives the same values.

## Output

```
<Mod name>\
  moddesc.ini                      (cmmver 9.2)
  DLC_MOD_<Name>\
    CookedPCConsole\
      TextureOverride-<Name>.m3to  (JSON manifest)
      TO_<Name>_01.pcc ...         (packages holding the textures)
      Mount.dlc / TLK / Coalesced  (minimal DLC files)
```

When "Create a .7z" is checked (default), the mod is also packed as `<Mod name>.7z` next to the folder. To install it, drop that .7z (or the folder) into **ME3Tweaks Mod Manager 9.2 or later**. Mod Manager compiles the textures at install time.

## How it works

- A .mem file identifies each texture by its CRC. MassEffectModder's vanilla texture map (`mele1/2/3map.bin`) gives the game packages and exports that contain that texture.
- Each original texture is copied into a `TO_*.pcc` package under its in-memory path, then its data is replaced with the one from the .mem. The `.m3to` manifest lists those paths.
- Textures that are not in the vanilla game belong to other mods (dependent mods): they are searched for in the DLC mods installed in the game (official DLC excluded) by computing each texture's CRC the way MassEffectModder does. The target mods must therefore be installed before converting. Textures that still cannot be found, and movie textures (Bink), are skipped and listed in the log.
- BC7/BC5 textures (DX10 DDS header) and cubemap faces are supported.

## Building

Requires the .NET 10 SDK. LegendaryExplorerCore is included as a Git submodule:

```bash
git clone --recurse-submodules https://github.com/MikuArt/mem-to-m3to.git
```

```bash
dotnet publish MemToM3TO -c Release -o App
```

Self-contained build (no .NET runtime needed), the one used for releases:

```bash
dotnet publish MemToM3TO -c Release --self-contained true -o publish/MemToM3TO
```

## License

GPL-3.0 (see `LICENSE`), like LegendaryExplorerCore and ME3TweaksCore, whose code and files this project reuses.

## Credits

- [LegendaryExplorerCore](https://github.com/ME3Tweaks/LegendaryExplorer) (in `external/`) for reading and writing packages.
- Texture maps and .mem format: [MassEffectModder](https://github.com/MassEffectModder/MassEffectModder) (GPL v2 or later, see `MemToM3TO/Resources/MassEffectModder-COPYING.txt`).
- M3TO format and Starter Kit template files: [ME3TweaksCore](https://github.com/ME3Tweaks/ME3TweaksCore).
- .zip / .7z support: [7-Zip](https://www.7-zip.org/) by Igor Pavlov (GNU LGPL), through [SevenZipSharp](https://github.com/squid-box/SevenZipSharp).
