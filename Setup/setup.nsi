; Vardombra Games - Project Anima setup. Made with NSIS (open source, zlib license).
; It copies files, makes shortcuts and lists itself with Windows' installed apps. It never goes online and never starts
; the tools or the game by itself. It only asks for admin if the person picks "Everyone on this PC".
; The game is not packed in here. Put Unreal's packaged "Windows" folder next to the finished .exe and it installs that too.
; The name of the dev's website that reports go to isn't in here either. It comes in report-site.txt, next to the .exe.
Unicode true
ManifestDPIAware true
ManifestSupportedOS Win10
CRCCheck force
SetCompressor /SOLID lzma
RequestExecutionLevel user
AllowRootDirInstall true   ; E:\ is fine to pick, it makes its own folder there
!include MUI2.nsh
!include LogicLib.nsh
!include FileFunc.nsh
!include TextFunc.nsh
!include WordFunc.nsh
!include WinVer.nsh
!include x64.nsh
!include nsDialogs.nsh
!include Sections.nsh

; ---- SETTINGS ----
!define NAME "Project Anima"
!define MAKER "Vardombra Games"
!define VERSION "1.0.0-alpha.15"
!define SHOWN "Alpha 1"
!define NUMBER "1.0.0.15"
!define EMAIL "vardombragames@proton.me"
!define KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\VardombraGames.ProjectAnima"

Name "${NAME}"
OutFile "${OUT}"
BrandingText "${SHOWN}, made ${MADE}"
ShowInstDetails show
ShowUninstDetails show
VIProductVersion "${NUMBER}"
VIAddVersionKey "ProductName" "${NAME}"
VIAddVersionKey "CompanyName" "${MAKER}"
VIAddVersionKey "LegalCopyright" "(c) 2026 ${MAKER}"
VIAddVersionKey "FileDescription" "${NAME} setup"
VIAddVersionKey "FileVersion" "${NUMBER}"
VIAddVersionKey "ProductVersion" "${SHOWN} (${VERSION})"

Var Everyone    ; 1 = everyone on this PC (admin), 0 = just this person
Var Restarted   ; 1 = this is the second start, after Windows asked for admin
Var Root        ; the folder that the shared parts below work in
Var OldDir      ; where it's installed already, or empty. Another folder picked means it moves.
Var OldGame     ; where the game is already, or empty
Var GameDir     ; where the game goes, or is
Var ToolsSize   ; in KB
Var WhereText   ; the line on top of the two folder pages
Var GameFrom    ; the packaged game next to this file, or empty
Var GameName    ; Unreal's name for it, like MyGame when the file is MyGame.exe
Var GameSize    ; in KB
Var List        ; the open list of game files
Var Bad         ; the first game file that didn't copy right
Var EndTitle    ; what the last page says
Var EndText
Var Made        ; how many shortcuts the play.txt gave
Var Open        ; the first program that's still open
Var Spot        ; scratch, for the parts that ${Locate} calls: it needs $0 to $9 for itself
Var Spot2
Var Spot3
Var PickMe
Var PickAll
Var Quiet       ; 1 = the music is muted
Var QuietBox
Var QuietWords
Var MeText
Var AllText
Var EndBox

; ---- PAGES ----
!define MUI_ICON "art/anima.ico"
!define MUI_UNICON "art/anima.ico"
!define MUI_HEADERIMAGE
!define MUI_HEADERIMAGE_RIGHT
!define MUI_HEADERIMAGE_BITMAP "look/none.bmp"
!define MUI_UI "look/modern.exe"
!define MUI_UI_HEADERIMAGE_RIGHT "look/modern_headerbmpr.exe"
!define MUI_UI_COMPONENTSPAGE_SMALLDESC "look/modern_smalldesc.exe"
!define MUI_BGCOLOR "070304"
!define MUI_TEXTCOLOR "EFE6D8"
!define MUI_LICENSEPAGE_BGCOLOR "190E0F"
!define MUI_INSTFILESPAGE_COLORS "EFE6D8 190E0F"
!define MUI_INSTFILESPAGE_PROGRESSBAR "smooth"
SetFont "Segoe UI" 9
!define MUI_ABORTWARNING
!define MUI_ABORTWARNING_TEXT "Stop installing ${NAME}?"
!define MUI_CUSTOMFUNCTION_GUIINIT WindowOpens
!define MUI_CUSTOMFUNCTION_UNGUIINIT un.DarkWindow
Page custom WelcomePage

!define MUI_PAGE_CUSTOMFUNCTION_PRE SkipIfRestarted
!define MUI_PAGE_HEADER_TEXT "The short version"
!define MUI_PAGE_HEADER_SUBTEXT "What it does, what it doesn't, and what you agree to."
!define MUI_LICENSEPAGE_TEXT_TOP "It's one page. Please read it."
!define MUI_LICENSEPAGE_TEXT_BOTTOM "Don't agree to anything you don't want to or don't understand. Pick Cancel and nothing happens."
!define MUI_PAGE_CUSTOMFUNCTION_SHOW DarkPage
!insertmacro MUI_PAGE_LICENSE "look/agree.rtf"

Page custom WhoPage WhoLeave

!define MUI_PAGE_HEADER_TEXT "What do you want?"
!define MUI_PAGE_HEADER_SUBTEXT "Untick anything you don't."
!define MUI_COMPONENTSPAGE_TEXT_TOP "Point at a line to see what it is."
!define MUI_COMPONENTSPAGE_SMALLDESC
!define MUI_INNERTEXT_COMPONENTS_DESCRIPTION_INFO "Nothing goes on your PC until you press Install."
!define MUI_COMPONENTSPAGE_TEXT_COMPLIST " "
!define MUI_PAGE_CUSTOMFUNCTION_SHOW DarkPage
!insertmacro MUI_PAGE_COMPONENTS

!define MUI_PAGE_CUSTOMFUNCTION_PRE BeforeFolder
!define MUI_PAGE_CUSTOMFUNCTION_SHOW FolderButton
!define MUI_PAGE_CUSTOMFUNCTION_LEAVE CheckFolder
!define MUI_PAGE_HEADER_TEXT "Where should the tester tools go?"
!define MUI_PAGE_HEADER_SUBTEXT "Not sure? Leave it as it is."
!define MUI_DIRECTORYPAGE_TEXT_TOP "$WhereText"
!insertmacro MUI_PAGE_DIRECTORY

; Only if the game came with this download. It's big, so it can go on another drive than the tools.
!define MUI_PAGE_CUSTOMFUNCTION_PRE BeforeGameFolder
!define MUI_PAGE_CUSTOMFUNCTION_SHOW DarkPage
!define MUI_PAGE_CUSTOMFUNCTION_LEAVE CheckGameFolder
!define MUI_PAGE_HEADER_TEXT "Where should the game go?"
!define MUI_PAGE_HEADER_SUBTEXT "It's big. A fast drive (SSD) with enough room is best."
!define MUI_DIRECTORYPAGE_TEXT_TOP "$WhereText"
!define MUI_DIRECTORYPAGE_VARIABLE $GameDir
!insertmacro MUI_PAGE_DIRECTORY

