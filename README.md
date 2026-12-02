# MEM → M3TO Converter (Mass Effect Legendary Edition)

Converts **.mem** texture mods (MassEffectModder) into **M3TO** mods (ME3Tweaks Mod Manager Texture Override) for Mass Effect 1, 2 and 3 Legendary Edition.

![Screenshot](docs/capture.png)

## Download

Get the `.zip` of the latest version from the **Releases** tab, extract it anywhere and run `MemToM3TO.exe`. Nothing else to install.

## Usage

The interface is available in English, French, German, Spanish, Italian, Polish and Russian. It follows the Windows language on first launch; the selector at the top right changes it, and the choice is remembered. The **🔄** button next to it checks GitHub for a newer version.

1. Choose the game (LE1, LE2 or LE3). It is preselected from the first .mem you add.
2. Add one or more `.mem` files, or `.zip` / `.7z` archives containing them (button or drag and drop). The `.mem` files of an archive are extracted to a temporary folder that is deleted when the app closes. Order matters: when files conflict, the last one wins, like a MEM install.
3. Check the **Mass Effect Legendary Edition** install folder under the **⚙** button at the top right (detected automatically when possible). The game must be installed: the original textures are read from it.
4. The mod name is taken from the first file added (the archive or the .mem); you can change it, and your name is then kept. Choose the output folder (also under **⚙**), then click **Convert to M3TO**.
5. Optional, **Mod info** card: set the DLC mount priority (load order) and the TLK string ID of the DLC name. Leave them empty to use automatic values, derived from the mod name, so converting the same mod again gives the same values. You can also give the original mod's web page (shown as the mod's website in Mod Manager) and a description, shown above the list of converted files. The **original mod author** is shown as the Mod Developer in Mod Manager (empty: "MEM to M3TO Converter"). When the source URL is a Nexus mod page, an empty author and description are filled with the mod's author and summary from Nexus (the **↻ Nexus** button fetches it again). The main image of the Nexus page also becomes the **banner** shown above the description in Mod Manager; you can replace it by clicking the banner, or by dropping or pasting an image. Mod Manager only shows banners in a 580x47 shape, so the image is scaled and cropped around its center. This uses the public Nexus API: no account or API key is needed.
6. Optional, **install options**: select files in the list and click **Option…** to let the user choose them in Mod Manager at install time. Options in the same group are mutually exclusive (the first one is checked by default); an option without a group is a checkbox. Several files with the same option name form one option. Files without an option are the base, always installed; an option overrides the base where they touch the same texture. Each option is converted separately into `Options\NN_<name>\` (its own `TO_` packages, `.tfc` and `.m3to`), so the mod grows with each option. Each option can have an image, shown under it in Mod Manager: pick a file, or one of the images of the Nexus page given as source URL (main image and images of the description), or drop / paste (Ctrl+V) an image from your browser, for example from the Nexus images tab, which the Nexus API does not expose. Images are resized to 800 px wide at most and stored in `M3Images\`. Each file can also have **required mods**, picked in the same window: search them by name in the ME3Tweaks database of known mods, type a `DLC_...` folder name, or click **From Nexus** to add the requirements listed on the Nexus page that have a DLC folder for the selected game. On an option, they make it automatic: Mod Manager checks it when all those mods are installed and greys it out otherwise, which suits compatibility patches. On a base file (no option name), they are required by the whole mod: Mod Manager refuses to install it if one is missing. Both are listed in the mod description.

## Output

```
<Mod name>\
  moddesc.ini                      (cmmver 9.2)
  DLC_MOD_<Name>\
    CookedPCConsole\
      TextureOverride-<Name>.m3to  (JSON manifest)
      TO_<Name>_01.pcc ...         (texture packages, about 20 MB each)
      Textures_DLC_MOD_<Name>.tfc  (texture file cache holding the large mips)
      Mount.dlc / TLK / Coalesced  (minimal DLC files)
```

When "Create a .7z" is checked (default), the mod is also packed as `<Mod name>.7z` next to the folder. To install it, drop that .7z (or the folder) into **ME3Tweaks Mod Manager 9.2 or later**. Mod Manager compiles the textures at install time.

## How it works

- A .mem file identifies each texture by its CRC. MassEffectModder's vanilla texture map (`mele1/2/3map.bin`) gives the game packages and exports that contain that texture.
- Each original texture is copied into a `TO_*.pcc` package under its in-memory path, then its data is replaced with the one from the .mem. Like in the game, the large mips go to the mod's own texture file cache (`.tfc`) and only the 6 smallest stay in the package; textures the game keeps entirely in its packages stay that way. This keeps the `TO_` packages small, as the texture override documentation asks, so Mod Manager needs little memory to compile them at install time. The `.m3to` manifest lists those paths.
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
