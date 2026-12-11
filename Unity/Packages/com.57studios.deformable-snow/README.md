# 57Studios Deformable Snow

MIT licensed. Copyright © 2026 57Studios.

Runtime heightfield snow: surfaces accumulate a low-resolution displacement map that records where characters, props, and debris have pressed into the snow. The renderer turns that map into footprints, trails, and snow banks without per-foot decals or modified terrain meshes.

**Status.** A screen-space pass shades eligible surfaces using the depth buffer. Each snow volume supplies a local heightfield for footprints and trails. Multiple loaded volumes can contribute to the same camera view.

## Installation

### Assets install

Download [DeformableSnow-v0.3.0.unitypackage](https://github.com/57-Studios/GameEnginePackages/releases/download/unity-deformable-snow-v0.3.0/DeformableSnow-v0.3.0.unitypackage) and import it with **Assets → Import Package → Custom Package**. It lands under `Assets/57Studios/DeformableSnow/`.

### UPM install

In Unity, open **Window → Package Manager → + → Add package from git URL**:

```text
https://github.com/57-Studios/GameEnginePackages.git?path=/Unity/Packages/com.57studios.deformable-snow#unity-deformable-snow-v0.3.0
```

UPM installs under `Packages/` and is read-only. Use the `.unitypackage` when you want the files under `Assets/`.

**New to this addon?** Read the [published guide](https://github.com/57-Studios/GameEnginePackages/blob/unity-deformable-snow-v0.3.0/Unity/Packages/com.57studios.deformable-snow/Documentation~/guide.html) — a single self-contained page covering setup, concepts, the full API, tuning, and troubleshooting. Open it in any browser; it needs no server and no build step. The same file is in `Documentation~/guide.html` in the source repository.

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
    DeformableSnowDeformer.cs     # Registers sole, collider and renderer deformers
    DeformableSnowFollower.cs     # Creates a player-following volume in Play Mode
    DeformableSnowSystem.cs       # Volume/deformer registry
    DeformableSnowLayerFeature.cs # Screen-space snow pass, registered in the renderer assets
    SnowSoleProfile.cs           # Shared, mirrorable footprint outline
    SnowDetailTexture.cs          # Runtime-generated seamless detail normal, no texture asset
    DeformableSnowDebugView.cs    # IMGUI overlay, F1/F2
  Compute/                      # BlurH, BlurV, Accumulate, Visualize
  Shaders/
    DeformableSnowLayer.shader          # Depth -> world pos -> coverage -> relief -> slush
    Resources/DeformableSnowCapture.shader
  Materials/                    # PackedSlush.mat - the single source of truth for appearance
  Editor/                       # 57Studios -> Deformable Snow Setup window
    DeformableSnowSetupWindow.cs   # Setup / Appearance / Characters tabs
    DeformableSnowSetup.cs         # Installs the renderer feature and owns material defaults
    DeformableSnowCharacterSetup.cs # Adds footprints and deformers to character prefabs
  Tests/
    Editor/                     # EditMode coverage for the renderer setup path
    PlayMode/                   # Editor-only performance probe; must not ship
```

## Runtime contract (as built)

- **Volume** — Each scene-local volume owns a heightfield for an axis-aligned XZ footprint and a vertical capture slab. At 1024², an 8 m volume gives about 7.8 mm per texel. Unloading the scene releases its volumes. Reloading starts with fresh heightfields. A volume can sit on terrain, a mesh road, or any other scene geometry.
- **Deformers** — `DeformableSnowDeformer` captures its assigned sole profile, `Collider` shape, or the enabled renderers below it. Box, sphere, capsule, character, wheel, and mesh colliders keep their shape; unknown enabled collider types fall back to their world bounds. Put renderer-based deformers on the specific parts that should leave prints, such as a boot or a prop.
- **Per frame:** render deformers into a thin orthographic R8 slab (`ZTest Always`, no depth), separable 9-tap blur, then `height = saturate(height + contact × gain × dt) − refill × dt`. Nothing is read back to the CPU.
- **Capture matrices:** the view needs `Matrix4x4.Scale(1, 1, -1)`, the ortho is X-mirrored, and the projection goes through `GL.GetGPUProjectionMatrix`. Omitting any one gives an empty or clipped capture. The basis mirror and the render-into-texture Y flip cancel on X but **not** on Y, so the raw mask still arrives mirrored in texture V (world Z); `captureFlipY` corrects it inside the blur kernel. A mirrored heightfield passes every single-value check, so verify it by correlating the trail against the path the deformer actually walked, never by peak height alone.
- **Coverage:** a screen-space pass at `AfterRenderingOpaques` shades the existing depth buffer. Normals come from the depth-normals prepass, because that carries the interpolated vertex normal; a per-triangle derivative normal facets visibly on a low-poly terrain.
- **Cost** — The single-volume benchmark measured 0.07–0.10 ms GPU for the compute chain at 1920 × 1080. The composite has a separate cost. Each 1024² volume uses 11 MiB for its core textures (3 × R8 and 2 × RFloat).

## Setting it up

Open **57Studios → Deformable Snow Setup** and use the **Setup** tab.

1. The tab resolves the URP asset and default renderer that are active for the current quality level. It shows both asset paths so you can confirm the target.
2. Enable **Use Exclusion Mask** and set **Exclusion Layers** to match your opaque character and equipment renderers. **Add Character Layers** adds the named Player, Enemy, FPS Object and BodyPart layers available in the current project. Include any separate opaque equipment layers your project uses. Assign dedicated layers to character meshes that share Default with terrain or scenery. The mask checks camera depth so hidden meshes leave the snow on foreground surfaces intact.
3. Click **Set Up Renderer** (or **Update Renderer Setup** when the feature is already installed). Setup adds the **Deformable Snow Layer** feature to the active renderer, assigns the shared appearance material, and enables the camera depth texture the pass reads. It does not create a volume or any scene object.
4. Enter Play Mode. Base snow covers eligible surfaces immediately. Add a **Deformable Snow Volume** where you need footprints, or use the **Characters** tab to add a following volume to a player prefab.

Setup edits the renderer asset, not the scene. Turn **Save renderer assets** off to inspect the change before saving. **Remove Deformable Snow Layer** takes the feature back off the active renderer; the shared material stays.

Only the renderer used by the current quality level is configured. If another quality level uses a different URP asset or renderer, switch to it and run setup again.

### Surface and exclusion layers

Set **Surface Layers** in the **Setup** tab or on the **Deformable Snow Layer** renderer feature to limit coverage to selected opaque layers. **Nothing** allows all eligible opaque layers. With **Use Exclusion Mask** enabled, **Exclusion Layers** takes priority over an overlapping surface selection.

The layer filters use each material's URP depth or depth-normals pass. Custom shaders with wind or alpha clipping should reproduce those effects in their depth pass so the mask follows the visible surface.

### Volumes and footprints

Snow is a screen-space pass over the depth buffer, so it covers the whole view without a mesh. A **Deformable Snow Volume** is a separate, optional box that owns a heightfield for prints and trails. Place one where characters walk, or enable **Add Following Snow Volume** in the **Characters** tab so a player carries it between terrain and roads.

The volume does not need its terrain assigned. When no terrain is bound it still captures; binding one lets it reject geometry that is above the local ground.

**Appearance** edits the shared `PackedSlush.mat` material.

### Legacy scene rigs

Older versions built a volume, test walker, and debug view from the **Snow Terrains** list. That list and the **Set Up Rig** / **Clear Rig** buttons are gone. Remove any leftover `DeformableSnow` root from a scene by hand, or keep it as a test volume; it is no longer created by setup.

### Character footsteps

1. Open **Characters**, click **Add Character**, and assign a prefab asset. Use a prefab variant for an imported model.
2. Click **Create Sole from PNG** and save the traced profile in your project, or assign an existing **Sole Profile**. Crop the image to one footprint with the toe at the top. A transparent background works best. An opaque high-contrast image works when the corners show its background. The tracer follows connected edges and bridges gaps between tread blocks and around the heel, giving you one filled outer shape.
3. Check the previews in **Edit Sole**. Drag the dots to refine the outline, double-click an edge to add a dot, and click **Save Profile** to update every foot sharing that profile.
4. Pick the foot bones and check **Mirror** on the opposite foot. The second slot is mirrored by default. Click **Add Footprints to Prefabs** to attach the profile to capture-only probes. Adjust the generated deformer’s **Sole Center** and **Sole Size** in Prefab Mode to fit the boot.

Leaving **Sole Profile** empty creates disabled box probes. Existing collider footprints still work. Enable **Update Existing Footprints** to apply the selected profile to existing probes in place. Existing box dimensions are carried over and existing collider components retain their physics settings.

### Moving volume for the player

Enable **Add Following Snow Volume** in the player’s **Characters** slot before clicking **Add Footprints to Prefabs**, or add **Deformable Snow Follower** to the prefab root. On that component, set **Ground Layers** to the layers used by your walkable terrain and road colliders. It defaults to **Default**. If your player moves on a nested object, the follower can track a single child with a **Character Controller** automatically. Set **Follow Target** to the moving transform for other controller setups or when there are multiple child controllers.

The player gets a 16 m deformation volume in Play Mode. It records nearby sole and collider footprints, including those from NPCs with probes in range. Prints stay at their world positions while inside the window. In a networked game, enable the follower only on the locally owned character so remote prefabs can leave tracks using the local volume.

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
