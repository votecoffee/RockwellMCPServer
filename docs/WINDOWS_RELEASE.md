# Windows downloads and public demo

## Install or run without building

Download the Windows x64 **Setup.exe** or portable **ZIP** from the repository's
[releases](https://github.com/votecoffee/RockwellMCPServer/releases).
Verify the download against `SHA256SUMS.txt` with `Get-FileHash`.

The installer is per-user and creates a Start Menu entry. It needs no administrator
rights. The portable ZIP works after extracting **all** its files into a writable
folder: double-click `Run.cmd`. `Install-GUI.cmd` optionally creates a shortcut.
`Rockwell-CLI.cmd --help` opens the standalone command reference.

The GUI, shared service, CLI, extension worker and MCP adapter include their .NET
runtimes. No .NET SDK is needed to run the download. Vendor SDK/CIP bridges,
Studio software and vendor licenses are not bundled. Generated saved-file
examples work without them. Controller operations and vendor service autostart
are disabled in the public package.

The binary installer does not register a Codex plugin or change existing MCP
connections. Standalone Codex integration remains an explicit, independent
[installation workflow](CODEX_INTEGRATION.md).

## Update and recovery

Finish jobs, stop polling, close this installation's GUI and run
`scripts/Stop-Service.ps1` before updating or uninstalling. Setup refuses an active
installation rather than terminating its processes. It accepts a new empty
directory or an existing binary installation identified by its package manifest.

Keep the previous download and a private backup of the installation's
`service.local.json`, `.local` state and exported projects. The installer replaces
only public application files. Uninstall leaves configuration, managed state,
exports and the identity manifest in place. They may contain sensitive project
data; retain them locally. Rolling back application files does not roll back
engineering effects or waive recovery holds.

For an isolated automated installation, `/S /NOINTEGRATION /D=<new path>` suppresses
registry/Start Menu integration. `/D` must be last. Normal interactive installation
adds those entries for the current user.

## Build a release

Requirements: Windows, .NET 8 SDK, Git; NSIS 3.11+ for Setup.exe. ImageMagick 7 is
needed only to regenerate branding or the GIF. Stamping is explicit and uses
the project's [release identity](VERSIONING.md).

```powershell
.\scripts\Stamp-Release.ps1
dotnet restore RockwellMCPServer.sln --force-evaluate
.\scripts\Publish-Windows.ps1 -Destination C:\Builds\RockwellRelease
.\scripts\Build-WindowsInstaller.ps1 `
  -Payload C:\Builds\RockwellRelease\RockwellMCPServer `
  -Destination C:\Builds\RockwellRelease `
  -Compiler C:\Tools\NSIS\makensis.exe
```

Use a new destination. The publisher uses locked dependencies and an explicit
tracked-content allowlist. It excludes local settings, credentials, project state,
PDBs and vendor bridge binaries. The public `package-manifest.json` binds every
payload file to SHA-256 and records the source commit and runtime target.
Keep release ZIP/installer checksums with the uploaded assets. The installer is
not Authenticode-signed; checksums identify the distributed bytes.

## How the media was produced

The README PNGs are exported images of the actual WinForms controls. The GIF
shows five real application states with fixed display durations totalling
**20 seconds**; it is not a continuous screen recording or simulated live PLC.
An isolated service performs real registration, ladder inspection, comment
preview, revision apply and L5X export using `examples/ConveyorDemo.L5X`.
Readback checks the new artifact's hash, the unchanged original and preservation
of every non-comment XML element. No controller or vendor SDK is used.

To regenerate, use a **fresh extracted package** with no existing local settings
or working state. Initialize it on an unused loopback port, keep native/controller
access disabled, and use a private resource registry. Add the empty opt-in marker
`.local/generated-offline-demo.txt`, then run its desktop executable with
`--self-test-public-demo <new-output-folder>` and `STUDIO5000_PLUGIN_ROOT` set to
that isolated package root. Wait for the process and require exit code zero and
`verification.json`. Stop that generated service using its own stop script.

```powershell
.\scripts\New-DemoGif.ps1 -Frames C:\Demo\Frames -Destination C:\Demo\pipeline.gif
```

The logo and 1280 × 640 social preview extend the existing PLC/HMI icon set.
Editable SVG sources and PNG exports are under `assets/branding`. The social PNG
is ready for **GitHub repository Settings → Social preview → Upload an image**.

## Validation scope of this preview

Packaging, the generated GUI pipeline, artifact readback and installation lifecycle
are checked separately from vendor-native or controller acceptance. The Core run
passed 1,364 of 1,378 tests. Fourteen AOI argument-linkage expectations fail on both
this release and the unchanged pre-release source revision; the isolated baseline
run reproduced the same 14 failures out of that class's 24 tests. These existing
validation failures are not claimed fixed by this packaging release. Treat the
download as an offline preview and review those findings before relying on that
validation path. Native/controller commissioning remains separately authorized.