!define MUI_INSTFILESPAGE_FINISHHEADER_TEXT "It's on your PC"
!define MUI_INSTFILESPAGE_FINISHHEADER_SUBTEXT "Below is everything it did."
!define MUI_PAGE_CUSTOMFUNCTION_SHOW DarkPage
!insertmacro MUI_PAGE_INSTFILES

Page custom EndPage EndLeave

!define MUI_PAGE_CUSTOMFUNCTION_SHOW un.DarkPage
!define MUI_UNCONFIRMPAGE_TEXT_TOP "This takes off everything this setup put on your PC. Your game saves, and the reports on your desktop, stay. Notes you wrote in the tester tools go too, so send or copy them first."
!insertmacro MUI_UNPAGE_CONFIRM
!define MUI_PAGE_CUSTOMFUNCTION_SHOW un.DarkPage
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "English"
!include "look.nsh"

; ---- SHARED BY INSTALL AND UNINSTALL ----
!macro Shared UN
  ; Deletes only the files named in a list this setup wrote, then any folders that are empty after that.
  ; Anything else in there, like game saves, is left alone. Push the folder, then the name of the list in $Root\Setup.
  Function ${UN}RemoveListed
    Exch $1          ; list
    Exch
    Exch $0          ; folder
    Push $2
    Push $3
    Push $4
    Push $5
    StrCpy $5 0
    ClearErrors
    FileOpen $2 "$Root\Setup\$1" r
    ${IfNot} ${Errors}
      ${Do}
        ClearErrors
        FileReadUTF16LE $2 $3
        ${If} ${Errors}
          ${Break}
        ${EndIf}
        ${Do}
          StrCpy $4 $3 1 -1
          ${If} $4 == "$\r"
          ${OrIf} $4 == "$\n"
            StrCpy $3 $3 -1
          ${Else}
            ${Break}
          ${EndIf}
        ${Loop}
        ; Every line has to stay inside the folder.
        StrCpy $4 $3 1
        ${If} $3 == ""
        ${OrIf} $4 == "\"
        ${OrIf} $3 ${Contains} ":"
        ${OrIf} $3 ${Contains} ".."
        ${OrIf} $3 ${Contains} "*"
        ${OrIf} $3 ${Contains} "?"
        ${OrIf} $3 ${Contains} "/"
          ${Continue}
        ${EndIf}
        StrCpy $4 $3 1 -1
        ${If} $4 == "\"
          Push $3
          IntOp $5 $5 + 1
        ${Else}
          SetFileAttributes "$0\$3" NORMAL
          Delete "$0\$3"
        ${EndIf}
      ${Loop}
      FileClose $2
      ${DoWhile} $5 > 0
        Pop $3
        IntOp $5 $5 - 1
        RMDir "$0\$3"
      ${Loop}
      RMDir "$0"
      Delete "$Root\Setup\$1"
    ${EndIf}
    ClearErrors
    Pop $5
    Pop $4
    Pop $3
    Pop $2
    Pop $0
    Pop $1
  FunctionEnd

  ; Is any program in the folder still open? It never closes one, it asks the person to.
  Function ${UN}IsOpen
    SetFileAttributes "$R9" NORMAL
    ClearErrors
    FileOpen $Spot "$R9" a
    ${If} ${Errors}
      StrCpy $Open "$R7"
      Push "StopLocate"
    ${Else}
      FileClose $Spot
      Push ""
    ${EndIf}
  FunctionEnd
  Function ${UN}WaitUntilClosed
    ${Do}
      StrCpy $Open ""
      ${If} $OldGame != ""
      ${AndIf} ${FileExists} "$OldGame\*.*"
        ${Locate} "$OldGame" "/L=F /M=*.exe" "${UN}IsOpen"
      ${EndIf}
      ${If} $Open == ""
      ${AndIf} ${FileExists} "$Root\Tools\*.*"
        ${Locate} "$Root\Tools" "/L=F /M=*.exe" "${UN}IsOpen"
      ${EndIf}
      ${If} $Open == ""
      ${AndIf} ${FileExists} "$Root\Hardware Check\tools\*.*"
        ${Locate} "$Root\Hardware Check\tools" "/L=F /M=*.exe" "${UN}IsOpen"
      ${EndIf}
      ${If} $Open == ""
        ${Break}
      ${EndIf}
      ${If} ${Cmd} `MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION "$Open is still open.$\r$\n$\r$\nClose it, then pick Retry." /SD IDCANCEL IDCANCEL`
        SetErrorLevel 2
        Abort "Stopped, because $Open is still open. Nothing was changed."
      ${EndIf}
    ${Loop}
  FunctionEnd
  ; The first setup had two separate checks. The tester tools replaced them.
  Function ${UN}RemoveOldChecks
    Push "$Root\PC Check"
    Push "pc-check.txt"
    Call ${UN}RemoveListed
    ; The hardware check leaves these two behind if the PC restarted during a test.
    Delete "$Root\Hardware Check\test-notes\running.txt"
    Delete "$Root\Hardware Check\test-notes\memtest_vulkan.log"
    RMDir "$Root\Hardware Check\test-notes"
    Push "$Root\Hardware Check"
    Push "hardware-check.txt"
    Call ${UN}RemoveListed
    Delete "$SMPROGRAMS\${NAME}\PC Check.lnk"
    Delete "$SMPROGRAMS\${NAME}\Hardware Check.lnk"
    Delete "$DESKTOP\${NAME} PC Check.lnk"
    Delete "$DESKTOP\${NAME} Hardware Check.lnk"
    ClearErrors
  FunctionEnd
!macroend
!insertmacro Shared ""
!insertmacro Shared "un."

; ---- WHAT GETS INSTALLED ----
Section "-start"
  SetDetailsPrint both
  ; A silent install has no pages, so these two do the same: /TOOLS=folder and /GAME=folder
  ${If} ${Silent}
    ${GetParameters} $R0
    ClearErrors
    ${GetOptions} "$R0" "/TOOLS=" $R1
    ${IfNot} ${Errors}
      StrCpy $INSTDIR $R1
    ${EndIf}
    ClearErrors
    ${GetOptions} "$R0" "/GAME=" $R1
    ${IfNot} ${Errors}
      StrCpy $GameDir $R1
    ${EndIf}
  ${EndIf}
  Call OwnFolder   ; again, because Windows gives the typed text back after the folder pages
  Call OwnGameFolder
  StrCpy $Root $INSTDIR
  ${If} $OldDir != ""
    StrCpy $Root $OldDir
  ${EndIf}
  Call WaitUntilClosed
  Call RemoveOldChecks
  StrCpy $Root $INSTDIR
  SetOutPath "$INSTDIR\Setup"
  ; Moving the tools? The list of the game's files comes along. The old place is cleared at the end, once this worked.
  ${If} $OldDir != ""
  ${AndIf} $OldDir != $INSTDIR
    CopyFiles /SILENT "$OldDir\Setup\game.txt" "$INSTDIR\Setup\game.txt"
    ClearErrors
  ${EndIf}
