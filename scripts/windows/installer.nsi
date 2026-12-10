Unicode True
!include "MUI2.nsh"
!include "FileFunc.nsh"
!include "LogicLib.nsh"
Name "RockwellMCPServer"
OutFile "${OUTPUT}"
InstallDir "$LOCALAPPDATA\Programs\RockwellMCPServer"
RequestExecutionLevel user
SetCompressor /SOLID lzma
SetCompressorDictSize 32
VIProductVersion "${FILEVERSION}"
VIAddVersionKey "ProductName" "RockwellMCPServer"
VIAddVersionKey "ProductVersion" "${VERSION}"
VIAddVersionKey "FileDescription" "RockwellMCPServer Windows x64 Setup"
VIAddVersionKey "FileVersion" "${FILEVERSION}"
VIAddVersionKey "LegalCopyright" "MIT License - votecoffee"
!define MUI_ICON "${PAYLOAD}\assets\icons\RockwellMCPServer.ico"
!define MUI_UNICON "${PAYLOAD}\assets\icons\RockwellMCPServer.ico"
!define MUI_ABORTWARNING
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_LICENSE "${PAYLOAD}\LICENSE"
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "English"
Var NoIntegration
!define UNKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\RockwellMCPServer"
Function .onInit
  StrCpy $NoIntegration "0"
  ${GetParameters} $R0
  ClearErrors
  ${GetOptions} $R0 "/NOINTEGRATION" $R1
  ${IfNot} ${Errors}
    StrCpy $NoIntegration "1"
  ${EndIf}
FunctionEnd
Section "RockwellMCPServer"
  InitPluginsDir
  SetOutPath "$PLUGINSDIR"
  File /oname=Check-InstallIdle.ps1 "${GUARD}"
  nsExec::ExecToStack '"$SYSDIR\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "$PLUGINSDIR\Check-InstallIdle.ps1" -Root "$INSTDIR"'
  Pop $0
  Pop $1
  ${If} $0 != 0
    DetailPrint "$1"
    MessageBox MB_OK|MB_ICONSTOP "$1" /SD IDOK
    SetErrorLevel 2
    Abort
  ${EndIf}
  SetOutPath "$INSTDIR"
  File /r "${PAYLOAD}\*"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  WriteINIStr "$INSTDIR\install-metadata.ini" "setup" "noIntegration" "$NoIntegration"
  ${If} $NoIntegration != "1"
    CreateDirectory "$SMPROGRAMS\RockwellMCPServer"
    CreateShortCut "$SMPROGRAMS\RockwellMCPServer\RockwellMCPServer.lnk" "$SYSDIR\WindowsPowerShell\v1.0\powershell.exe" '-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File "$INSTDIR\scripts\Start.ps1" -ShowErrorDialog' "$INSTDIR\assets\icons\RockwellMCPServer.ico"
    WriteRegStr HKCU "${UNKEY}" "DisplayName" "RockwellMCPServer"
    WriteRegStr HKCU "${UNKEY}" "DisplayVersion" "${VERSION}"
    WriteRegStr HKCU "${UNKEY}" "Publisher" "votecoffee"
    WriteRegStr HKCU "${UNKEY}" "InstallLocation" "$INSTDIR"
    WriteRegStr HKCU "${UNKEY}" "UninstallString" '$\"$INSTDIR\Uninstall.exe$\"'
    WriteRegStr HKCU "${UNKEY}" "DisplayIcon" "$INSTDIR\assets\icons\RockwellMCPServer.ico"
    WriteRegStr HKCU "${UNKEY}" "URLInfoAbout" "https://github.com/votecoffee/RockwellMCPServer"
    WriteRegDWORD HKCU "${UNKEY}" "NoModify" 1
    WriteRegDWORD HKCU "${UNKEY}" "NoRepair" 1
  ${EndIf}
SectionEnd
Section "Uninstall"
  nsExec::ExecToStack '"$SYSDIR\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "$INSTDIR\scripts\Check-InstallIdle.ps1" -Root "$INSTDIR"'
  Pop $0
  Pop $1
  ${If} $0 != 0
    MessageBox MB_OK|MB_ICONSTOP "$1" /SD IDOK
    SetErrorLevel 2
    Abort
  ${EndIf}
  ReadINIStr $NoIntegration "$INSTDIR\install-metadata.ini" "setup" "noIntegration"
  !include "${UNINSTALL_LIST}"
  Delete "$INSTDIR\install-metadata.ini"
  Delete "$INSTDIR\Uninstall.exe"
  ${If} $NoIntegration != "1"
    Delete "$SMPROGRAMS\RockwellMCPServer\RockwellMCPServer.lnk"
    RMDir "$SMPROGRAMS\RockwellMCPServer"
    DeleteRegKey HKCU "${UNKEY}"
  ${EndIf}
  ; Deliberately retain .local, service.local.json, exports and identity marker.
SectionEnd
