; PartDrop - NSIS installer script.
;
; Per-user install to %LocalAppData%\Programs\PartDrop. No admin
; rights. Start Menu and Desktop shortcuts, a full uninstaller, and
; an Add/Remove Programs entry. Silent install: PartDrop-Setup.exe /S
;
; Build (from the repo root, as the release workflow does; pass
; absolute paths for PAYLOAD_DIR and OUTFILE):
;   makensis /DVERSION=0.2.1 /DPAYLOAD_DIR=C:\path\to\publish ^
;       /DOUTFILE=C:\path\to\dist\PartDrop-v0.2.1-x64-Setup.exe installer\PartDrop.nsi
;
; PAYLOAD_DIR holds the self-contained win-x64 publish output
; (PartDrop.exe at its root, plus LICENSE and README.md).

!ifndef VERSION
  !define VERSION "0.2.1"
!endif
!ifndef PAYLOAD_DIR
  !define PAYLOAD_DIR "..\publish"
!endif
!ifndef OUTFILE
  !define OUTFILE "..\dist\PartDrop-v${VERSION}-x64-Setup.exe"
!endif

!include "MUI2.nsh"

Name "PartDrop"
OutFile "${OUTFILE}"
Unicode true
RequestExecutionLevel user
InstallDir "$LOCALAPPDATA\Programs\PartDrop"
InstallDirRegKey HKCU "Software\PartDrop" "InstallDir"
SetCompressor /SOLID lzma

VIProductVersion "${VERSION}.0"
VIAddVersionKey "ProductName" "PartDrop"
VIAddVersionKey "FileDescription" "PartDrop Setup"
VIAddVersionKey "CompanyName" "Sean Shaffer"
VIAddVersionKey "FileVersion" "${VERSION}.0"
VIAddVersionKey "ProductVersion" "${VERSION}.0"
VIAddVersionKey "LegalCopyright" "Copyright (c) 2026 Sean Shaffer"

!define MUI_ICON "..\src\PartDrop\Assets\app.ico"
!define MUI_UNICON "..\src\PartDrop\Assets\app.ico"
!define MUI_ABORTWARNING

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_LICENSE "..\LICENSE"
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES

!insertmacro MUI_LANGUAGE "English"

Section "PartDrop" SecMain
  SectionIn RO
  SetOutPath "$INSTDIR"
  File /r "${PAYLOAD_DIR}\*.*"

  WriteRegStr HKCU "Software\PartDrop" "InstallDir" "$INSTDIR"

  ; Start Menu shortcuts.
  CreateDirectory "$SMPROGRAMS\PartDrop"
  CreateShortcut "$SMPROGRAMS\PartDrop\PartDrop.lnk" "$INSTDIR\PartDrop.exe" "" "$INSTDIR\PartDrop.exe" 0
  CreateShortcut "$SMPROGRAMS\PartDrop\Uninstall PartDrop.lnk" "$INSTDIR\Uninstall.exe" "" "$INSTDIR\Uninstall.exe" 0
  ; Desktop shortcut.
  CreateShortcut "$DESKTOP\PartDrop.lnk" "$INSTDIR\PartDrop.exe" "" "$INSTDIR\PartDrop.exe" 0

  WriteUninstaller "$INSTDIR\Uninstall.exe"

  ; Add/Remove Programs entry (per-user).
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\PartDrop" "DisplayName" "PartDrop"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\PartDrop" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\PartDrop" "Publisher" "Sean Shaffer"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\PartDrop" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\PartDrop" "DisplayIcon" "$INSTDIR\PartDrop.exe"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\PartDrop" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\PartDrop" "QuietUninstallString" '"$INSTDIR\Uninstall.exe" /S'
  WriteRegDWORD HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\PartDrop" "NoModify" 1
  WriteRegDWORD HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\PartDrop" "NoRepair" 1
SectionEnd

Section "Uninstall"
  Delete "$SMPROGRAMS\PartDrop\PartDrop.lnk"
  Delete "$SMPROGRAMS\PartDrop\Uninstall PartDrop.lnk"
  RMDir "$SMPROGRAMS\PartDrop"
  Delete "$DESKTOP\PartDrop.lnk"

  DeleteRegKey HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\PartDrop"
  DeleteRegKey HKCU "Software\PartDrop"

  RMDir /r "$INSTDIR"
SectionEnd
