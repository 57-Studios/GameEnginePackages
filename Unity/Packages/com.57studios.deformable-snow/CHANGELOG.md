# Changelog

All notable changes to this package are documented in this file.

## [Unreleased]

### Added

- **Surface Layers** limits snow to selected opaque layers from the Setup tab or renderer feature. **Nothing** allows all eligible opaque layers.

### Fixed

- Snow layer masks follow the material's own depth passes, including wind-displaced and alpha-clipped foliage. **Exclusion Layers** takes priority in both selective and unrestricted modes.

## [0.3.0] - 2026-12-04

### Added

- Trace a PNG in the **Characters** tab to create a reusable sole profile. Preview and refine the outline, mirror it per foot, and apply it to prefab probes without adding colliders.
- **Add Character Layers** fills the renderer exclusion mask from matching layer names in the current project.
- Player-following volumes capture nearby sole and collider probes, including NPC footprints.

### Fixed

- Following snow volumes track the moving child controller on wrapper prefabs, so new prints continue past the spawn area. A **Follow Target** override supports custom character hierarchies.
- PNG tracing follows the full outline of treaded soles, bridging gaps between tread blocks and between the heel and forefoot.
- The snow exclusion mask respects camera depth, so hidden character geometry no longer cuts silhouettes out of foreground snow. The mask shader is included in player builds.
- Declared the Vehicles module required by the existing wheel footprint support in clean UPM projects.

## [0.2.0] - 2026-11-29

### Added

- `DeformableSnowDeformer` now accepts any `Collider` as a footprint. Box, sphere, capsule, `CharacterController`, `WheelCollider`, and `MeshCollider` shapes are drawn accurately; other collider types fall back to their world bounds. Existing `BoxCollider` references keep working.

### Changed

- The **Setup** tab now configures the active URP renderer instead of building a terrain rig. It adds or updates the `Deformable Snow Layer` feature, assigns `PackedSlush.mat`, enables the camera depth texture, and sets the exclusion layers.
- Removed the **Snow Terrains** list, terrain-fit preview, **Set Up Rig**, **Clear Rig in Active Scene**, and volume/test-walker generation. Snow layer coverage never needed a terrain binding, and the rig duplicated a scene setup the renderer no longer requires.
- Removed the **Validate** tab, `DeformableSnowValidator`, and `SnowTestWalker`, which only existed to check the generated rig.
- The Setup tab now offers **Remove Deformable Snow Layer** to take the feature back off the active renderer.
- Resetting the appearance material is skipped with a message when the material asset is read-only.

## [0.1.3] - 2026-11-28

### Changed

- Merged the directed 57 Studios Labs guide style with the current setup, character, footprint, and troubleshooting content.
- The package now ships its documentation in the source tag and links to the published guide.

## [0.1.2] - 2026-11-27

### Fixed

- Declared the built-in Terrain, Terrain Physics, Physics, and IMGUI modules so a clean project can compile the package from a Git URL.

## [0.1.1] - 2026-11-27

### Added

- Assets-installable `.unitypackage` release. Importing it places the package under `Assets/57Studios/DeformableSnow`.

### Fixed

- The appearance material resolves correctly when the package is installed under `Assets/` instead of `Packages/`.

## [0.1.0] - 2026-11-26

### Added

- Initial UPM package migration from the 57 Studios TestBench project.
- Runtime heightfield snow with capture, blur, accumulation, refill, and debug views.
- URP screen-space snow layer with depth-based coverage, relief, slush shading, and detail normals.
- Editor setup window for terrain rigs, appearance, validation, and character footprints.
- EditMode tests for the setup path.
- Package-relative material lookup so the package can be installed outside `Assets/`.