SectionEnd

Section "The game" SecGame
  ${If} $GameFrom == ""
    Goto done
  ${EndIf}
  DetailPrint "Copying the game. A big one can take a few minutes."
  ${If} $GameDir == $OldGame
  ${OrIf} $OldGame == ""
    ; Takes off the old build first, so no old pieces mix with the new one. Saves aren't on the list, so they stay.
    Push "$GameDir"
    Push "game.txt"
    Call RemoveListed
  ${Else}
    ; It moves. The old one only goes after the new one arrived.
    Delete "$INSTDIR\Setup\game-old.txt"
    Rename "$INSTDIR\Setup\game.txt" "$INSTDIR\Setup\game-old.txt"
  ${EndIf}
  ; The list is written before the copying, so a half copied game can be taken off too.
  ClearErrors
  FileOpen $List "$INSTDIR\Setup\game.txt" w
  FileWriteUTF16LE /BOM $List ""
  ${Locate} "$GameFrom" "/L=FD" "ListFile"
  FileClose $List
  CreateDirectory "$GameDir"
  ; Unreal's own folder is copied piece by piece, to leave out Saved: that's the dev's own saves and logs.
  StrCpy $R0 "$GameFrom"
  StrCpy $R1 "$GameDir"
  StrCpy $R2 "$GameName"
  Call CopyInside
  CreateDirectory "$GameDir\$GameName"
  StrCpy $R0 "$GameFrom\$GameName"
  StrCpy $R1 "$GameDir\$GameName"
  StrCpy $R2 "Saved"
  Call CopyInside
  DetailPrint "Checking that every file arrived."
  StrCpy $Bad ""
  ${Locate} "$GameFrom" "/L=F" "CheckFile"
  ${If} $Bad != ""
    DetailPrint "This one didn't arrive right: $Bad"
    Push "$GameDir"
    Push "game.txt"
    Call RemoveListed
    StrCpy $GameDir ""
    ${If} ${FileExists} "$INSTDIR\Setup\game-old.txt"
      Rename "$INSTDIR\Setup\game-old.txt" "$INSTDIR\Setup\game.txt"
      StrCpy $GameDir $OldGame
    ${EndIf}
    SetErrorLevel 3
    StrCpy $EndTitle "Almost. The game isn't on yet."
    StrCpy $EndText "The game didn't copy right, so it was taken off again. The rest is in your Start menu, under ${NAME}.$\r$\n$\r$\nUsually the drive is full. Make some room and start the setup again. Still stuck? Tell the dev: ${EMAIL}"
    MessageBox MB_ICONEXCLAMATION "The game didn't copy right, so it was taken off again. The rest still gets installed.$\r$\n$\r$\nUsually the drive is full. Make some room and start the setup again." /SD IDOK
  ${ElseIf} $OldGame != ""
  ${AndIf} $GameDir != $OldGame
    ; Saves come along as a copy. The old ones stay where they are, because nobody's progress gets deleted here.
    ${If} ${FileExists} "$OldGame\$GameName\Saved\*.*"
    ${AndIfNot} ${FileExists} "$GameDir\$GameName\Saved\*.*"
      DetailPrint "Copying your saves to the new place. The old ones stay too."
      CopyFiles /SILENT "$OldGame\$GameName\Saved" "$GameDir\$GameName"
    ${EndIf}
    DetailPrint "Taking the game off its old place."
    Push "$OldGame"
    Push "game-old.txt"
    Call RemoveListed
  ${EndIf}
  done:
SectionEnd

!include kit.nsh

Section /o "Desktop shortcuts" SecDesk
  Push 1
  Call MakeShortcuts
SectionEnd

; Only offered with admin, and only if Unreal put it in the build.
Section /o "Windows parts the game needs" SecParts
  ${If} $Everyone = 1
  ${AndIf} $GameDir != ""
  ${AndIf} ${FileExists} "$GameDir\Engine\Extras\Redist\en-us\UEPrereqSetup_x64.exe"
    DetailPrint "Installing the Windows parts the game needs."
    ExecWait '"$GameDir\Engine\Extras\Redist\en-us\UEPrereqSetup_x64.exe" /passive /norestart' $0
    DetailPrint "Finished with code $0."
  ${EndIf}
SectionEnd

Section "-finish"
  ; If the tools moved, their old place gets cleared now. Only what this setup put there.
  ${If} $OldDir != ""
  ${AndIf} $OldDir != $INSTDIR
    DetailPrint "Clearing the old place: $OldDir"
    !macro Bring FILE
      ${IfNot} ${FileExists} "$INSTDIR\${FILE}"
      ${AndIf} ${FileExists} "$OldDir\${FILE}"
        CopyFiles /SILENT "$OldDir\${FILE}" "$INSTDIR\${FILE}"
      ${EndIf}
      Delete "$OldDir\${FILE}"
    !macroend
    !insertmacro Bring "report-site.txt"
    Delete "$OldDir\drop-box.txt"
    Delete "$OldDir\friends.txt"
    StrCpy $Root $OldDir
    Push "$OldDir\Tools"
    Push "tools.txt"
    Call RemoveListed
    StrCpy $Root $INSTDIR
    Delete "$OldDir\Setup\game.txt"
    Delete "$OldDir\Setup\game-place.txt"
    Delete "$OldDir\Setup\anima.ico"
    RMDir "$OldDir\Setup"
    Delete "$OldDir\Uninstall.exe"
    RMDir "$OldDir"
  ${EndIf}
  ; Where the game is. The registry line is for this setup, the little file is for the tester tools.
  Delete "$INSTDIR\Setup\game-place.txt"
  ${IfNot} ${FileExists} "$GameDir\*.exe"
    StrCpy $GameDir ""
  ${ElseIf} $GameDir != "$INSTDIR\Game"
    FileOpen $0 "$INSTDIR\Setup\game-place.txt" w
    FileWriteUTF16LE /BOM $0 "$GameDir"
    FileClose $0
  ${EndIf}
  ClearErrors
  Push 0
  Call MakeShortcuts
  ${If} $OldDir != ""
  ${AndIf} ${FileExists} "$DESKTOP\${NAME} Tester Tools.lnk"
    Push 1   ; so the ones on the desktop still open the right folder
    Call MakeShortcuts
  ${EndIf}
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  CreateShortcut "$SMPROGRAMS\${NAME}\Uninstall ${NAME}.lnk" "$INSTDIR\Uninstall.exe"
  ${GetSize} "$INSTDIR" "/S=0K" $0 $1 $2
  ${If} $GameDir != ""
  ${AndIf} $GameDir != "$INSTDIR\Game"
    ${GetSize} "$GameDir" "/S=0K" $3 $1 $2
    IntOp $0 $0 + $3
  ${EndIf}
  !macro Entry ROOT
    WriteRegStr ${ROOT} "${KEY}" "DisplayName" "${NAME}"
    WriteRegStr ${ROOT} "${KEY}" "Publisher" "${MAKER}"
    WriteRegStr ${ROOT} "${KEY}" "DisplayVersion" "${SHOWN} (${VERSION})"
    WriteRegStr ${ROOT} "${KEY}" "DisplayIcon" "$INSTDIR\Uninstall.exe"
    WriteRegStr ${ROOT} "${KEY}" "InstallLocation" "$INSTDIR"
    WriteRegStr ${ROOT} "${KEY}" "GameLocation" "$GameDir"
    WriteRegStr ${ROOT} "${KEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
    WriteRegStr ${ROOT} "${KEY}" "QuietUninstallString" '"$INSTDIR\Uninstall.exe" /S'
    WriteRegDWORD ${ROOT} "${KEY}" "EstimatedSize" $0
    WriteRegDWORD ${ROOT} "${KEY}" "NoModify" 1
    WriteRegDWORD ${ROOT} "${KEY}" "NoRepair" 1
  !macroend
  ${If} $Everyone = 1
    !insertmacro Entry HKLM
  ${Else}
    !insertmacro Entry HKCU
  ${EndIf}
