Unicode true
RequestExecutionLevel user
!include "MUI2.nsh"
!include "x64.nsh"
!define KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\DM-Launcher-x64"
Name "DM Launcher V1.0.1"
!ifdef DM_SIGNED
OutFile "..\artifacts\DM-Launcher-V1.0.1-Windows-x64-u1-signed-Setup.exe"
!else
OutFile "..\artifacts\DM-Launcher-V1.0.1-Windows-x64-u1-Setup.exe"
!endif
InstallDir "$LOCALAPPDATA\Programs\DM Launcher"
SetCompressor /SOLID lzma
SetCompressorDictSize 32
VIProductVersion "1.0.1.0"
VIAddVersionKey "ProductVersion" "1.0.1"
VIAddVersionKey "ProductName" "DM Launcher"
VIAddVersionKey "FileDescription" "DM Launcher 安装程序"
VIAddVersionKey "FileVersion" "1.0.1"
VIAddVersionKey "LegalCopyright" "DM Launcher"
!define MUI_ICON "..\src\DMLauncher\assets\dm.ico"
!define MUI_UNICON "..\src\DMLauncher\assets\dm.ico"
!define MUI_ABORTWARNING
!define MUI_WELCOMEPAGE_TEXT "欢迎安装 DM Launcher V1.0.1。$\r$\n$\r$\n可以选择安装盘和文件夹。首次启动游戏时将联网下载所需的游戏文件。$\r$\n$\r$\n请先退出正在运行的启动器。"
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_COMPONENTS
!define MUI_DIRECTORYPAGE_TEXT_TOP "选择程序安装位置，例如 D:\Games\DM Launcher。此处仅设置启动器的位置，游戏和存档目录单独管理。"
!define MUI_PAGE_CUSTOMFUNCTION_LEAVE VerifyDirectory
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\DMLauncher.exe"
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "SimpChinese"

Function .onInit
 ${IfNot} ${RunningX64}
 MessageBox MB_OK "需要 64 位 Windows。" /SD IDOK
 Abort
 ${EndIf}
 ReadRegStr $0 HKCU "${KEY}" "InstallLocation"
 StrCmp $0 "" done
 StrCpy $INSTDIR $0
 done:
FunctionEnd

Function VerifyDirectory
 ReadRegStr $0 HKCU "${KEY}" "InstallLocation"
 StrCmp $0 "" check
 StrCmp $0 $INSTDIR ok
 MessageBox MB_ICONEXCLAMATION|MB_OK "已安装在 $0。如需换盘，请先卸载原安装版。" /SD IDOK
 Abort
 check:
 IfFileExists "$INSTDIR\*.*" 0 ok
 FindFirst $1 $2 "$INSTDIR\*.*"
 loop:
 StrCmp $2 "" end
 StrCmp $2 "." next
 StrCmp $2 ".." next
 FindClose $1
 MessageBox MB_ICONEXCLAMATION|MB_OK "请选择空文件夹，避免覆盖已有文件。" /SD IDOK
 Abort
 next:
 FindNext $1 $2
 Goto loop
 end:
 FindClose $1
 ok:
FunctionEnd

Section "DM Launcher 主程序（必选）"
 SectionIn RO
 Call VerifyDirectory
 SetOutPath "$INSTDIR"
 !include "..\artifacts\setup-build-u1\install.nsh"
 SetOutPath "$INSTDIR"
 WriteUninstaller "$INSTDIR\Uninstall.exe"
 WriteRegStr HKCU "${KEY}" "DisplayName" "DM Launcher"
 WriteRegStr HKCU "${KEY}" "DisplayVersion" "1.0.1"
 WriteRegStr HKCU "${KEY}" "Publisher" "DM Launcher"
 WriteRegStr HKCU "${KEY}" "InstallLocation" "$INSTDIR"
 WriteRegStr HKCU "${KEY}" "DisplayIcon" "$INSTDIR\DMLauncher.exe"
 WriteRegStr HKCU "${KEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
 WriteRegDWORD HKCU "${KEY}" "NoModify" 1
 WriteRegDWORD HKCU "${KEY}" "NoRepair" 1
 CreateShortcut "$SMPROGRAMS\DM Launcher V1.0.1.lnk" "$INSTDIR\DMLauncher.exe"
SectionEnd
Section "创建桌面快捷方式"
 CreateShortcut "$DESKTOP\DM Launcher V1.0.1.lnk" "$INSTDIR\DMLauncher.exe"
SectionEnd

Section "Uninstall"
 ReadRegStr $0 HKCU "${KEY}" "InstallLocation"
 StrCmp $0 $INSTDIR +2
 Abort
 Delete "$DESKTOP\DM Launcher V1.0.1.lnk"
 Delete "$SMPROGRAMS\DM Launcher V1.0.1.lnk"
 !include "..\artifacts\setup-build-u1\remove.nsh"
 Delete "$INSTDIR\Uninstall.exe"
 DeleteRegKey HKCU "${KEY}"
 RMDir "$INSTDIR"
SectionEnd
