#Requires -Version 5.1
param([Parameter(Mandatory)][string]$Root)
$ErrorActionPreference='Stop'
try {
    $path=[IO.Path]::GetFullPath($Root).TrimEnd('\')
    $existing=$path
    while(!(Test-Path -LiteralPath $existing)) {
        $existing=Split-Path -Parent $existing
        if(!$existing){throw 'Choose an absolute local installation directory.'}
    }
    $ancestor=Get-Item -LiteralPath $existing
    while($ancestor) {
        if($ancestor.Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Choose an installation folder outside junctions or symlinks.'}
        $ancestor=$ancestor.Parent
    }
    if (Test-Path -LiteralPath $path) {
        $directory=Get-Item -LiteralPath $path
        while($directory) {
            if($directory.Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Choose an installation folder outside junctions or symlinks.'}
            $directory=$directory.Parent
        }
        if (@(Get-ChildItem -LiteralPath $path -Force).Count) {
            $marker=Join-Path $path 'package-manifest.json'
            if(!(Test-Path -LiteralPath $marker) -or (Get-Content -LiteralPath $marker -Raw|ConvertFrom-Json).product -cne 'RockwellMCPServer') {
                throw 'Choose an empty directory or an existing RockwellMCPServer binary installation.'
            }
        }
    }
    $active=@(Get-CimInstance Win32_Process | Where-Object {
        $_.ExecutablePath -and $_.ExecutablePath.StartsWith($path+'\',[StringComparison]::OrdinalIgnoreCase)
    })
    if($active.Count){throw 'Close this installation''s GUI and stop its jobs/polling and shared service before installing, updating or uninstalling. No processes were stopped.'}
    exit 0
} catch {Write-Output $_.Exception.Message;exit 1}