SectionEnd

!insertmacro MUI_FUNCTION_DESCRIPTION_BEGIN
  !insertmacro MUI_DESCRIPTION_TEXT ${SecGame} "The test build of the game. Greyed out means it didn't come with this download."
  !insertmacro MUI_DESCRIPTION_TEXT ${SecTools} "One app: checks your PC, finds weak parts and sends your report. It asks before every step."
  !insertmacro MUI_DESCRIPTION_TEXT ${SecDesk} "Puts an icon on your desktop for each thing you picked."
  !insertmacro MUI_DESCRIPTION_TEXT ${SecParts} "Microsoft files that Unreal games use. Not needed if other Unreal games run fine."
!insertmacro MUI_FUNCTION_DESCRIPTION_END

; ---- START ----
Function .onInit
  SetRegView 64
  ${IfNot} ${AtLeastWin10}
  ${OrIfNot} ${RunningX64}
    MessageBox MB_ICONSTOP "${NAME} needs 64-bit Windows 10 or newer." /SD IDOK
    Quit
  ${EndIf}
  ; Opened from inside a zip, only this one file gets taken out, and the game next to it would be missed.
  ${If} "$EXEDIR" ${Contains} "\Temp\"
    ${If} "$EXEDIR" ${Contains} ".zip"
    ${OrIf} "$EXEDIR" ${Contains} "\Temp\7z"
    ${OrIf} "$EXEDIR" ${Contains} "\Temp\Rar$$"
      MessageBox MB_ICONEXCLAMATION "Unzip it first!$\r$\n$\r$\n1. Right-click the zip and pick Extract All.$\r$\n2. Open the new folder and start the setup from there." /SD IDOK
      Quit
    ${EndIf}
  ${EndIf}
  StrCpy $Everyone 0
  StrCpy $Restarted 0
  StrCpy $Quiet 0
  ${GetParameters} $R0
  ClearErrors
  ${GetOptions} "$R0" "/QUIET" $R1
  ${IfNot} ${Errors}
    StrCpy $Quiet 1
  ${EndIf}
  ClearErrors
  ${GetOptions} "$R0" "/EVERYONE" $R1
  ${IfNot} ${Errors}
    Call IsAdmin
    Pop $0
    ${If} $0 = 0
      MessageBox MB_ICONSTOP "Windows didn't give this admin, so it can't install for everyone.$\r$\n$\r$\nStart the setup again and pick Just me." /SD IDOK
      Quit
    ${EndIf}
    StrCpy $Everyone 1
    StrCpy $Restarted 1
  ${EndIf}
  StrCpy $EndTitle "All set!"
  StrCpy $EndText "Everything is in your Start menu, under ${NAME}.$\r$\n$\r$\nNew here? Open the Tester Tools and start at the top. Every step says what it does before you say yes.$\r$\n$\r$\nThank you for helping!"
  SectionGetSize ${SecTools} $ToolsSize
  Call FindGame
  Call SetPlace
FunctionEnd

Function IsAdmin
  UserInfo::GetAccountType
  Pop $0
  ${If} $0 == "Admin"
    Push 1
  ${Else}
    Push 0
  ${EndIf}
FunctionEnd

; Sets the folder for "Just me" or "Everyone", and reuses the folder of an earlier install.
Function SetPlace
  ${If} $Everyone = 1
    SetShellVarContext all
    ReadRegStr $0 HKLM "${KEY}" "InstallLocation"
    ReadRegStr $2 HKLM "${KEY}" "GameLocation"
    StrCpy $1 "$PROGRAMFILES64\${NAME}"
  ${Else}
    SetShellVarContext current
    ReadRegStr $0 HKCU "${KEY}" "InstallLocation"
    ReadRegStr $2 HKCU "${KEY}" "GameLocation"
    StrCpy $1 "$LOCALAPPDATA\Programs\${NAME}"
  ${EndIf}
  StrCpy $OldDir ""
  StrCpy $OldGame ""
  ${If} $0 != ""
  ${AndIf} ${FileExists} "$0\Uninstall.exe"
    StrCpy $OldDir $0
    StrCpy $INSTDIR $0
    ${If} $2 == ""
      StrCpy $2 "$0\Game"
    ${EndIf}
    ${If} ${FileExists} "$2\*.exe"
      StrCpy $OldGame $2
    ${EndIf}
  ${ElseIf} $INSTDIR == ""
    StrCpy $INSTDIR $1
  ${EndIf}
  StrCpy $GameDir $OldGame
  ; The game line: greyed out if there's no game next to this file.
  ${If} $GameFrom == ""
    SectionSetText ${SecGame} "The game (not in this download)"
    SectionSetFlags ${SecGame} ${SF_RO}
    SectionSetSize ${SecGame} 0
  ${Else}
    SectionSetText ${SecGame} "The game"
    SectionSetFlags ${SecGame} ${SF_SELECTED}
    SectionSetSize ${SecGame} $GameSize
  ${EndIf}
  ${If} $Everyone = 1
  ${AndIf} $GameFrom != ""
  ${AndIf} ${FileExists} "$GameFrom\Engine\Extras\Redist\en-us\UEPrereqSetup_x64.exe"
    SectionSetText ${SecParts} "Windows parts the game needs"
    SectionSetFlags ${SecParts} ${SF_SELECTED}
  ${Else}
    SectionSetText ${SecParts} ""
    SectionSetFlags ${SecParts} 0
  ${EndIf}
FunctionEnd

; Looks for Unreal's packaged folder next to this file: Name.exe, with its files in Name\Content\Paks.
Function FindGame
  StrCpy $GameFrom ""
  StrCpy $GameSize 0
  StrCpy $R0 "$EXEDIR\Windows"
  Call TryGame
  ${If} $GameFrom == ""
    StrCpy $R0 "$EXEDIR\Game"
    Call TryGame
  ${EndIf}
  ${If} $GameFrom != ""
    ${GetSize} "$GameFrom" "/S=0K" $GameSize $0 $1
  ${EndIf}
