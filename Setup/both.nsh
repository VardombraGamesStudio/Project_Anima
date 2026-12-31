; What the two setups share: the tester's (setup.nsi) and the game's (game.nsi). Each one first says its own names and texts.
!include MUI2.nsh
!include LogicLib.nsh
!include FileFunc.nsh
!include TextFunc.nsh
!include WordFunc.nsh
!include WinVer.nsh
!include x64.nsh
!include nsDialogs.nsh
!include Sections.nsh

!define NAME "Project Anima"       ; also the folder in the Start menu
!define MAKER "Vardombra Games"
!define LISTED "Software\Microsoft\Windows\CurrentVersion\Uninstall"
!define KEY "${LISTED}\${ID}"

Unicode true
ManifestDPIAware true
ManifestSupportedOS Win10
CRCCheck force
RequestExecutionLevel user
AllowRootDirInstall true   ; E:\ is fine to pick, it makes its own folder there
Name "${TITLE}"
OutFile "${OUT}"
BrandingText "${SHOWN}, made ${MADE}"
ShowInstDetails show
ShowUninstDetails show
VIProductVersion "${NUMBER}"
VIAddVersionKey "ProductName" "${TITLE}"
VIAddVersionKey "CompanyName" "${MAKER}"
VIAddVersionKey "LegalCopyright" "(c) 2026 ${MAKER}"
VIAddVersionKey "FileDescription" "${TITLE} setup"
VIAddVersionKey "FileVersion" "${NUMBER}"
VIAddVersionKey "ProductVersion" "${VERSION}"

Var Everyone    ; 1 = everyone on this PC (admin), 0 = just this person
Var Restarted   ; 1 = this is the second start, after Windows asked for admin
Var Root        ; the folder that the shared parts below work in
Var OldDir      ; where it's installed already, or empty. Another folder picked means it moves.
Var OldGame     ; where the game is already, or empty
Var GameDir     ; where the game goes, or is
Var WhereText   ; the line on top of the folder page
Var EndTitle    ; what the last page says
Var EndText
Var Open        ; the first program that's still open
Var Spot        ; scratch, for the parts that ${Locate} calls: it needs $0 to $9 for itself
Var PickMe
Var PickAll
Var Quiet       ; 1 = the music is muted
Var QuietBox
Var QuietWords
Var MeText
Var AllText
Var EndBox
Var EndWords
Var DeskBox
Var DeskWords

; ---- PAGES ----
!define MUI_ICON "art\anima.ico"
!define MUI_UNICON "art\anima.ico"
!define MUI_HEADERIMAGE
!define MUI_HEADERIMAGE_RIGHT
!define MUI_HEADERIMAGE_BITMAP "look\none.bmp"
!define MUI_UI "look\modern.exe"
!define MUI_UI_HEADERIMAGE_RIGHT "look\modern_headerbmpr.exe"
!define MUI_BGCOLOR "151011"
!define MUI_TEXTCOLOR "EFE6D8"
!define MUI_LICENSEPAGE_BGCOLOR "190E0F"
!define MUI_INSTFILESPAGE_COLORS "EFE6D8 190E0F"
!define MUI_INSTFILESPAGE_PROGRESSBAR "smooth"
SetFont "Segoe UI" 9
!define MUI_ABORTWARNING
!define MUI_ABORTWARNING_TEXT "Stop installing ${TITLE}?"
!define MUI_CUSTOMFUNCTION_GUIINIT WindowOpens
!define MUI_CUSTOMFUNCTION_UNGUIINIT un.DarkWindow
Page custom WelcomePage

!define MUI_PAGE_CUSTOMFUNCTION_PRE SkipIfRestarted
!define MUI_PAGE_HEADER_TEXT "The short version"
!define MUI_PAGE_HEADER_SUBTEXT "What it does, what it doesn't, and what you agree to."
!define MUI_LICENSEPAGE_TEXT_TOP "It's one page. Please read it."
!define MUI_LICENSEPAGE_TEXT_BOTTOM "Don't agree to anything you don't want to or don't understand. Pick Cancel and nothing happens."
!define MUI_PAGE_CUSTOMFUNCTION_SHOW DarkPage
!insertmacro MUI_PAGE_LICENSE "look\${AGREE}.rtf"

