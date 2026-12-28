# Brutality Limb Mesh Compatibility

A standalone Windows add-on for [Brutality 24.1.3](https://steamcommunity.com/sharedfiles/filedetails/?id=3838915159) or later on [Meitou 0.55.0](https://github.com/VlcekM/MeitouClient/releases/tag/v0.55.0) or later. It works around stretched body and armor triangles by keeping the native Meitou character appearance when Brutality applies a custom limb cut. Brutality’s injury logic and detached-limb rendering still run.

Version 0.1.1 was tested on Meitou 0.55.0 with Brutality 24.1.3. Later versions are eligible to load. The add-on activates only after Brutality initializes its limb renderer and both draw-list hooks pass validation.

## In-game comparison

These screenshots were captured on Meitou 0.53.0. Each pair shows one Dust Bandit with Brutality enabled and the compatibility add-on toggled. The first pair shows the clearest improvement. The most severe torso and armor distortion disappears in the patched capture, though a thin streak remains visible below the body.

| Without the add-on | With the add-on |
| --- | --- |
| ![Dust Bandit with both arms missing and stretched torso and armor](screenshots/two-arms-without.png) | ![Same Dust Bandit with the add-on enabled and the torso and armor mostly intact](screenshots/two-arms-with.png) |
| ![Second Dust Bandit with a severe left-arm injury, add-on disabled](screenshots/one-arm-without.png) | ![Same bandit with the add-on enabled, with a visibly rendered arm](screenshots/one-arm-with.png) |

The second pair shows a severely injured left arm at −351 HP. It was still attached. The combat log recorded zero missing limbs on that bandit around the capture and recorded the first limb loss on a later hit. An attached arm should remain visible at that health. Its absence from view in the unpatched screenshot could be occlusion or a rendering issue. This pair alone cannot distinguish between them. The underlying cause of the stretched triangles remains unconfirmed.

## Build and verify

Run the build in PowerShell 7 with .NET SDK 11.0.101.

```powershell
./Build.ps1
```

Pass `-MeitouBin` and `-BrutalityBin` for nonstandard install paths. The script checks the minimum Meitou and Brutality versions. It uses the supplied Meitou assemblies and Harmony library to apply and remove both hooks in a standalone test. It writes the installable ZIP to the project’s `stage` folder.

## Install

1. Close Meitou. Extract the generated ZIP and place the **Brutality Limb Mesh Compatibility** folder in `Kenshi\mods`.
2. Enable **Brutality Limb Mesh Compatibility** directly below **Brutality** in the launcher and save the load order.
3. Start from **Main menu** and load your test save. **Continue** can reuse an earlier mod list.
4. Check the Meitou log for `Brutality limb compatibility enabled.`

To restore Brutality’s custom limb-cut appearance, disable the add-on and restart Meitou. The add-on defines no save data.