FunctionEnd
Function TryGame
  FindFirst $0 $1 "$R0\*.exe"
  ${DoWhile} $1 != ""
    StrCpy $2 $1 -4
    ${If} ${FileExists} "$R0\$2\Content\Paks\*.*"
      StrCpy $GameFrom $R0
      StrCpy $GameName $2
      ${Break}
    ${EndIf}
    FindNext $0 $1
  ${Loop}
  FindClose $0
FunctionEnd

; ---- THE DEV'S OWN LITTLE FILE ----
; report-site.txt has the name of the website that reports go to, on one line, like name.example.com. Without it, the tools save the report instead of sending it.
; It only comes with the dev's private download, never with the public one.
; Versions before Alpha 1.1 had a drop-box.txt, for the dev's Google Drive, and a friends.txt with nicknames. Those get taken off.
Function CopyLittleFiles
  !macro Little FILE
    ${If} ${FileExists} "$EXEDIR\${FILE}"
      SetFileAttributes "$INSTDIR\${FILE}" NORMAL
      CopyFiles /SILENT "$EXEDIR\${FILE}" "$INSTDIR\${FILE}"
    ${EndIf}
  !macroend
  !insertmacro Little "report-site.txt"
  Delete "$INSTDIR\drop-box.txt"
  Delete "$INSTDIR\friends.txt"
  ClearErrors
FunctionEnd

; ---- MUSIC ----
; Plays music.wav if there is one next to this file: quiet, in the background, and never in a silent install.
; Windows plays the file by itself, over and over.
Function WindowOpens
  Call DarkWindow
  ${If} $Quiet == 0
    Call PlayMusic
  ${EndIf}
FunctionEnd
Function PlayMusic
  ; A file, looping, in the background, and no beep if it fails.
  ${If} ${FileExists} "$EXEDIR\music.wav"
    System::Call 'winmm::PlaySoundW(w "$EXEDIR\music.wav", p 0, i 0x2000B)'
  ${EndIf}
FunctionEnd
Function StopMusic
  System::Call 'winmm::PlaySoundW(p 0, p 0, i 0)'
FunctionEnd
Function .onGUIEnd
  Call StopMusic
  Call DropLetters
FunctionEnd

; The mute box is on the first page, the "Who is it for?" page and the last page, and it remembers.
Function MuteBox
  ${IfNot} ${FileExists} "$EXEDIR\music.wav"
    ShowWindow $QuietBox ${SW_HIDE}
    ShowWindow $QuietWords ${SW_HIDE}
  ${EndIf}
  ${If} $Quiet == 1
    ${NSD_Check} $QuietBox
  ${EndIf}
  ${NSD_OnClick} $QuietBox MuteClick
FunctionEnd
; A click on the words next to a box counts as a click on the box.
Function MuteWords
  Pop $0
  SendMessage $QuietBox ${BM_CLICK} 0 0
FunctionEnd
Function MeWords
  Pop $0
  SendMessage $PickMe ${BM_CLICK} 0 0
FunctionEnd
Function AllWords
  Pop $0
  SendMessage $PickAll ${BM_CLICK} 0 0
FunctionEnd
Function EndWords
  Pop $0
  SendMessage $EndBox ${BM_CLICK} 0 0
FunctionEnd
Function MuteClick
  Pop $0
  ${NSD_GetState} $0 $1
  ${If} $1 = ${BST_CHECKED}
    StrCpy $Quiet 1
    Call StopMusic
  ${Else}
    StrCpy $Quiet 0
    Call PlayMusic
  ${EndIf}
FunctionEnd
; ---- THE FIRST AND THE LAST PAGE ----
; Push the page's window first: the title and the text under the logo.
!macro BigText TITLE TEXT
  ${NSD_CreateLabel} 0 0 172u 24u "${TITLE}"
  Pop $2
  SendMessage $2 ${WM_SETFONT} $BigLetters 1
  ${NSD_CreateLabel} 0 27u 172u 104u "${TEXT}"
  Pop $3
!macroend
Function WelcomePage
  Call SkipIfRestarted
  Call FullPage
  !insertmacro BigText "Thanks for helping test it" "This puts the tester tools on your PC, and the game too if it came with this download.$\r$\n$\r$\nNothing starts by itself. The tools only read or test your PC after you open them and say yes.$\r$\n$\r$\nChange your mind later? Uninstall it like any other app.$\r$\n$\r$\nQuestions? ${EMAIL}"
  !insertmacro DarkBox Checkbox $QuietBox $QuietWords 0 150 100 "Mute the music" MuteWords
  Push $1
  Call Darken
  Call MuteBox
  Call ShowFullPage
FunctionEnd
Function EndPage
  Call FullPage
  !insertmacro BigText "$EndTitle" "$EndText"
  !insertmacro DarkBox Checkbox $EndBox $0 0 135 150 "Show me the shortcuts" EndWords
  ${NSD_Check} $EndBox
  !insertmacro DarkBox Checkbox $QuietBox $QuietWords 0 150 100 "Mute the music" MuteWords
  Push $1
  Call Darken
  Call MuteBox
  SendMessage $mui.Button.Next ${WM_SETTEXT} 0 "STR:Finish"
  Call ShowFullPage
FunctionEnd
Function EndLeave
  ${NSD_GetState} $EndBox $0
  ${If} $0 = ${BST_CHECKED}
    Call ShowShortcuts
  ${EndIf}
FunctionEnd

Function SkipIfRestarted
  ${If} $Restarted = 1
    Abort
  ${EndIf}
FunctionEnd

Function WhoPage
  Call SkipIfRestarted
  !insertmacro MUI_HEADER_TEXT "Who is it for?" "Both work the same once it's installed."
  nsDialogs::Create 1018
  Pop $0
  StrCpy $4 $0
  !insertmacro DarkBox RadioButton $PickMe $MeText 0 2 320 "Just me (no admin, easiest)" MeWords
  SendMessage $MeText ${WM_SETFONT} $BoldLetters 1
  ${NSD_CreateLabel} 13u 14u 338u 22u "Only shows up for you. Windows won't ask for a password or permission. Not sure? Pick this one."
  Pop $0
  !insertmacro DarkBox RadioButton $PickAll $AllText 0 46 320 "Everyone on this PC (needs admin)" AllWords
  SendMessage $AllText ${WM_SETFONT} $BoldLetters 1
  ${NSD_CreateLabel} 13u 58u 338u 32u "Usually goes in Program Files, for every account on this PC. Windows will ask for permission and say 'Unknown publisher'. That's normal for a small dev."
  Pop $0
  ${NSD_CreateLabel} 0 102u 352u 22u "Whichever you pick, the tester tools run without admin. Only their Look deeper tick box asks for it, and that one is off until you tick it."
  Pop $0
  ReadRegStr $0 HKLM "${KEY}" "InstallLocation"
  ${If} $0 != ""
    ${NSD_Check} $PickAll
  ${Else}
    ${NSD_Check} $PickMe
  ${EndIf}
  ${NSD_OnClick} $PickMe WhoShield
  ${NSD_OnClick} $PickAll WhoShield
  Push $PickMe
  Call WhoShield
  !insertmacro DarkBox Checkbox $QuietBox $QuietWords 0 150 100 "Mute the music" MuteWords
  Push $4
  Call Darken
  Call MuteBox
  nsDialogs::Show
