# Install options (choose between mods in Mod Manager)

## Why
Several texture mods converted together are merged today ("last file wins"). Users want Mod Manager to let them pick at install time, e.g. Mod A *or* Mod B for the same textures, and Mod C always installed or optional. Last roadmap step from the Nexus feedback.

## Goals
- Per file in the list, an optional label: **Group** (optional) + **Option name**.
  - No label → base, always installed.
  - Option without group → independent checkbox in Mod Manager.
  - Options sharing a group → mutually exclusive choice (radio).
  - Several files with the same group + option name → one option.
- An **"Option…"** button next to the file list opens a small dialog with two editable drop-downs: Group (lists existing groups) and Option name (lists existing options of the chosen group). Clearing both returns the file to base.
- The list shows each file's label (`Visage › Mod A`, `Mod C`, or nothing for base).
- Without any label, output is exactly as today.

## Non-goals
- No per-option description, image or Mod Manager dependency logic (DependsOn…).
- No writing into the Mod Manager library (declined earlier).
- No saving of option setups between app sessions.

## Approaches considered
1. Every file = one option: too limited (no base, no multi-file option).
2. **Label per file (chosen)**: base + checkboxes + any number of exclusive groups, one small dialog.
3. Separate tabs/pages per option: heavier UI for no extra capability over 2.

## Design
- **Conversion**: base files are converted into the DLC folder as today. Each option is converted separately, with the same converter, into its own folder at the mod root (`Options/<NN>_<option>/`), with its own `TO_*.pcc`, its own TFC (unique name per option) and its own `TextureOverride-<Mod>_<NN>_<option>.m3to`. Same game packages are reused; only the texture set differs.
- **Conflict order**: Mod Manager merges every `TextureOverride-*.m3to` of the DLC folder in file-name order, the later one wins. Base manifest is `TextureOverride-<Mod>.m3to` (sorts first), options are numbered `NN` by first appearance in the list, so options override base, and between options the later one in the list wins — same rule as today.
- **moddesc.ini** (`cmmver` raised as needed for OptionGroup, ≥ 6.0 for FriendlyName/Description required): one `altdlc` per option in `[CUSTOMDLC]`:
  `Condition=COND_MANUAL, ModOperation=OP_ADD_FOLDERFILES_TO_CUSTOMDLC, ModAltDLC=Options/<NN>_<option>, ModDestDLC=DLC_MOD_<Mod>/CookedPCConsole, FriendlyName="<option>", Description="<files>"`, plus `OptionGroup=<group>` when grouped. In each group the first option in the list gets `CheckedByDefault=true` (Mod Manager requires exactly one). Ungrouped options are checked by default.
- If the DLC base has no texture at all (every file in an option), the DLC folder still gets its mount files so options have somewhere to go.
- Group and option names: trimmed, `;` `,` `(` `)` `"` and `=` refused in the dialog (they break moddesc syntax); folder names sanitized.
- The log reports textures per option. Localized strings in the 7 languages; README and Nexus description updated.

## Left to the builder
Exact cmmver value (check M3 source for the version gating OptionGroup), dialog styling consistent with the HUD theme, progress-bar weighting across options.
