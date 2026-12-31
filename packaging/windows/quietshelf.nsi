; QuietShelf Per-User Windows Installer (NSIS)
; Copyright (C) 2026 Dennis Ayotte - Licensed under GPL-3.0-or-later
; Installs strictly per-user under %LOCALAPPDATA%\Programs\QuietShelf (never MSI, no UAC admin required).

!include "MUI2.nsh"

!ifndef APP_VERSION
  !define APP_VERSION "0.1.0"
!endif

!ifndef PUBLISH_DIR
  !define PUBLISH_DIR "..\..\dist\publish\win-x64"
!endif

!ifndef OUT_FILE
  !define OUT_FILE "..\..\dist\QuietShelf-${APP_VERSION}-setup.exe"
!endif

Name "QuietShelf ${APP_VERSION}"
OutFile "${OUT_FILE}"
Unicode True
InstallDir "$LOCALAPPDATA\Programs\QuietShelf"
InstallDirRegKey HKCU "Software\NetworkOptional\QuietShelf" "InstallDir"
RequestExecutionLevel user

SetCompressor /SOLID lzma

!define MUI_ABORTWARNING
!define MUI_ICON "..\..\src\QuietShelf.App\Assets\quietshelf.ico"
!define MUI_UNICON "..\..\src\QuietShelf.App\Assets\quietshelf.ico"

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_LICENSE "..\..\LICENSE"
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\QuietShelf.exe"
!define MUI_FINISHPAGE_RUN_TEXT "Launch QuietShelf"
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES

!insertmacro MUI_LANGUAGE "English"

Section "QuietShelf (Required)" SecMain
  SectionIn RO
  SetOutPath "$INSTDIR"

  File /r "${PUBLISH_DIR}\*.*"
  File "..\..\LICENSE"
  File "..\..\PRIVACY.md"
  File "..\..\THIRD_PARTY_NOTICES.md"

  WriteUninstaller "$INSTDIR\Uninstall.exe"

  ; Start Menu shortcuts
  CreateDirectory "$SMPROGRAMS\QuietShelf"
  CreateShortcut "$SMPROGRAMS\QuietShelf\QuietShelf.lnk" "$INSTDIR\QuietShelf.exe" "" "$INSTDIR\QuietShelf.exe" 0
  CreateShortcut "$SMPROGRAMS\QuietShelf\Uninstall QuietShelf.lnk" "$INSTDIR\Uninstall.exe"

  ; Per-user registry keys (Add/Remove Programs)
  WriteRegStr HKCU "Software\NetworkOptional\QuietShelf" "InstallDir" "$INSTDIR"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\QuietShelf" "DisplayName" "QuietShelf"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\QuietShelf" "DisplayVersion" "${APP_VERSION}"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\QuietShelf" "Publisher" "Dennis Ayotte (Network Optional)"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\QuietShelf" "DisplayIcon" "$INSTDIR\QuietShelf.exe"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\QuietShelf" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\QuietShelf" "URLInfoAbout" "https://networkoptional.com"
  WriteRegDWORD HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\QuietShelf" "NoModify" 1
  WriteRegDWORD HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\QuietShelf" "NoRepair" 1
SectionEnd

Section "Desktop Shortcut" SecDesktop
  CreateShortcut "$DESKTOP\QuietShelf.lnk" "$INSTDIR\QuietShelf.exe" "" "$INSTDIR\QuietShelf.exe" 0
SectionEnd

Section "Uninstall"
  ; Removes program binaries and shortcuts only. User catalog data in %LOCALAPPDATA%\QuietShelf is preserved.
  Delete "$DESKTOP\QuietShelf.lnk"
  RMDir /r "$SMPROGRAMS\QuietShelf"
  RMDir /r "$INSTDIR"

  DeleteRegKey HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\QuietShelf"
  DeleteRegKey HKCU "Software\NetworkOptional\QuietShelf"
SectionEnd
