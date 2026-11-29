# 57Studios Deformable Snow

MIT licensed. Copyright © 2026 57Studios.

Runtime heightfield snow: surfaces accumulate a low-resolution displacement map that records where characters, props, and debris have pressed into the snow. The renderer turns that map into footprints, trails, and snow banks without per-foot decals or modified terrain meshes.

**Status.** A screen-space pass shades eligible surfaces using the depth buffer. Each snow volume supplies a local heightfield for footprints and trails. Multiple loaded volumes can contribute to the same camera view.

## Installation

### Assets install

Download [DeformableSnow-v0.1.3.unitypackage](https://github.com/57-Studios/GameEnginePackages/releases/download/unity-deformable-snow-v0.1.3/DeformableSnow-v0.1.3.unitypackage) and import it with **Assets → Import Package → Custom Package**. It lands under `Assets/57Studios/DeformableSnow/`.

### UPM install

In Unity, open **Window → Package Manager → + → Add package from git URL**:

```text
https://github.com/57-Studios/GameEnginePackages.git?path=/Unity/Packages/com.57studios.deformable-snow#unity-deformable-snow-v0.1.3
```

UPM installs under `Packages/` and is read-only. Use the `.unitypackage` when you want the files under `Assets/`.

**New to this addon?** Read the [published guide](https://github.com/57-Studios/GameEnginePackages/blob/unity-deformable-snow-v0.1.3/Unity/Packages/com.57studios.deformable-snow/Documentation~/guide.html) — a single self-contained page covering setup, concepts, the full API, tuning, and troubleshooting. Open it in any browser; it needs no server and no build step. The same file is in `Documentation~/guide.html` in the source repository.

## Why this folder exists

This is a 57Studios rendering feature, not a third-party asset. All scripts, shaders, compute kernels, materials, editor tooling, tests, and documentation belong under this folder. Do not patch content packs or `Library/PackageCache` to make it work.

## Structure

```text
Packages/com.57studios.deformable-snow/
  LICENSE
  README.md
  Documentation~/
    guide.html              # The user-facing guide: setup, API, tuning, troubleshooting
    RESEARCH.md             # Technique study, primary-source notes, Unity translation
    ImplementationPlan.md   # Architecture and delivery phases
    DEVELOPMENT.md          # Living handoff record and decisions
  Runtime/
    DeformableSnowVolume.cs       # Capture -> blur -> accumulate/refill, owns every GPU resource
    DeformableSnowDeformer.cs     # Registers collider-based and renderer-based deformers
    DeformableSnowFollower.cs     # Creates a player-following volume in Play Mode
    DeformableSnowSystem.cs       # Volume/deformer registry
    DeformableSnowLayerFeature.cs # Screen-space snow pass, registered in the renderer assets
    SnowDetailTexture.cs          # Runtime-generated seamless detail normal, no texture asset
    DeformableSnowDebugView.cs    # IMGUI overlay, F1/F2
  Compute/                      # BlurH, BlurV, Accumulate, Visualize
  Shaders/
    DeformableSnowLayer.shader          # Depth -> world pos -> coverage -> relief -> slush
    DeformableSnowSolid.shader          # Exclusion mask override
    Resources/DeformableSnowCapture.shader
  Materials/                    # PackedSlush.mat - the single source of truth for appearance
  Editor/                       # 57Studios -> Deformable Snow Setup window
    DeformableSnowSetupWindow.cs   # Setup / Appearance / Characters tabs
    DeformableSnowSetup.cs         # Installs the renderer feature and owns material defaults
    DeformableSnowCharacterSetup.cs # Adds footprint boxes and deformers to character prefabs
  Tests/
    Editor/                     # EditMode coverage for the renderer setup path
    PlayMode/                   # Editor-only performance probe; must not ship
```

## Runtime contract (as built)

- **Volume** — Each scene-local volume owns a heightfield for an axis-aligned XZ footprint and a vertical capture slab. At 1024², an 8 m volume gives about 7.8 mm per texel. Unloading the scene releases its volumes. Reloading starts with fresh heightfields. A volume can sit on terrain, a mesh road, or any other scene geometry.
- **Deformers** — `DeformableSnowDeformer` captures its assigned `Collider` shape or the enabled renderers below it. Box, sphere, capsule, character, wheel, and mesh colliders keep their shape; unknown enabled collider types fall back to their world bounds. Put renderer-based deformers on the specific parts that should leave prints, such as a boot or a prop.
- **Per frame:** render deformers into a thin orthographic R8 slab (`ZTest Always`, no depth), separable 9-tap blur, then `height = saturate(height + contact × gain × dt) − refill × dt`. Nothing is read back to the CPU.
- **Capture matrices:** the view needs `Matrix4x4.Scale(1, 1, -1)`, the ortho is X-mirrored, and the projection goes through `GL.GetGPUProjectionMatrix`. Omitting any one gives an empty or clipped capture. The basis mirror and the render-into-texture Y flip cancel on X but **not** on Y, so the raw mask still arrives mirrored in texture V (world Z); `captureFlipY` corrects it inside the blur kernel. A mirrored heightfield passes every single-value check, so verify it by correlating the trail against the path the deformer actually walked, never by peak height alone.
- **Coverage:** a screen-space pass at `AfterRenderingOpaques` shades the existing depth buffer. Normals come from the depth-normals prepass, because that carries the interpolated vertex normal; a per-triangle derivative normal facets visibly on a low-poly terrain.
- **Cost** — The single-volume benchmark measured 0.07–0.10 ms GPU for the compute chain at 1920 × 1080. The composite has a separate cost. Each 1024² volume uses 11 MiB for its core textures (3 × R8 and 2 × RFloat).

## Setting it up

Open **57Studios → Deformable Snow Setup** and use the **Setup** tab.

1. The tab resolves the URP asset and default renderer that are active for the current quality level. It shows both asset paths so you can confirm the target.
2. Set **Exclusion Layers** to the layers that must stay clear of snow, usually characters and props. Leave **Use Exclusion Mask** on unless you want every visible surface painted.
3. Click **Set Up Renderer** (or **Update Renderer Setup** when the feature is already installed). Setup adds the **Deformable Snow Layer** feature to the active renderer, assigns the shared appearance material, and enables the camera depth texture the pass reads. It does not create a volume or any scene object.
4. Enter Play Mode. Base snow covers eligible surfaces immediately. Add a **Deformable Snow Volume** where you need footprints, or use the **Characters** tab to add a following volume to a player prefab.

Setup edits the renderer asset, not the scene. Turn **Save renderer assets** off to inspect the change before saving. **Remove Deformable Snow Layer** takes the feature back off the active renderer; the shared material stays.

Only the renderer used by the current quality level is configured. If another quality level uses a different URP asset or renderer, switch to it and run setup again.

### Volumes and footprints

Snow is a screen-space pass over the depth buffer, so it covers the whole view without a mesh. A **Deformable Snow Volume** is a separate, optional box that owns a heightfield for prints and trails. Place one where characters walk, or enable **Add Following Snow Volume** in the **Characters** tab so a player carries it between terrain and roads.

The volume does not need its terrain assigned. When no terrain is bound it still captures; binding one lets it reject geometry that is above the local ground.

**Appearance** edits the shared `PackedSlush.mat` material.

### Legacy scene rigs

Older versions built a volume, test walker, and debug view from the **Snow Terrains** list. That list and the **Set Up Rig** / **Clear Rig** buttons are gone. Remove any leftover `DeformableSnow` root from a scene by hand, or keep it as a test volume; it is no longer created by setup.

### Character footsteps

Open **Characters**, click **Add Character**, and assign a prefab asset. Use a prefab variant for an imported model. Pick the left and right foot bones from the searchable lists, then click **Add Footprints to Prefabs**. Use **Add Foot Bone** for extra feet.

Setup saves a child with a `BoxCollider` and `DeformableSnowDeformer` under each selected bone. The box supplies the capture shape with physics disabled by default. Adjust its centre and size in Prefab Mode to fit the sole, or replace it with a sphere, capsule, character, wheel, or mesh collider if that fits the foot better. Running setup again adds missing footprints and preserves existing ones.

### Moving volume for the player

Enable **Add Following Snow Volume** in the player’s **Characters** slot before clicking **Add Footprints to Prefabs**, or add **Deformable Snow Follower** to the prefab root. On that component, set **Ground Layers** to the layers used by your walkable terrain and road colliders. It defaults to **Default**.

The player gets a 16 m deformation volume in Play Mode. Prints stay at their world positions while inside the window. Prints that move outside the window are discarded.

## Using it in Play Mode

1. Enter Play Mode in a scene whose renderer has the snow layer installed.
2. Base snow covers eligible surfaces. Move a configured character or deformer through a **Deformable Snow Volume** to leave prints.
3. Press **F1** to show the debug overlay, **F2** to cycle height / raw capture / derived normal.
4. The overlay prints resolution, footprint, and snow depth.

## Read first

- [`Documentation~/RESEARCH.md`](Documentation~/RESEARCH.md) — what the GDC 2014 talk actually does, numbers, caveats, and which parts survive translation to Unity 6 / URP 17.3.
- [`Documentation~/ImplementationPlan.md`](Documentation~/ImplementationPlan.md) — the phased build, data formats, and exit criteria.
- [`Documentation~/DEVELOPMENT.md`](Documentation~/DEVELOPMENT.md) — current state, measurements, non-negotiable rules, and open decisions.

## Source

Colin Barré-Brisebois (WB Games Montreal), *Deformable Snow Rendering in Batman: Arkham Origins*, GDC 2014, Programming track: <https://gdcvault.com/play/1020177/Deformable-Snow-Rendering-in-Batman>

## License

MIT. See [`LICENSE`](LICENSE). You may use, modify, and redistribute this package, including commercially, provided the copyright and permission notice travels with it.

The license covers **this package only**. Content in the project that consumes it remains under its own terms.

## Benchmark

Phase 0 route screenshots and the Phase 1 validation captures live beside the baseline record:

| File | Contents |
|---|---|
| `Documentation~/Phase0_TerrainGround_Only.png` | Ground preset, terrain only |
| `Documentation~/Phase0_TerrainGround_ScatterOn.png` | Ground preset, full scene |
| `Documentation~/Phase0_TerrainVista_Only.png` | Vista preset, terrain only |
| `Documentation~/Phase0_TerrainVista_ScatterOn.png` | Vista preset, full scene |
| `Documentation~/Phase1_TestRig.png` | Phase 1 test rig on the terrain, overlay hidden |
| `Documentation~/Phase1_Height_Overlay.png` | Live compression heightfield with two foot tracks |
| `Documentation~/Phase1_Capture_Mask.png` | Raw capture mask |
| `Documentation~/Phase1_Derived_Normal.png` | Normals derived from the heightfield |
