# Option Dependencies Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Required mods are set per .mem in the Option dialog; options with required mods become automatic (COND_DLC_PRESENT), base-file requirements become `requireddlc`, and both are listed in the Mod Manager description.

**Architecture:** MainForm keeps required mods per option key (group+name) and per base file, feeds them into `InstallOption.RequiredDlc` / `ConversionOptions.RequiredDlc`; DlcGenerator writes the condition; Converter.ModDescription adds the lines. The right-panel dependency section is removed; `DependencyDialog` is reused from `OptionDialog`.

**Tech Stack:** C# / WinForms (.NET), LegendaryExplorerCore.

**Spec:** `docs/superpowers/specs/2026-12-02-option-dependencies-design.md`

## Global Constraints

- No test project exists: proof is `dotnet build` plus a real conversion whose `moddesc.ini` is inspected.
- Every new UI/moddesc string gets a key in every language table of `Localization.cs`.
- moddesc struct values go through `StructText` like the existing fields.

## Review Focus

- Two files of the same option with different required mods: the option uses the union (MainForm stores per option key, so editing one updates the option).
- Option with required mods AND a group typed earlier: group is ignored/greyed, output has no `OptionGroup`.
- Base file with required mods removed from the list: its requirement disappears from `requireddlc`.
- Option renamed in the dialog: required mods follow the new key (like `optionImages`).
- Same DLC folder required by two base files: listed once in `requireddlc`.

---

### Task 1: Generator + description

**Files:** Modify `MemToM3TO/DlcGenerator.cs`, `MemToM3TO/Converter.cs`, `MemToM3TO/Localization.cs`

**Produces:** `InstallOption.RequiredDlc : List<string>`, `InstallOption.RequiredDlcNames : Dictionary<string,string>`, `ConversionOptions.RequiredDlcNames : Dictionary<string,string>`, `AltDlcEntry.ConditionalDlc : IReadOnlyList<string>` (init, null/empty = manual).

- [ ] When `ConditionalDlc` is non-empty, WriteModDesc emits `Condition=COND_DLC_PRESENT`, `ConditionalDLC=(A;B)` instead of `COND_MANUAL`, and no `OptionGroup` / `CheckedByDefault`.
- [ ] Converter passes `InstallOption.RequiredDlc` into the `AltDlcEntry` it builds.
- [ ] `ModDescription()` inserts before "Converted from": `moddesc.required` ("Requis : {0}") if base requirements, and `moddesc.autoPatches` ("Patchs automatiques si installés : {0}") listing `Name (→ Option)` per conditional option; names from the name dictionaries, folder as fallback.
- [ ] `dotnet build` → 0 errors. Commit.

### Task 2: UI

**Files:** Modify `MemToM3TO/Ui/OptionDialog.cs`, `MemToM3TO/MainForm.cs`, `MemToM3TO/Localization.cs`

- [ ] OptionDialog: constructor takes `IReadOnlyList<string> requiredDlc, IReadOnlyDictionary<string,string> requiredNames, MEGame game`; exposes `RequiredDlc`, `RequiredDlcNames`. New row "Mods requis" (label list + button opening `DependencyDialog`). Group combo disabled while the list is non-empty. Hint text updated.
- [ ] MainForm: replace `requiredDlc` list with `optionRequired` (per option key) and `fileRequired` (per base file), plus a shared `requiredDlcNames`. EditOption reads/writes them; rename follows the key like `optionImages`; removing a file drops its entry.
- [ ] SplitInstallOptions fills `InstallOption.RequiredDlc`; build of `ConversionOptions.RequiredDlc` = distinct union over base files.
- [ ] Delete the right-panel deps row (lblDeps, lblDepsList, btnDeps, EditDependencies, UpdateDependencyList) and re-number the rows after it.
- [ ] File list shows a marker for files with required mods (e.g. "⛓ X" next to the option label).
- [ ] `dotnet build` → 0 errors; launch, set an option with a required mod, convert, check `moddesc.ini` has `COND_DLC_PRESENT` + `ConditionalDLC` and the description lines. Commit.
