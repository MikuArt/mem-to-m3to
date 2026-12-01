# Install options Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Let users label converted files as Mod Manager install options (exclusive groups or checkboxes) instead of merging everything.

**Architecture:** `Converter.Run` is split so the per-file-set work (read .mem, find packages, write TO_/TFC/m3to) runs once for the base (into the DLC CookedPCConsole) and once per option (into `Options/NN_<name>/`). `DlcGenerator.WriteModDesc` gains `altdlc` entries. `MainForm` keeps a label per list item and an "Option…" dialog.

**Tech Stack:** C# / .NET 10 WinForms, LegendaryExplorerCore. No test project exists: proof is a console harness in the scratchpad calling `Converter` on the Primitives LE3 archive, plus launching the app.

**Spec:** `docs/superpowers/specs/2026-12-01-install-options-design.md`

## Global Constraints
- No labels → output byte-for-byte the same layout as today (`TextureOverride-<suffix>.m3to`, `TO_<suffix>_NN.pcc`, `Textures_DLC_MOD_<suffix>`).
- `cmmver = 9.2` already covers OptionGroup/CheckedByDefault/FriendlyName (M3 source: groups validated in ModJob, ≥6.0 needs FriendlyName + Description).
- Exactly one `CheckedByDefault=true` per OptionGroup (M3 ModJob validation): the first option of the group in list order.
- M3 struct parser counts `(` `)` even inside quotes: names refuse `; , ( ) " =`; altdlc Description text has `(`→`[`, `)`→`]`, `"` removed.
- Strings in the 7 languages of `Localization.cs`.

## Review Focus
- Two options of different groups touching the same texture: later in list wins (manifest names sort by NN).
- All files labelled (empty base): DLC still created with mount files, no base m3to/TFC, conversion succeeds.
- An option whose textures all fail/are missing: conversion stops with an error naming the option.
- Option names that differ only by case or spaces ("Mod A" vs "mod a "): treated as the same option (trim, case-insensitive).
- Removing a file / reordering keeps its label.

---

### Task 1: Converter units + moddesc altdlc

**Files:**
- Modify: `MemToM3TO/Converter.cs`, `MemToM3TO/DlcGenerator.cs`, `MemToM3TO/Localization.cs`

**Interfaces:**
- Produces: `public class InstallOption { public string Group; public string Name; public List<string> MemFiles = new(); }`; `ConversionOptions.InstallOptions : List<InstallOption>` (list order = numbering); `ConversionOptions.MemFiles` stays the base. `DlcGenerator.CreateDlcMod(..., IReadOnlyList<AltDlcEntry> altDlcs)` where `record AltDlcEntry(string Folder, string FriendlyName, string Description, string Group, bool CheckedByDefault)`.

- [ ] Extract `ConvertUnit(IReadOnlyList<string> memFiles, string outDir, string unitSuffix, string manifestName, ...) -> (int converted, int skipped, int entries)` from steps 1, 2 and 4 of `Run`; base uses `unitSuffix = dlcSuffix`; option NN uses `unitSuffix = $"{dlcSuffix}_O{NN:D2}"` (TO_ and TFC names), manifest `TextureOverride-{dlcSuffix}_{NN:D2}.m3to`, folder `Options/{NN:D2}_{SanitizeName(name)}`.
- [ ] Base may be empty only when options exist; an option converting nothing throws `err.optionEmpty` with its name.
- [ ] Mod-installed-texture scan excludes our own DLC (unchanged).
- [ ] `WriteModDesc` appends `altdlc=((...),(...))` after `destdirs` when the list is non-empty.
- [ ] Harness run with two options in one group + base → folder layout, moddesc text checked by eye; run with no options → same files as before.

### Task 2: UI labels + dialog

**Files:**
- Modify: `MemToM3TO/MainForm.cs`, `MemToM3TO/Localization.cs`
- Create: `MemToM3TO/Ui/OptionDialog.cs`

- [ ] `Dictionary<string,(string Group,string Name)> fileOptions` keyed by mem path; removed with the file.
- [ ] "Option…" button in the file button row; disabled while busy / nothing selected; applies to all selected files.
- [ ] `OptionDialog` (HUD theme): Group and Option ComboBox (DropDown style) pre-filled with existing values; Option list filtered by group; "None (base)" clears; validation of forbidden characters.
- [ ] `DrawFileItem` shows the label (`Group › Name` / `Name`) under the count, in Omni colour.
- [ ] `StartConversion` builds `MemFiles` (unlabelled) + `InstallOptions` grouped by (group, name) case-insensitive, ordered by first appearance.
- [ ] Launch app, label files, screenshot.

### Task 3: Docs
- [ ] README usage step + "How it works" line; `docs/nexus/description.bbcode` feature line ("Advanced settings" line updated too).
