; Vardombra Games - the setup of Project Anima, the game. Made with NSIS (open source, zlib license). game.py builds it.
; One file with the whole game in it: this setup first, and all game files one after the other behind it. It never goes online.
; That way the browser does the download, the website says who may have it, and a stopped download can go on where it was.
; It only asks for admin if the person picks "Everyone on this PC". What it does the same way as the tester's setup is in both.nsh.
SetCompressor /SOLID lzma

; ---- SETTINGS ----
; game.py gives the rest: VERSION, NUMBER, EXE (the game's name without .exe), PACK_KB, PACK_BYTES, PACK_MOVES and PACK_SHA.
!define EMAIL "vardombragames@proton.me"
!define TITLE "Project Anima"
!define ID "VardombraGames.ProjectAnimaGame"
!define FOLDER "Project Anima Game"
!define AGREE "agree-game"
!define SHOWN "${VERSION}"
!define HELLO "Set up the game"
; In whole GB, and never less than it really is.
!define /math PACK_UP ${PACK_KB} + 1048575
!define /math PACK_GB ${PACK_UP} / 1048576
!define WELCOME "This puts Project Anima on your PC. It's an early test version, so expect rough edges. It needs about ${PACK_GB} GB and a few minutes.$\r$\n$\r$\nWindows may say 'Unknown publisher'. That's because the game isn't signed yet.$\r$\n$\r$\nNothing starts by itself. When it's done, you find it in your Start menu, and in the tester if you have that.$\r$\n$\r$\nQuestions? ${EMAIL}"
!define WHO "Everyone also gets Microsoft's own files that Unreal games need, if this game brings them. The game itself always runs without admin."
!define WHERE "Where should the game go?"
!define WHERE_SMALL "It's big. A fast drive (SSD) with enough room is best."
!define TAKES_OFF "This takes the game off your PC. Your saves stay, and so do your benchmark results. The tester and its benchmark have their own line in Windows' list of apps."
; Before it changes anything: is the game closed?
!macro Watched UN
  !insertmacro Watch "${UN}" "$OldGame"
!macroend
!include both.nsh

!include pack.nsh
Var Made        ; how many shortcuts the play.txt gave
Var Spot2
Var Spot3

; ---- WHAT GETS INSTALLED ----
Section "The game" SecGame
  SetDetailsPrint both
  !insertmacro SilentFolder "/GAME=" $INSTDIR
  Call OwnGameFolder   ; again, because Windows gives the typed text back after the folder page
  StrCpy $GameDir $INSTDIR
  ${If} ${Silent}   ; the folder page does this one otherwise
  ${AndIf} $INSTDIR != $OldGame
  ${AndIf} ${FileExists} "$INSTDIR\*.exe"
    SetErrorLevel 2
    Abort "There is already a program in $INSTDIR."
  ${EndIf}
  Call WaitUntilClosed
  Call CheckPack
  ${If} $Bad != ""
    ; Nothing was changed yet, so an older version still works.
    StrCpy $EndText "$Bad Nothing on your PC was changed.$\r$\n$\r$\nDownload the setup again from the dev's website, then start the new one. Still stuck? Tell the dev: ${EMAIL}"
    Goto failed
  ${EndIf}
  ${If} $OldGame == $INSTDIR
    ; Takes off the old build first, so no old pieces mix with the new one. Saves aren't on the list, so they stay.
    DetailPrint "Taking off the old version. Your saves stay."
    StrCpy $Root $OldGame
    Push "$OldGame"
    Push "game.txt"
    Call RemoveListed
  ${EndIf}
  ; The list goes there before the files, so a half copied game can be taken off too.
  SetOutPath "$INSTDIR\Setup"
  File "game.txt"
  File "art\anima.ico"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  DetailPrint "Copying the game. A big one can take a few minutes."
  StrCpy $PackTo $INSTDIR
  Call Unpack
  ${If} $Bad != ""
    DetailPrint "$Bad"
    StrCpy $Root $INSTDIR
    Push "$INSTDIR"
    Push "game.txt"
    Call RemoveListed
    Delete "$INSTDIR\Setup\anima.ico"
    RMDir "$INSTDIR\Setup"
    Delete "$INSTDIR\Uninstall.exe"
    RMDir "$INSTDIR"
    StrCpy $EndText "$Bad What was copied got taken off again.$\r$\n$\r$\nMake some room, or pick another drive, and start the setup again. Still stuck? Tell the dev: ${EMAIL}"
    ${If} $OldGame == $INSTDIR
      Call Forget
    ${EndIf}
    Goto failed
  ${EndIf}
  ${If} $OldGame != ""
  ${AndIf} $OldGame != $INSTDIR
    ; It moved. Saves come along as a copy. The old ones stay where they are, because nobody's progress gets deleted here.
    ${If} ${FileExists} "$OldGame\${EXE}\Saved\*.*"
    ${AndIfNot} ${FileExists} "$INSTDIR\${EXE}\Saved\*.*"
      DetailPrint "Copying your saves to the new place. The old ones stay too."
      CopyFiles /SILENT "$OldGame\${EXE}\Saved" "$INSTDIR\${EXE}"
    ${EndIf}
    DetailPrint "Taking the game off its old place."
    StrCpy $Root $OldGame
    Push "$OldGame"
    Push "game.txt"
    Call RemoveListed
    Delete "$OldGame\Setup\anima.ico"
    RMDir "$OldGame\Setup"
    Delete "$OldGame\Uninstall.exe"
    RMDir "$OldGame"
  ${EndIf}
  !insertmacro MicrosoftFiles "$INSTDIR"
  Push 0
  Call MakeShortcuts
  ${If} ${FileExists} "$DESKTOP\${NAME}.lnk"
    Push 1   ; so the one on the desktop still opens the right folder
    Call MakeShortcuts
  ${EndIf}
  CreateShortcut "$SMPROGRAMS\${NAME}\Uninstall the game.lnk" "$INSTDIR\Uninstall.exe"
  ${If} $Everyone = 1
    !insertmacro Entry HKLM ${PACK_KB}
  ${Else}
    !insertmacro Entry HKCU ${PACK_KB}
  ${EndIf}
  Goto done
  failed:
    StrCpy $EndTitle "Not yet"
    DetailPrint "$Bad"
    SetErrorLevel 3
    SetDetailsPrint none
  done:
  System::Call 'kernel32::GlobalFree(p $Buffer)'
SectionEnd

; The old version is gone and the new one didn't make it, so Windows shouldn't list it any more.
Function Forget
  Delete "$SMPROGRAMS\${NAME}\${NAME}*.lnk"
  Delete "$SMPROGRAMS\${NAME}\Uninstall the game.lnk"
  RMDir "$SMPROGRAMS\${NAME}"
  Delete "$DESKTOP\${NAME}.lnk"
  ${If} $Everyone = 1
    DeleteRegKey HKLM "${KEY}"
  ${Else}
    DeleteRegKey HKCU "${KEY}"
  ${EndIf}
FunctionEnd

Function .onInit
  !insertmacro NeedsWindows10
  Call ReadStart
  !insertmacro WholeFile
  StrCpy $EndTitle "It's ready to play"
  StrCpy $EndText "It's in your Start menu, under ${NAME}. The tester finds it by itself, so you can start it from there too.$\r$\n$\r$\nIt's an early version. Something odd, or stuck? Please tell the dev.$\r$\n$\r$\nHave fun, and thank you for testing!"
  Call SetPlace
FunctionEnd

; Sets the folder for "Just me" or "Everyone", and finds a game that's there already.
Function SetPlace
  ${If} $Everyone = 1
    SetShellVarContext all
    ReadRegStr $0 HKLM "${KEY}" "InstallLocation"
    StrCpy $3 "$PROGRAMFILES64\${FOLDER}"
  ${Else}
    SetShellVarContext current
    ReadRegStr $0 HKCU "${KEY}" "InstallLocation"
    StrCpy $3 "$LOCALAPPDATA\Programs\${FOLDER}"
  ${EndIf}
  StrCpy $OldDir ""
  StrCpy $OldGame ""
  ${If} $0 != ""
  ${AndIf} ${FileExists} "$0\Uninstall.exe"
    StrCpy $OldDir $0
    StrCpy $OldGame $0
  ${EndIf}
  ${If} $INSTDIR == ""
    StrCpy $INSTDIR $3
    ${If} $OldGame != ""
      StrCpy $INSTDIR $OldGame
    ${EndIf}
  ${EndIf}
  SectionSetSize ${SecGame} ${PACK_KB}
FunctionEnd

Function BeforeFolder
  StrCpy $0 ${PACK_KB}
  StrCpy $WhereText "It makes its own ${FOLDER} folder in the place you pick. It can be on another drive than the tester."
  ${If} $OldGame != ""
    StrCpy $WhereText "It's already here. Leave it as it is to update it, or pick another place to move it there. Your saves come along."
    ; An update takes the old build off first, so it needs less room.
    ${GetSize} "$OldGame" "/S=0K" $1 $2 $3
    IntOp $0 $0 - $1
    ${If} $0 < 0
      StrCpy $0 0
    ${EndIf}
  ${EndIf}
  SectionSetSize ${SecGame} $0
FunctionEnd
; Its own folder, except where it is already.
Function OwnGameFolder
  StrCpy $0 $INSTDIR 1 -1
  ${If} $0 == "\"
    StrCpy $INSTDIR $INSTDIR -1
  ${EndIf}
  ${If} $INSTDIR != $OldGame
    Call OwnFolder
  ${EndIf}
FunctionEnd
Function CheckFolder
  Call OwnGameFolder
  ${If} $INSTDIR != $OldGame
    ${If} ${FileExists} "$INSTDIR\*.exe"
      MessageBox MB_ICONEXCLAMATION "There is already a program in$\r$\n$INSTDIR$\r$\n$\r$\nPick another folder, so nothing of yours gets mixed up."
      Abort
    ${EndIf}
    ; Is there room for all of it? In MB, because NSIS can't count higher than 2 TB in KB.
    StrCpy $1 "$INSTDIR" 3
    ClearErrors
    ${DriveSpace} "$1" "/D=F /S=M" $2
    IntOp $3 ${PACK_KB} / 1024
    IntOp $3 $3 + 100
    ${IfNot} ${Errors}
    ${AndIf} $2 < $3
      MessageBox MB_ICONEXCLAMATION "There isn't enough room on $1$\r$\n$\r$\nThe game needs $3 MB and $2 MB is free. Pick another drive, or make some room."
      Abort
    ${EndIf}
  ${EndIf}
  Push "$INSTDIR"
  Call CanWrite
FunctionEnd

; Push 1 for the desktop, 0 for the Start menu.
Function MakeShortcuts
  Exch $0
  Push $1
  StrCpy $1 "${EXE}.exe"
  ${If} $EndTitle != "Not yet"
    ${If} $0 = 1
      !insertmacro Shortcut "$DESKTOP" "${NAME}" "$INSTDIR\$1" "$INSTDIR" "$INSTDIR\$1"
    ${Else}
      CreateDirectory "$SMPROGRAMS\${NAME}"
      Call MakePlayShortcuts
    ${EndIf}
  ${EndIf}
  SetOutPath "$INSTDIR"
  Pop $1
  Pop $0
FunctionEnd

; A build with more than one way to start it has a play.txt, with a name, a bar and what Unreal gets told on each line.
; $1 is the game's file, in $GameDir. The first line is the plain "Project Anima", and it gets that one without a good line too.
; The app goes by the same rules: plain names, one map and plain settings.
Function MakePlayShortcuts
  Push $0
  Push $2
  Push $3
  Push $4
  Delete "$SMPROGRAMS\${NAME}\${NAME}*.lnk"   ; from the last build
  StrCpy $Made 0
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
      ${If} $Made = 1
        CreateShortcut "$SMPROGRAMS\${NAME}\${NAME}.lnk" "$GameDir\$1" "$4" "$GameDir\$1"
      ${Else}
        CreateShortcut "$SMPROGRAMS\${NAME}\${NAME} - $3.lnk" "$GameDir\$1" "$4" "$GameDir\$1"
      ${EndIf}
    ${EndIf}
  ${Loop}
  FileClose $0
  ${If} $Made = 0
    CreateShortcut "$SMPROGRAMS\${NAME}\${NAME}.lnk" "$GameDir\$1" "" "$GameDir\$1"
  ${EndIf}
  ClearErrors
  Pop $4
  Pop $3
  Pop $2
  Pop $0
FunctionEnd

; ---- UNINSTALL ----
Section "Uninstall"
  StrCpy $Root $INSTDIR
  StrCpy $OldGame $INSTDIR
  ; Only in a folder this setup made.
  ${IfNot} ${FileExists} "$INSTDIR\Setup\game.txt"
    SetErrorLevel 2
    Abort "This isn't a ${TITLE} folder, so nothing was removed."
  ${EndIf}
  Call un.WaitUntilClosed
  SetOutPath "$TEMP"
  Delete "$SMPROGRAMS\${NAME}\${NAME}*.lnk"
  Delete "$SMPROGRAMS\${NAME}\Uninstall the game.lnk"
  RMDir "$SMPROGRAMS\${NAME}"
  Delete "$DESKTOP\${NAME}.lnk"
  Push "$INSTDIR"
  Push "game.txt"
  Call un.RemoveListed
  Delete "$INSTDIR\Setup\anima.ico"
  RMDir "$INSTDIR\Setup"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
  ${If} $Everyone = 1
    DeleteRegKey HKLM "${KEY}"
  ${Else}
    DeleteRegKey HKCU "${KEY}"
  ${EndIf}
  ${If} ${FileExists} "$INSTDIR\*.*"
    DetailPrint "Some files here weren't put there by this setup, like your saves, so they were left alone:"
    DetailPrint "$INSTDIR"
  ${EndIf}
SectionEnd
