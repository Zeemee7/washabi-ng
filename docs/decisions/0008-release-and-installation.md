# 0008 — Release versioning, artifacts and local plugin installation

## Context

Releases must use the version `YYYYMMDD.HHMMSS.0.0` in UTC, be triggered by pushing a tag on the latest `main` commit, publish the server Docker image to GitHub Container Registry tagged with the release version, and attach the Playnite extension to the GitHub release. The extension manifest version and DLL file version must equal the release version. A developer script must install the latest extension into a fixed Playnite path under WSL.

## Options

### Version scheme

- SemVer / manual versions: rejected because requirements mandate UTC date/time-based `Major.Minor.Build.Revision`.
- Deriving version in CI from commit date: rejected because the developer-machine release script must create and push the tag with the version.

### Docker image registry

- Docker Hub: possible, but requirements say GitHub; GHCR uses the repository's built-in `GITHUB_TOKEN`.
- GHCR: chosen, lower-cased `ghcr.io/<owner>/<repo>:<version>`.

### Plugin packaging/build runner

- Build WPF `net462` plugin with .NET 10 SDK on Linux using `Microsoft.NETFramework.ReferenceAssemblies.net462`: verified to compile XAML controls and produces a working `.pext`; simpler and faster than a Windows runner.
- Windows runner: works but slower; not needed.

## Decision

- `scripts/release.sh` checks that the working tree is clean and on `main`, computes `date -u +%Y%m%d.%H%M%S.0.0`, creates the tag, and pushes `main` and the tag. Pushing the tag triggers `.github/workflows/release.yml`.
- The release workflow validates the tag format, builds and pushes the Docker image to `ghcr.io/<owner>/<repo>:<version>`, packages the Playnite extension as `washabi-playnite-plugin.pext`, and creates a GitHub release with that asset attached.
- `scripts/package-plugin.sh <version>` builds the plugin with `-p:Version=<version>` and writes a `.pext` containing `extension.yaml`, `WashabiSync.dll`, `Washabi.Plugin.Core.dll`, `Washabi.Shared.dll` and `icon.png`. The manifest version is stamped with the release version.
- .NET assembly identity version (`AssemblyVersion`) is fixed at `1.0.0.0` because CLR assembly version components are limited to 16 bits, while `AssemblyFileVersion` / `FileVersionInfo.FileVersion` and `ProductVersion` carry the full release version string (e.g. `20261218.230055.0.0`), as verified against the built DLL.
- `scripts/install-plugin.sh` downloads `https://github.com/<owner>/<repo>/releases/latest/download/washabi-playnite-plugin.pext`, extracts it (using `unzip` or Python's `zipfile`), and replaces all files in `/mnt/c/Users/simon/AppData/Roaming/Playnite/Extensions/washabi-playnite-plugin` by default. Environment overrides exist for repository/path/URL and testing.