FunctionEnd

; Shows Windows' little shield on the Next button when it's going to ask for admin.
Function WhoShield
  Pop $0
  ${NSD_GetState} $PickAll $0
  GetDlgItem $1 $HWNDPARENT 1
  ${If} $0 = ${BST_CHECKED}
    SendMessage $1 0x160C 0 1
  ${Else}
    SendMessage $1 0x160C 0 0
  ${EndIf}
FunctionEnd

Function WhoLeave
  GetDlgItem $1 $HWNDPARENT 1
  SendMessage $1 0x160C 0 0
  ${NSD_GetState} $PickAll $0
  ${If} $0 = ${BST_CHECKED}
    ReadRegStr $1 HKCU "${KEY}" "InstallLocation"
    ${If} $1 != ""
    ${AndIf} ${FileExists} "$1\Uninstall.exe"
      MessageBox MB_ICONINFORMATION "It's already installed for just you.$\r$\n$\r$\nPick Just me to update that one. To switch, uninstall it first."
      Abort
    ${EndIf}
    Call IsAdmin
    Pop $0
    ${If} $0 = 0
      ; Starts this same file again with admin. The new window carries on from here.
      ClearErrors
      ${If} $Quiet == 1
        ExecShell "runas" "$EXEPATH" "/EVERYONE /QUIET"
      ${Else}
        ExecShell "runas" "$EXEPATH" "/EVERYONE"
      ${EndIf}
      ${If} ${Errors}
        MessageBox MB_ICONINFORMATION "Windows didn't get a yes for admin, so nothing happened.$\r$\n$\r$\nTry again, or pick Just me."
        Abort
      ${EndIf}
      Quit
    ${EndIf}
    StrCpy $Everyone 1
  ${Else}
    ReadRegStr $1 HKLM "${KEY}" "InstallLocation"
    ${If} $1 != ""
    ${AndIf} ${FileExists} "$1\Uninstall.exe"
      MessageBox MB_ICONINFORMATION "It's already installed for everyone on this PC.$\r$\n$\r$\nPick Everyone to update that one. To switch, uninstall it first."
      Abort
    ${EndIf}
    StrCpy $Everyone 0
  ${EndIf}
  StrCpy $INSTDIR ""
  Call SetPlace
FunctionEnd

; ---- PAGES: THE TWO FOLDERS ----
; Each page only counts its own part, so a full drive for the game doesn't get in the way of the tools.
Function BeforeFolder
  ${IfNot} ${SectionIsSelected} ${SecTools}
  ${AndIf} $OldDir != ""
    Abort   ; nothing new to put anywhere
  ${EndIf}
  SectionSetSize ${SecGame} 0
  SectionSetSize ${SecTools} $ToolsSize
  ${If} $OldGame == ""
    StrCpy $GameDir ""   ; back from the next page, so that one starts over
  ${EndIf}
  StrCpy $WhereText "It makes its own ${NAME} folder in the place you pick. Pick another drive if this one is getting full."
  ${If} $OldDir != ""
    StrCpy $WhereText "They're already here. Leave it as it is to update them, or pick another place to move them there."
  ${EndIf}
FunctionEnd
; Without a game this is the last question, so the button has to say Install and not Next.
Function FolderButton
  Call DarkPage
  ${If} $GameFrom == ""
  ${OrIfNot} ${SectionIsSelected} ${SecGame}
    GetDlgItem $0 $HWNDPARENT 1
    SendMessage $0 ${WM_SETTEXT} 0 "STR:$(^InstallBtn)"
  ${EndIf}
FunctionEnd
Function BeforeGameFolder
  ${If} $GameFrom == ""
  ${OrIfNot} ${SectionIsSelected} ${SecGame}
    StrCpy $GameDir $OldGame
    Abort
  ${EndIf}
  Call OwnFolder   ; Windows gave the typed text back, without our own folder on the end
  SectionSetSize ${SecTools} 0
  StrCpy $0 $GameSize
  StrCpy $WhereText "It makes its own ${NAME} Game folder in the place you pick. It can be on another drive than the tools."
  ${If} $OldGame != ""
    StrCpy $WhereText "It's already here. Leave it as it is to update it, or pick another place to move it there. Your saves come along."
    ; An update takes the old build off first, so it needs less room.
    ${GetSize} "$OldGame" "/S=0K" $1 $2 $3
    IntOp $0 $0 - $1
    ${If} $0 < 0
      StrCpy $0 0
    ${EndIf}
  ${ElseIf} $GameDir == ""
    StrCpy $GameDir "$INSTDIR\Game"
  ${EndIf}
  SectionSetSize ${SecGame} $0
FunctionEnd
Function CheckGameFolder
  Call OwnGameFolder
  ${If} $GameDir != $OldGame
    ${If} ${FileExists} "$GameDir\*.exe"
      MessageBox MB_ICONEXCLAMATION "There is already a program in$\r$\n$GameDir$\r$\n$\r$\nPick another folder, so nothing of yours gets mixed up."
      Abort
    ${EndIf}
    ; Is there room for all of it? In MB, because NSIS can't count higher than 2 TB in KB.
    StrCpy $1 "$GameDir" 3
    ClearErrors
    ${DriveSpace} "$1" "/D=F /S=M" $2
    IntOp $3 $GameSize / 1024
    IntOp $3 $3 + 100
    ${IfNot} ${Errors}
    ${AndIf} $2 < $3
      MessageBox MB_ICONEXCLAMATION "There isn't enough room on $1$\r$\n$\r$\nThe game needs $3 MB and $2 MB is free. Pick another drive, or make some room."
      Abort
    ${EndIf}
  ${EndIf}
  Push "$GameDir"
  Call CanWrite
FunctionEnd
; The game always gets its own folder too.
Function OwnGameFolder
  ${If} $GameDir == ""
    StrCpy $GameDir "$INSTDIR\Game"
  ${EndIf}
  StrCpy $0 $GameDir 1 -1
  ${If} $0 == "\"
    StrCpy $GameDir $GameDir -1
  ${EndIf}
  ${GetFileName} "$GameDir" $0
  ${If} $GameDir != $OldGame
  ${AndIf} $GameDir != "$INSTDIR\Game"
  ${AndIf} $0 != "${NAME} Game"
    StrCpy $GameDir "$GameDir\${NAME} Game"
  ${EndIf}
FunctionEnd

; Always its own folder, so its files never mix with someone's own.
Function OwnFolder
  StrCpy $0 $INSTDIR 1 -1
  ${If} $0 == "\"
    StrCpy $INSTDIR $INSTDIR -1
  ${EndIf}
  ${GetFileName} "$INSTDIR" $0
  ${If} $0 != "${NAME}"
    StrCpy $INSTDIR "$INSTDIR\${NAME}"
  ${EndIf}
