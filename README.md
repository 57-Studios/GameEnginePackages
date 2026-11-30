# 57 Studios Labs — Game Engine Packages

Canonical source for 57 Studios Labs game-engine packages. All packages are MIT licensed.

## Repository layout

- **Unity packages:** [`Unity/Packages/`](Unity/Packages/)
- **Unreal plugins:** `Unreal/Plugins/`
- **Godot addons:** `Godot/addons/`
- **Build and release tooling:** `tools/`
- **Workflow and rules:** [`AGENTS.md`](AGENTS.md)

Each package has its own `README.md`, `CHANGELOG.md`, and `LICENSE.md` in its folder. See those for package-specific details.

## Installing a Unity package

### Option A — Import into `Assets/` (editable)

Download the package's `.unitypackage` from its GitHub Release and import it with **Assets → Import Package → Custom Package**. Files land under `Assets/57Studios/<Package>/`.

### Option B — UPM Git URL (read-only)

In Unity, open **Window → Package Manager → + → Add package from git URL**:

```text
https://github.com/57-Studios/GameEnginePackages.git?path=/Unity/Packages/com.57studios.<package>#unity-<package>-vX.Y.Z
```

- Replace `<package>` with the package's short name and `X.Y.Z` with its current version.
- Use a release tag, not `main`.
- The `?path=` parameter must come before `#tag`.
- UPM packages install under `Packages/` (cached in `Library/PackageCache`), not `Assets/`.
