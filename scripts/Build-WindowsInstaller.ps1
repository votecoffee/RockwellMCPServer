#Requires -Version 5.1
param([Parameter(Mandatory)][string]$Payload,[Parameter(Mandatory)][string]$Destination,[Parameter(Mandatory)][string]$Compiler)
$ErrorActionPreference='Stop'
$repo=Split-Path -Parent $PSScriptRoot
. (Join-Path $PSScriptRoot 'ReleaseVersion.ps1')
$release=Get-RockwellRelease $repo
$Payload=(Resolve-Path -LiteralPath $Payload).Path
$Destination=(Resolve-Path -LiteralPath $Destination).Path
$Compiler=(Resolve-Path -LiteralPath $Compiler).Path
$manifest=Get-Content -LiteralPath (Join-Path $Payload 'package-manifest.json') -Raw|ConvertFrom-Json
if($manifest.product -cne 'RockwellMCPServer' -or $manifest.version -cne $release.displayVersion){throw 'Build a matching verified portable payload first.'}
foreach($entry in $manifest.files.PSObject.Properties){
    if((Get-FileHash -LiteralPath (Join-Path $Payload $entry.Name)).Hash.ToLowerInvariant() -cne $entry.Value){throw ('Payload hash differs: '+$entry.Name)}
}
$output=Join-Path $Destination ('RockwellMCPServer-'+$release.displayVersion+'-Setup-win-x64.exe')
if(Test-Path -LiteralPath $output){throw 'Never overwrite a release installer.'}
$files=@(Get-ChildItem -LiteralPath $Payload -File -Recurse)
$lines=@();$directories=@()
foreach($file in $files){
    $relative=$file.FullName.Substring($Payload.Length+1)
    if($relative -eq 'package-manifest.json'){continue}
    $escaped=$relative.Replace('$','$$').Replace('"','$\"')
    $lines+='Delete "$INSTDIR\'+$escaped+'"'
    $parent=Split-Path -Parent $relative
    while($parent){$directories+=$parent;$parent=Split-Path -Parent $parent}
}
foreach($directory in @($directories|Sort-Object -Unique|Sort-Object Length -Descending)){$lines+='RMDir "$INSTDIR\'+$directory.Replace('$','$$')+'"'}
$list=Join-Path $Destination 'payload-uninstall.nsh'
[IO.File]::WriteAllText($list,($lines -join "`r`n"),[Text.UTF8Encoding]::new($true))
& $Compiler '/V2' ('/DVERSION='+$release.displayVersion) ('/DFILEVERSION='+$release.assemblyFileVersion) ('/DPAYLOAD='+$Payload) ('/DOUTPUT='+$output) ('/DGUARD='+(Join-Path $PSScriptRoot 'Check-InstallIdle.ps1')) ('/DUNINSTALL_LIST='+$list) (Join-Path $PSScriptRoot 'windows/installer.nsi')
if($LASTEXITCODE -ne 0){throw 'NSIS compiler failed.'}
[pscustomobject]@{installer=$output;sha256=(Get-FileHash -LiteralPath $output).Hash.ToLowerInvariant();version=$release.displayVersion}|ConvertTo-Json
