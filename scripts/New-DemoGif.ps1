#Requires -Version 5.1
param([Parameter(Mandatory)][string]$Frames,[Parameter(Mandatory)][string]$Destination)
$ErrorActionPreference='Stop'
$report=Get-Content -LiteralPath (Join-Path $Frames 'verification.json') -Raw|ConvertFrom-Json
if(!$report.originalPreserved -or !$report.nonCommentContentPreserved -or $report.controllerConnectionAttempted -or $report.nativeBridgeExecuted){throw 'Only a passing generated offline demo may be published.'}
if(Test-Path -LiteralPath $Destination){throw 'Choose a new GIF destination.'}
$arguments=@()
$names=@('01-open.png','02-ladder.png','03-edit.png','04-review.png','05-export.png')
$delays=@(300,500,300,500,400) # hundredths: exactly 20 seconds per loop
for($i=0;$i -lt $names.Count;$i++){$arguments+=@('-delay',[string]$delays[$i],(Join-Path $Frames $names[$i]))}
$arguments+=@('-resize','1100x','-colors','128','-loop','0','-layers','Optimize',$Destination)
& magick @arguments
if($LASTEXITCODE -ne 0){throw 'GIF encoding failed.'}
Write-Output 'Encoded five actual application states, 20 seconds per loop.'
