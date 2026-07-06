Unicode True
RequestExecutionLevel user

!include "MUI2.nsh"

!ifndef VERSION
  !define VERSION "0.1.1"
!endif
!ifndef SOURCE_DIR
  !error "SOURCE_DIR is required"
!endif
!ifndef OUTPUT_DIR
  !error "OUTPUT_DIR is required"
!endif

Name "DontBlink"
OutFile "${OUTPUT_DIR}\DontBlink-Setup-${VERSION}-win-x64.exe"
InstallDir "$LOCALAPPDATA\Programs\DontBlink"
InstallDirRegKey HKCU "Software\DontBlink" "InstallLocation"
BrandingText "DontBlink ${VERSION}"

!define MUI_ABORTWARNING
!define MUI_FINISHPAGE_RUN "$INSTDIR\DontBlink.App.exe"
!define MUI_FINISHPAGE_RUN_TEXT "安装完成后运行 DontBlink"

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_LICENSE "..\LICENSE"
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_COMPONENTS
!insertmacro MUI_UNPAGE_INSTFILES

!insertmacro MUI_LANGUAGE "SimpChinese"
!insertmacro MUI_LANGUAGE "English"

Function .onInit
  !insertmacro MUI_LANGDLL_DISPLAY
FunctionEnd

Function un.onInit
  !insertmacro MUI_UNGETLANGUAGE
FunctionEnd

Function .onVerifyInstDir
  ClearErrors
  CreateDirectory "$INSTDIR"
  FileOpen $0 "$INSTDIR\.dontblink-write-test" w
  IfErrors 0 writable
  MessageBox MB_ICONSTOP "所选目录无法由当前用户写入。请选择其他目录。$\r$\nThe selected directory is not writable by the current user."
  Abort
writable:
  FileWrite $0 "ok"
  FileClose $0
  Delete "$INSTDIR\.dontblink-write-test"
FunctionEnd

Section "DontBlink（必需）" SEC_MAIN
  SectionIn RO
  SetOutPath "$INSTDIR"
  File /r "${SOURCE_DIR}\*"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  WriteRegStr HKCU "Software\DontBlink" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\DontBlink" "DisplayName" "DontBlink"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\DontBlink" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\DontBlink" "Publisher" "DontBlink contributors"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\DontBlink" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  CreateDirectory "$SMPROGRAMS\DontBlink"
  CreateShortcut "$SMPROGRAMS\DontBlink\DontBlink.lnk" "$INSTDIR\DontBlink.App.exe"
  CreateShortcut "$SMPROGRAMS\DontBlink\卸载 DontBlink.lnk" "$INSTDIR\Uninstall.exe"
SectionEnd

Section /o "桌面快捷方式" SEC_DESKTOP
  CreateShortcut "$DESKTOP\DontBlink.lnk" "$INSTDIR\DontBlink.App.exe"
SectionEnd

Section "Uninstall"
  Delete "$DESKTOP\DontBlink.lnk"
  RMDir /r "$SMPROGRAMS\DontBlink"
  DeleteRegKey HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\DontBlink"
  DeleteRegKey HKCU "Software\Microsoft\Windows\CurrentVersion\Run\DontBlink"
  DeleteRegKey HKCU "Software\DontBlink"
  Delete "$INSTDIR\DontBlink.App.exe"
  Delete "$INSTDIR\LICENSE"
  Delete "$INSTDIR\NOTICE"
  Delete "$INSTDIR\README.md"
  Delete "$INSTDIR\RELEASE-NOTES.md"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
SectionEnd

Section /o "un.同时删除用户数据 data" un.SEC_DATA
  RMDir /r "$INSTDIR\data"
  RMDir "$INSTDIR"
SectionEnd