Page custom WhoPage WhoLeave

!define MUI_PAGE_CUSTOMFUNCTION_PRE BeforeFolder
!define MUI_PAGE_CUSTOMFUNCTION_SHOW DarkPage
!define MUI_PAGE_CUSTOMFUNCTION_LEAVE CheckFolder
!define MUI_PAGE_HEADER_TEXT "${WHERE}"
!define MUI_PAGE_HEADER_SUBTEXT "${WHERE_SMALL}"
!define MUI_DIRECTORYPAGE_TEXT_TOP "$WhereText"
!insertmacro MUI_PAGE_DIRECTORY

!define MUI_INSTFILESPAGE_FINISHHEADER_TEXT "It's on your PC"
!define MUI_INSTFILESPAGE_FINISHHEADER_SUBTEXT "Below is everything it did."
!define MUI_PAGE_CUSTOMFUNCTION_SHOW DarkPage
!insertmacro MUI_PAGE_INSTFILES

Page custom EndPage EndLeave

!define MUI_PAGE_CUSTOMFUNCTION_SHOW un.DarkPage
!define MUI_UNCONFIRMPAGE_TEXT_TOP "${TAKES_OFF}"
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
      !insertmacro Watched "${UN}"
      ${If} $Open == ""
        ${Break}
      ${EndIf}
      ${If} ${Cmd} `MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION "$Open is still open.$\r$\n$\r$\nClose it, then pick Retry." /SD IDCANCEL IDCANCEL`
        SetErrorLevel 2
        Abort "Stopped, because $Open is still open. Nothing was changed."
      ${EndIf}
    ${Loop}
  FunctionEnd
!macroend
; Looks at every program in one folder. Each setup has a macro named Watched that uses this for its own folders.
!macro Watch UN FOLDER
  ${If} $Open == ""
  ${AndIf} "${FOLDER}" != ""   ; no folder would mean the whole drive
  ${AndIf} ${FileExists} "${FOLDER}\*.*"
    ${Locate} "${FOLDER}" "/L=F /M=*.exe" "${UN}IsOpen"
  ${EndIf}
!macroend
!insertmacro Shared ""
!insertmacro Shared "un."


; ---- START ----
!macro NeedsWindows10
  SetRegView 64
  ${IfNot} ${AtLeastWin10}
  ${OrIfNot} ${RunningX64}
    MessageBox MB_ICONSTOP "${TITLE} needs 64-bit Windows 10 or newer." /SD IDOK
    Quit
  ${EndIf}
!macroend
; How it was started: /EVERYONE after Windows gave admin, /QUIET if the music was muted before that.
Function ReadStart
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
FunctionEnd
; A silent install has no pages, so /TOOLS=folder and /GAME=folder do the same.
!macro SilentFolder WORD VALUE
  ${If} ${Silent}
    ${GetParameters} $R0
    ClearErrors
    ${GetOptions} "$R0" "${WORD}" $R1
    ${IfNot} ${Errors}
      StrCpy ${VALUE} $R1
    ${EndIf}
  ${EndIf}
!macroend

Function IsAdmin
  UserInfo::GetAccountType
  Pop $0
  ${If} $0 == "Admin"
    Push 1
  ${Else}
    Push 0
  ${EndIf}
FunctionEnd

; ---- MUSIC ----
; Plays the dev's track if this setup was built with it: quiet, in the background, and never in a silent install.
; It's never in the public one, because nobody knows who owns the song it was made from.
; Windows plays the file by itself, over and over.
Function WindowOpens
  Call DarkWindow
  !ifdef MUSIC
    File "/oname=$PLUGINSDIR\music.wav" "${MUSIC}"
  !endif
  ${If} $Quiet == 0
    Call PlayMusic
  ${EndIf}
FunctionEnd
Function PlayMusic
  ; A file, looping, in the background, and no beep if it fails.
  ${If} ${FileExists} "$PLUGINSDIR\music.wav"
    System::Call 'winmm::PlaySoundW(w "$PLUGINSDIR\music.wav", p 0, i 0x2000B)'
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
  ${IfNot} ${FileExists} "$PLUGINSDIR\music.wav"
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
Function DeskWords
  Pop $0
  SendMessage $DeskBox ${BM_CLICK} 0 0
