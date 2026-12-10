#Requires -Version 5.1
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Destination)
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
. (Join-Path $PSScriptRoot 'ReleaseVersion.ps1')
$release = Get-RockwellRelease $repo
& (Join-Path $PSScriptRoot 'Stamp-Release.ps1') -Check | Out-Null
$Destination = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Destination)
if (Test-Path -LiteralPath $Destination) { throw 'Choose a new destination; existing packages are never overwritten.' }
$parent = Split-Path -Parent $Destination
if (!(Test-Path -LiteralPath $parent -PathType Container)) { throw 'Create the destination parent first.' }
$ancestor = Get-Item -LiteralPath $parent
while ($ancestor) {
    if ($ancestor.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Publish outside junctions and symlinks.' }
    $ancestor = $ancestor.Parent
}
New-Item -ItemType Directory -Path $Destination | Out-Null
$bundle = Join-Path $Destination 'RockwellMCPServer'
New-Item -ItemType Directory -Path $bundle | Out-Null
$components = @('Service','Desktop','ExtensionWorker','Mcp','StdioHost','EngineeringCli')
foreach ($component in $components) {
    $folder = switch ($component) { 'EngineeringCli' { 'Cli' } 'StdioHost' { 'StdioHost' } default { $component } }
    $target = Join-Path $bundle "artifacts/app/$folder"
    dotnet publish (Join-Path $repo "src/Studio5000.$component/Studio5000.$component.csproj") -c Release -r win-x64 --self-contained true -p:RestoreLockedMode=true -p:DebugType=None -p:DebugSymbols=false -o $target --nologo
    if ($LASTEXITCODE -ne 0) { throw "Self-contained $component publish failed." }
}
# The ordinary MCP launcher expects its stdio owner beside the MCP adapter.
foreach ($file in Get-ChildItem -LiteralPath (Join-Path $bundle 'artifacts/app/StdioHost') -File -Recurse) {
    $relative = $file.FullName.Substring((Join-Path $bundle 'artifacts/app/StdioHost').Length + 1)
    $target = Join-Path $bundle 'artifacts/app/Mcp'
    $path = Join-Path $target $relative
    if (Test-Path -LiteralPath $path) {
        if ((Get-FileHash -LiteralPath $path).Hash -ne (Get-FileHash -LiteralPath $file.FullName).Hash) { throw "MCP runtime collision: $relative" }
    } else {
        New-Item -ItemType Directory -Path (Split-Path -Parent $path) -Force | Out-Null
        Copy-Item -LiteralPath $file.FullName -Destination $path
    }
}
$moduleBuild = Join-Path $Destination 'module-build'
dotnet publish (Join-Path $repo 'src/Studio5000.Extensions.Rockwell/Studio5000.Extensions.Rockwell.csproj') -c Release -p:RestoreLockedMode=true -p:DebugType=None -p:DebugSymbols=false -o $moduleBuild --nologo
if ($LASTEXITCODE -ne 0) { throw 'Extension publish failed.' }
foreach ($module in @(@('logix','LogixExtension'),@('factorytalk','FactoryTalkExtension'),@('viewdesigner','ViewDesignerExtension'),@('watches','WatchesExtension'))) {
    & (Join-Path $PSScriptRoot 'Publish-Extension.ps1') -Id $module[0] -Version $release.packageVersion -PublishedDirectory $moduleBuild -EntryAssembly 'Studio5000.Extensions.Rockwell.dll' -EntryType ('Studio5000.Extensions.Rockwell.'+$module[1]) -PackageRoot (Join-Path $bundle 'extensions') -ParallelWorkers 4 -ReleaseIdleWorkers
}
# Explicit public-content allowlist: no local settings, credentials or SDK binaries.
foreach ($name in @('scripts','examples','assets','docs','skills','workflows','.codex-plugin')) {
    $paths = @(git -C $repo ls-files -- $name)
    foreach ($relative in $paths) {
        $target = Join-Path $bundle $relative
        New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force | Out-Null
        Copy-Item -LiteralPath (Join-Path $repo $relative) -Destination $target
    }
}
foreach ($name in @('Run.cmd','Install.cmd','README.md','LICENSE','THIRD_PARTY_NOTICES.md','plugin.json','.mcp.json','mcp.json','release-version.json','service.example.json')) {
    Copy-Item -LiteralPath (Join-Path $repo $name) -Destination (Join-Path $bundle $name)
}
$configPath = Join-Path $bundle 'service.example.json'
$settings = Get-Content -LiteralPath $configPath -Raw | ConvertFrom-Json
$settings.Studio5000.EnableSdkServiceRecovery = $false
$settings.Studio5000.AutoStartSdkService = $false
$settings | ConvertTo-Json -Depth 15 | Set-Content -LiteralPath $configPath -Encoding UTF8
$utf8 = [Text.UTF8Encoding]::new($false)
# Carry upstream license files with resolved public NuGet/runtime dependencies.
$packages = @{}
foreach ($lockFile in Get-ChildItem -LiteralPath (Join-Path $repo 'src') -Filter packages.lock.json -Recurse | Where-Object { $_.Directory.Name -notin @('Studio5000.NativeBridge','Studio5000.CipBridge') }) {
    $lock = Get-Content -LiteralPath $lockFile.FullName -Raw | ConvertFrom-Json
    foreach ($target in $lock.dependencies.PSObject.Properties) {
        foreach ($dependency in $target.Value.PSObject.Properties) {
            if ($dependency.Value.resolved) { $packages[$dependency.Name.ToLowerInvariant()+'/'+$dependency.Value.resolved] = $true }
        }
    }
}
foreach ($runtime in Get-ChildItem -LiteralPath (Join-Path $bundle 'artifacts/app') -Filter '*.runtimeconfig.json' -Recurse) {
    $value = Get-Content -LiteralPath $runtime.FullName -Raw | ConvertFrom-Json
    foreach ($framework in $value.runtimeOptions.includedFrameworks) {
        $packages[$framework.name.ToLowerInvariant()+'.runtime.win-x64/'+$framework.version] = $true
    }
}
$nugetRoot = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { Join-Path $env:USERPROFILE '.nuget/packages' }
foreach ($package in $packages.Keys) {
    $source = Join-Path $nugetRoot $package
    if (!(Test-Path -LiteralPath $source -PathType Container)) { continue }
    foreach ($notice in Get-ChildItem -LiteralPath $source -File | Where-Object { $_.Name -match '^(LICENSE|COPYING|NOTICE|THIRD.?PARTY)' -or $_.Extension -eq '.nuspec' }) {
        $noticeName = if ($notice.Extension -eq '.nuspec') { 'package.nuspec' } else { $notice.Name }
        $target = Join-Path $bundle ('licenses/'+$package+'/'+$noticeName)
        New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force | Out-Null
        Copy-Item -LiteralPath $notice.FullName -Destination $target
    }
}
[IO.File]::WriteAllText((Join-Path $bundle 'third-party-components.json'),(@($packages.Keys | Sort-Object) | ConvertTo-Json),$utf8)
[IO.File]::WriteAllText((Join-Path $bundle 'Install-GUI.cmd'), "@echo off`r`ncall `"%~dp0Install.cmd`" -SkipBuild -CodexIntegration None %*`r`n", $utf8)
[IO.File]::WriteAllText((Join-Path $bundle 'Rockwell-CLI.cmd'), "@echo off`r`n`"%~dp0artifacts\app\Cli\Rockwell.EngineeringCli.exe`" %*`r`n", $utf8)
$instructions = @'
RockwellMCPServer - Windows x64 portable application

1. Extract this entire ZIP into a writable folder and keep its files together.
2. Double-click Run.cmd to initialize private local state and open the GUI.
3. Optional: Install-GUI.cmd adds a current-user Start Menu shortcut (no build).
4. Use Rockwell-CLI.cmd --help for the standalone CLI.
5. Stop polling/jobs and close the GUI, then scripts\Stop-Service.ps1, before updates.

.NET runtimes are bundled. No .NET SDK, Studio license or controller is needed
for the generated offline examples. SDK/CIP bridges and vendor software are
not included. Native engineering requires separately installed/licensed tools.
The defaults disable controller operations and vendor service autostart.
This package does not change existing Codex connections. See docs/WINDOWS_RELEASE.md.
Keep the previous extracted version and private state for recovery during updates.
'@
[IO.File]::WriteAllText((Join-Path $bundle 'START-HERE.txt'), $instructions, $utf8)
$files = [ordered]@{}
foreach ($file in Get-ChildItem -LiteralPath $bundle -File -Recurse | Sort-Object FullName) {
    $relative = $file.FullName.Substring($bundle.Length+1).Replace('\','/')
    if ($file.Name -match '\.pdb$' -or $relative -match '(^|[\\/])\.local[\\/]|(^|[\\/])service\.local\.json$|(^|[\\/])service\.key$') { throw "Unexpected private/debug content in public bundle: $relative" }
    $files[$relative] = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
}
$manifest = [ordered]@{schemaVersion=1;product='RockwellMCPServer';version=$release.displayVersion;packageVersion=$release.packageVersion;runtime='win-x64';selfContained=$true;sourceCommit=(git -C $repo rev-parse HEAD);nativeVendorBinariesIncluded=$false;files=$files}
[IO.File]::WriteAllText((Join-Path $bundle 'package-manifest.json'),($manifest|ConvertTo-Json -Depth 8),$utf8)
$zip = Join-Path $Destination ('RockwellMCPServer-'+$release.displayVersion+'-win-x64.zip')
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($bundle,$zip,[IO.Compression.CompressionLevel]::Optimal,$true)
$hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText((Join-Path $Destination 'SHA256SUMS.txt'),($hash+'  '+[IO.Path]::GetFileName($zip)+"`n"),$utf8)
[pscustomobject]@{archive=$zip;sha256=$hash;version=$release.displayVersion;files=$files.Count;selfContained=$true}|ConvertTo-Json