FunctionEnd
Function CheckFolder
  Call OwnFolder
  ${IfNot} ${FileExists} "$INSTDIR\Uninstall.exe"
    ${If} ${FileExists} "$INSTDIR\Game\*.exe"   ; only saves left from an earlier install are fine
    ${OrIf} ${FileExists} "$INSTDIR\Tools\*.*"
    ${OrIf} ${FileExists} "$INSTDIR\PC Check\*.*"
    ${OrIf} ${FileExists} "$INSTDIR\Hardware Check\*.*"
    ${OrIf} ${FileExists} "$INSTDIR\Setup\*.*"
      MessageBox MB_ICONEXCLAMATION "There are already files in$\r$\n$INSTDIR$\r$\n$\r$\nPick another folder, so nothing of yours gets mixed up."
      Abort
    ${EndIf}
  ${EndIf}
  Push "$INSTDIR"
  Call CanWrite
FunctionEnd
; Can it write there? If not, the person stays on the page. Push the folder.
Function CanWrite
  Pop $2
  StrCpy $1 0
  ${IfNot} ${FileExists} "$2\*.*"
    StrCpy $1 1
  ${EndIf}
  ClearErrors
  CreateDirectory "$2"
  FileOpen $0 "$2\write-test.tmp" w
  ${If} ${Errors}
    ${If} $1 = 1
      RMDir "$2"
    ${EndIf}
    ${If} $Everyone = 1
      MessageBox MB_ICONEXCLAMATION "Windows won't let it save there. Pick another folder."
    ${Else}
      MessageBox MB_ICONEXCLAMATION "Windows won't let it save there without admin.$\r$\n$\r$\nPick another folder, or go back and pick Everyone on this PC."
    ${EndIf}
    Abort
  ${EndIf}
  FileClose $0
  Delete "$2\write-test.tmp"
  ${If} $1 = 1
    RMDir "$2"
  ${EndIf}
FunctionEnd

; ---- COPYING THE GAME ----
; $R9 is the file or folder that Locate found. $Spot becomes its place inside the game folder.
!macro Inside
  StrLen $Spot2 "$GameFrom\"
  StrCpy $Spot "$R9" "" $Spot2
  StrLen $Spot2 "$GameName\Saved"
  StrCpy $Spot2 "$Spot" $Spot2
!macroend
Function ListFile
  !insertmacro Inside
  ${If} $Spot2 != "$GameName\Saved"
    ${If} $R6 == ""
      FileWriteUTF16LE $List "$Spot\$\r$\n"
    ${Else}
      FileWriteUTF16LE $List "$Spot$\r$\n"
    ${EndIf}
  ${EndIf}
  Push ""
FunctionEnd
Function CheckFile
  !insertmacro Inside
  ${If} $Spot2 == "$GameName\Saved"
    Push ""
    Return
  ${EndIf}
  Push "$R9"
  Call BigSize
  Pop $Spot2
  Push "$GameDir\$Spot"
  Call BigSize
  Pop $Spot3
  ${If} $Spot2 != $Spot3
    StrCpy $Bad "$Spot"
    Push "StopLocate"
  ${Else}
    Push ""
  ${EndIf}
FunctionEnd
; Size as text. Works for files over 4 GB, which NSIS can't count by itself.
Function BigSize
  Exch $4
  Push $5
  Push $6
  System::Call '*(&i36)p.r5'
  System::Call 'kernel32::GetFileAttributesExW(w r4, i 0, p r5)i.r6'
  ${If} $6 = 0
    StrCpy $4 "missing $4"
  ${Else}
    System::Call '*$5(&i28,i.r4,i.r6)'
    StrCpy $4 "$4 $6"
  ${EndIf}
  System::Free $5
  Pop $6
  Pop $5
  Exch $4
FunctionEnd
; Copies everything in $R0 to $R1, except the one named $R2. Big games show Windows' own copy window.
Function CopyInside
  FindFirst $0 $1 "$R0\*.*"
  ${DoWhile} $1 != ""
    ${If} $1 != "."
    ${AndIf} $1 != ".."
    ${AndIf} $1 != "$R2"
      ${If} ${Silent}
        CopyFiles /SILENT "$R0\$1" "$R1"
      ${Else}
        CopyFiles "$R0\$1" "$R1"
      ${EndIf}
    ${EndIf}
    FindNext $0 $1
  ${Loop}
  FindClose $0
  ClearErrors
FunctionEnd

; ---- SHORTCUTS ----
!macro Shortcut WHERE LINK TARGET FOLDER ICON
  ${If} ${FileExists} "${TARGET}"
    SetOutPath "${FOLDER}"
    CreateShortcut "${WHERE}\${LINK}.lnk" "${TARGET}" "" "${ICON}"
  ${EndIf}
!macroend
; Push 1 for the desktop, 0 for the Start menu.
Function MakeShortcuts
  Exch $0
  Push $1
  Push $2
  ; The game's name comes from its folder, so it's still right if this run didn't bring a new build.
  StrCpy $1 ""
  ${If} $GameDir != ""
    FindFirst $2 $1 "$GameDir\*.exe"
    FindClose $2
  ${EndIf}
  ${If} $0 = 1
    ${If} $1 != ""
    ${AndIfNot} ${FileExists} "$GameDir\play.txt"
      !insertmacro Shortcut "$DESKTOP" "${NAME}" "$GameDir\$1" "$GameDir" "$GameDir\$1"
    ${EndIf}
    !insertmacro Shortcut "$DESKTOP" "${NAME} Tester Tools" "$INSTDIR\Tools\ProjectAnimaTools.exe" "$INSTDIR\Tools" "$INSTDIR\Setup\anima.ico"
  ${Else}
    CreateDirectory "$SMPROGRAMS\${NAME}"
    Delete "$SMPROGRAMS\${NAME}\Play ${NAME}*.lnk"   ; from the last build
    StrCpy $Made 0
    ${If} $1 != ""
    ${AndIf} ${FileExists} "$GameDir\play.txt"
      Call MakePlayShortcuts
    ${EndIf}
    ${If} $1 != ""
    ${AndIf} $Made = 0
      !insertmacro Shortcut "$SMPROGRAMS\${NAME}" "Play ${NAME}" "$GameDir\$1" "$GameDir" "$GameDir\$1"
    ${EndIf}
    !insertmacro Shortcut "$SMPROGRAMS\${NAME}" "Tester Tools" "$INSTDIR\Tools\ProjectAnimaTools.exe" "$INSTDIR\Tools" "$INSTDIR\Setup\anima.ico"
  ${EndIf}
  SetOutPath "$INSTDIR"
  Pop $2
  Pop $1
  Pop $0