FunctionEnd
; ---- THE FIRST AND THE LAST PAGE ----
; Push the page's window first: the title and the text under the logo.
!macro BigText TITLE TEXT
  ${NSD_CreateLabel} 0 0 172u 24u "${TITLE}"
  Pop $2
  SendMessage $2 ${WM_SETFONT} $BigLetters 1
  ${NSD_CreateLabel} 0 27u 172u 92u "${TEXT}"
  Pop $3
!macroend
Function WelcomePage
  Call SkipIfRestarted
  Call FullPage
  !insertmacro BigText "${HELLO}" "${WELCOME}"
  !insertmacro DarkBox Checkbox $QuietBox $QuietWords 0 150 100 "Mute the music" MuteWords
  Push $1
  Call Darken
  Call MuteBox
  Call ShowFullPage
FunctionEnd
Function EndPage
  Call FullPage
  !insertmacro BigText "$EndTitle" "$EndText"
  !insertmacro DarkBox Checkbox $EndBox $EndWords 0 135 150 "Show me the shortcuts" EndWords
  ${NSD_Check} $EndBox
  !insertmacro DarkBox Checkbox $DeskBox $DeskWords 0 121 150 "Put an icon on my desktop" DeskWords
  !insertmacro DarkBox Checkbox $QuietBox $QuietWords 0 150 100 "Mute the music" MuteWords
  ${If} $EndTitle == "Not yet"   ; nothing to show or to put on the desktop
    ${NSD_Uncheck} $EndBox
    ShowWindow $EndBox ${SW_HIDE}
    ShowWindow $EndWords ${SW_HIDE}
    ShowWindow $DeskBox ${SW_HIDE}
    ShowWindow $DeskWords ${SW_HIDE}
  ${EndIf}
  Push $1
  Call Darken
  Call MuteBox
  SendMessage $mui.Button.Next ${WM_SETTEXT} 0 "STR:Finish"
  Call ShowFullPage
FunctionEnd
Function EndLeave
  ${NSD_GetState} $DeskBox $0
  ${If} $0 = ${BST_CHECKED}
    Push 1
    Call MakeShortcuts
  ${EndIf}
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
  ${NSD_CreateLabel} 0 102u 352u 22u "${WHO}"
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

; ---- THE FOLDER ----
; Always its own folder, so its files never mix with someone's own.
Function OwnFolder
  StrCpy $0 $INSTDIR 1 -1
  ${If} $0 == "\"
    StrCpy $INSTDIR $INSTDIR -1
  ${EndIf}
  ${GetFileName} "$INSTDIR" $0
  ${If} $0 != "${FOLDER}"
    StrCpy $INSTDIR "$INSTDIR\${FOLDER}"
  ${EndIf}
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

; ---- SHORTCUTS ----
!macro Shortcut WHERE LINK TARGET FOLDER ICON
  ${If} ${FileExists} "${TARGET}"
    SetOutPath "${FOLDER}"
    CreateShortcut "${WHERE}\${LINK}.lnk" "${TARGET}" "" "${ICON}"
  ${EndIf}
!macroend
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

; What Windows shows in its list of apps. SIZE is in KB.
!macro Entry ROOT SIZE
  WriteRegStr ${ROOT} "${KEY}" "DisplayName" "${TITLE}"
  WriteRegStr ${ROOT} "${KEY}" "Publisher" "${MAKER}"
  WriteRegStr ${ROOT} "${KEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr ${ROOT} "${KEY}" "DisplayIcon" "$INSTDIR\Uninstall.exe"
  WriteRegStr ${ROOT} "${KEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr ${ROOT} "${KEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegStr ${ROOT} "${KEY}" "QuietUninstallString" '"$INSTDIR\Uninstall.exe" /S'
  WriteRegDWORD ${ROOT} "${KEY}" "EstimatedSize" ${SIZE}
  WriteRegDWORD ${ROOT} "${KEY}" "NoModify" 1
  WriteRegDWORD ${ROOT} "${KEY}" "NoRepair" 1
!macroend