FunctionEnd
; A build with more than one way to start it has a play.txt, with a name, a bar and what Unreal gets told on each line.
; $1 is the game's file. $Made counts the shortcuts, and 0 means no line was any good. The app goes by the same rules: plain names, one map and plain settings.
Function MakePlayShortcuts
  Push $0
  Push $2
  Push $3
  Push $4
  SetOutPath "$GameDir"
  FileOpen $0 "$GameDir\play.txt" r
  ${Do}
    ClearErrors
    FileRead $0 $2
    ${If} ${Errors}
      ${Break}
    ${EndIf}
    ${TrimNewLines} "$2" $2
    ${WordFind} "$2" "|" "+1" $3
    ${WordFind} "$2" "|" "+2" $4
    ${StrFilter} "$3" "12" " " "" $Spot2
    ${StrFilter} "$4" "12" " /_=.-" "" $Spot3
    ${If} $3 != $2
    ${AndIf} $3 != ""
    ${AndIf} $3 == $Spot2
    ${AndIf} $4 == $Spot3
    ${AndIf} $Made < 8
      IntOp $Made $Made + 1
      ; A benchmark gets the tester's icon, so nobody mixes it up with the game.
      ClearErrors
      ${WordFind} "$4" "/BENCH" "E+1{" $2
      ${If} ${Errors}
        CreateShortcut "$SMPROGRAMS\${NAME}\Play ${NAME} - $3.lnk" "$GameDir\$1" "$4" "$GameDir\$1"
      ${Else}
        CreateShortcut "$SMPROGRAMS\${NAME}\Play ${NAME} - $3.lnk" "$GameDir\$1" "$4" "$INSTDIR\Setup\anima.ico"
      ${EndIf}
    ${EndIf}
  ${Loop}
  FileClose $0
  ClearErrors
  Pop $4
  Pop $3
  Pop $2
  Pop $0
FunctionEnd
; Only opens the folder. The tools are never started from here, because this window may have admin and they shouldn't.
Function ShowShortcuts
  ExecShell "open" "$SMPROGRAMS\${NAME}"
FunctionEnd

; ---- UNINSTALL ----
Function un.onInit
  SetRegView 64
  ReadRegStr $0 HKLM "${KEY}" "InstallLocation"
  ${If} $0 == $INSTDIR
    StrCpy $Everyone 1
    SetShellVarContext all
    UserInfo::GetAccountType
    Pop $1
    ${If} $1 != "Admin"
      ${un.GetParameters} $R0
      ClearErrors
      ${un.GetOptions} "$R0" "/ADMIN" $R1
      ${If} ${Errors}
        ${If} ${Silent}
          ExecShell "runas" "$INSTDIR\Uninstall.exe" "/ADMIN /S"
        ${Else}
          ExecShell "runas" "$INSTDIR\Uninstall.exe" "/ADMIN"
        ${EndIf}
      ${EndIf}
      Quit
    ${EndIf}
  ${Else}
    StrCpy $Everyone 0
    SetShellVarContext current
  ${EndIf}
FunctionEnd

Function un.RemoveShortcuts
  Delete "$SMPROGRAMS\${NAME}\Play ${NAME}*.lnk"
  Delete "$SMPROGRAMS\${NAME}\Tester Tools.lnk"
  Delete "$SMPROGRAMS\${NAME}\Uninstall ${NAME}.lnk"
  RMDir "$SMPROGRAMS\${NAME}"
  Delete "$DESKTOP\${NAME}.lnk"
  Delete "$DESKTOP\${NAME} Tester Tools.lnk"
FunctionEnd

Section "Uninstall"
  StrCpy $Root $INSTDIR
  ; Where the game is. Only what's on this setup's own list gets removed there.
  ${If} $Everyone = 1
    ReadRegStr $GameDir HKLM "${KEY}" "GameLocation"
  ${Else}
    ReadRegStr $0 HKCU "${KEY}" "InstallLocation"
    ${If} $0 == $INSTDIR
      ReadRegStr $GameDir HKCU "${KEY}" "GameLocation"
    ${EndIf}
  ${EndIf}
  ${If} $GameDir == ""
    StrCpy $GameDir "$INSTDIR\Game"
  ${EndIf}
  StrCpy $OldGame $GameDir
  ; Only in a folder this setup made.
  ${IfNot} ${FileExists} "$INSTDIR\Setup\*.*"
    SetErrorLevel 2
    Abort "This isn't a ${NAME} folder, so nothing was removed."
  ${EndIf}
  Call un.WaitUntilClosed
  SetOutPath "$TEMP"
  Call un.RemoveOldChecks
  Call un.RemoveShortcuts
  Push "$GameDir"
  Push "game.txt"
  Call un.RemoveListed
  Push "$INSTDIR\Tools"
  Push "tools.txt"
  Call un.RemoveListed
  Delete "$INSTDIR\report-site.txt"
  Delete "$INSTDIR\drop-box.txt"
  Delete "$INSTDIR\friends.txt"
  ; The tools leave these two behind if the PC restarted during a test.
  SetShellVarContext current
  Delete "$LOCALAPPDATA\${MAKER}\${NAME}\test-notes\running.txt"
  Delete "$LOCALAPPDATA\${MAKER}\${NAME}\test-notes\memtest_vulkan.log"
  ; What the app remembers: the last test results, and where it broke if it did.
  Delete "$LOCALAPPDATA\${MAKER}\${NAME}\last-results.txt"
  Delete "$LOCALAPPDATA\${MAKER}\${NAME}\crash-note.txt"
  Delete "$LOCALAPPDATA\${MAKER}\${NAME}\cut-off.txt"
  Delete "$LOCALAPPDATA\${MAKER}\${NAME}\notes.txt"
  Delete "$LOCALAPPDATA\${MAKER}\${NAME}\notes.new"
  Delete "$LOCALAPPDATA\${MAKER}\${NAME}\picked-benchmark.txt"
  Delete "$LOCALAPPDATA\${MAKER}\${NAME}\benchmark-starts.txt"
  ; The website code, if one was pasted into the app, a report that never got sent, and the older kinds of codes.
  Delete "$LOCALAPPDATA\${MAKER}\${NAME}\site-code.bin"
  Delete "$LOCALAPPDATA\${MAKER}\${NAME}\unsent-report.txt"
  Delete "$LOCALAPPDATA\${MAKER}\${NAME}\drop-box.txt"
  Delete "$LOCALAPPDATA\${MAKER}\${NAME}\server-code.bin"
  RMDir "$LOCALAPPDATA\${MAKER}\${NAME}\test-notes"
  RMDir "$LOCALAPPDATA\${MAKER}\${NAME}"
  RMDir "$LOCALAPPDATA\${MAKER}"
  Delete "$INSTDIR\Setup\anima.ico"
  Delete "$INSTDIR\Setup\game-place.txt"
  RMDir "$INSTDIR\Setup"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
  ${If} $Everyone = 1
    DeleteRegKey HKLM "${KEY}"
  ${Else}
    DeleteRegKey HKCU "${KEY}"
  ${EndIf}
  ${If} ${FileExists} "$INSTDIR\*.*"
    DetailPrint "Some files here weren't put there by this setup, like game saves, so they were left alone:"
    DetailPrint "$INSTDIR"
  ${EndIf}
  ${If} $GameDir != "$INSTDIR\Game"
  ${AndIf} ${FileExists} "$GameDir\*.*"
    DetailPrint "And here:"
    DetailPrint "$GameDir"
  ${EndIf}
SectionEnd
