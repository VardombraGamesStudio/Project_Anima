; Vardombra Games - the setup of the Project Anima tester. Made with NSIS (open source, zlib license).
; It copies files, makes shortcuts and lists itself with Windows' installed apps. It never goes online and never starts
; the tester by itself. It only asks for admin if the person picks "Everyone on this PC".
; build.py can make two of it. The full one has the benchmark behind it: a small Unreal game that isn't in the public code. The small one
; is only the tester, and leaves a benchmark that's there already alone. That way an update doesn't have to be 2 GB again.
; The game itself has a setup of its own: game.nsi. What both do the same way is in both.nsh.
SetCompressor /SOLID lzma

; ---- SETTINGS ----
!define EMAIL "vardombragames@proton.me"
!define TITLE "Project Anima Tester"
!define ID "VardombraGames.ProjectAnima"
!define FOLDER "Project Anima"
!define AGREE "agree"
!define VERSION_NUMBER "1.0.0-alpha.18"
!define SHOWN "Alpha 1.1"
!define NUMBER "1.0.0.18"
!define VERSION "${SHOWN} (${VERSION_NUMBER})"
!ifdef PACK_SHA
  ; In whole GB, and never less than it really is.
  !define /math PACK_UP ${PACK_KB} + 1048575
  !define /math PACK_GB ${PACK_UP} / 1048576
  !define WHATS_IN "This puts the tester and its benchmark on your PC. It needs about ${PACK_GB} GB and a few minutes."
!else
  !define WHATS_IN "This puts the tester on your PC. A benchmark that's already here stays."
!endif
!define HELLO "Set up the tester"
!define WELCOME "${WHATS_IN}$\r$\n$\r$\nWindows may say 'Unknown publisher'. That's because the app isn't signed yet.$\r$\n$\r$\nNothing starts by itself. It only reads or tests your PC after you open it and say yes. All of it takes about 20 minutes.$\r$\n$\r$\nQuestions? ${EMAIL}"
!define WHO "Whichever you pick, the tester runs without admin. Only its Look deeper tick box asks for it. Everyone can also get Microsoft's own files that the benchmark needs."
!define WHERE "Where should the tester go?"
!define WHERE_SMALL "Not sure? Leave it as it is."
!define TAKES_OFF "This takes the tester off your PC. The reports on your desktop stay, and so do your game saves. Notes you wrote in the tester go too, so send or copy them first."
; Before it changes anything: are the tester and its test programs closed? And the benchmark, if it's there.
!macro Watched UN
  ${If} $OldGame != ""
    !insertmacro Watch "${UN}" "$OldGame"
  ${EndIf}
  !insertmacro Watch "${UN}" "$Root\Tools"
  !insertmacro Watch "${UN}" "$Root\Hardware Check\tools"
!macroend
!include both.nsh
!ifdef PACK_SHA
  !include pack.nsh
!endif

!macro OldChecks UN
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
!insertmacro OldChecks ""
!insertmacro OldChecks "un."

; ---- WHAT GETS INSTALLED ----
Section "-start"
  SetDetailsPrint both
  !insertmacro SilentFolder "/TOOLS=" $INSTDIR
  Call OwnFolder   ; again, because Windows gives the typed text back after the folder page
  StrCpy $Root $INSTDIR
  ${If} $OldDir != ""
    StrCpy $Root $OldDir
  ${EndIf}
  Call WaitUntilClosed
  !ifdef PACK_SHA
    Call CheckPack
    ${If} $Bad != ""
      ; Nothing was changed yet, so an older version still works.
      SetErrorLevel 3
      ${IfNot} ${Silent}
        MessageBox MB_ICONSTOP "$Bad Nothing on your PC was changed.$\r$\n$\r$\nDownload the setup again from the dev's website. Still stuck? Tell the dev: ${EMAIL}"
      ${EndIf}
      Abort "$Bad Nothing was changed."
    ${EndIf}
  !endif
  Call RemoveOldChecks
  StrCpy $Root $INSTDIR
  SetOutPath "$INSTDIR\Setup"
  ; Moving, and the benchmark is there already? The list of its files comes along. The old place is cleared at the end, once this worked.
  ${If} $OldDir != ""
  ${AndIf} $OldDir != $INSTDIR
    CopyFiles /SILENT "$OldDir\Setup\game.txt" "$INSTDIR\Setup\game.txt"
    ClearErrors
  ${EndIf}
SectionEnd

!include kit.nsh

Section "-finish" SecBench
  !ifdef PACK_SHA
    ; ---- THE BENCHMARK ----
    ; The old one goes first, so no old pieces mix with the new one, and there's room for it.
    ${If} $OldGame != ""
      DetailPrint "Taking off the old benchmark."
      Push "$OldGame"
      Push "game.txt"
      Call RemoveListed
      ; Up to Alpha 1 it had its own shortcuts. The tester starts it now. The game's own setup has other names for its shortcuts.
      Delete "$SMPROGRAMS\${NAME}\Play ${NAME}*.lnk"
      ReadRegStr $0 SHCTX "${LISTED}\VardombraGames.ProjectAnimaGame" "InstallLocation"
      ${If} $0 == ""
        Delete "$DESKTOP\${NAME}.lnk"
      ${EndIf}
    ${EndIf}
    ; It goes where it was, or with the tester if it was in the tester's own folder.
    ${If} $OldGame == ""
    ${OrIf} $OldGame == "$OldDir\Game"
    ${OrIf} $OldGame == "$OldDir\Benchmark"
      StrCpy $GameDir "$INSTDIR\Benchmark"
    ${EndIf}
    SetOutPath "$INSTDIR\Setup"
    File "game.txt"
    DetailPrint "Copying the benchmark. It's big, so this can take a few minutes."
    CreateDirectory "$GameDir"
    StrCpy $PackTo $GameDir
    Call Unpack
    ${If} $Bad != ""
      DetailPrint "$Bad"
      Push "$GameDir"
      Push "game.txt"
      Call RemoveListed
      StrCpy $GameDir ""
      StrCpy $EndTitle "Almost"
      StrCpy $EndText "The tester works, but the benchmark isn't on your PC. $Bad$\r$\n$\r$\nMake some room, or pick another drive, and start this setup again. Still stuck? Tell the dev: ${EMAIL}"
      SetErrorLevel 3
    ${Else}
      !insertmacro MicrosoftFiles "$GameDir"
    ${EndIf}
    System::Call 'kernel32::GlobalFree(p $Buffer)'
  !endif
  ; If the tools moved, their old place gets cleared now. Only what this setup put there.
  ${If} $OldDir != ""
  ${AndIf} $OldDir != $INSTDIR
    DetailPrint "Clearing the old place: $OldDir"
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
  ; Where the benchmark is, for the app. The small setup leaves it alone, and only writes this down again.
  Delete "$INSTDIR\Setup\game-place.txt"
  ${If} $GameDir != ""
  ${AndIf} $GameDir != "$INSTDIR\Game"
    FileOpen $0 "$INSTDIR\Setup\game-place.txt" w
    FileWriteUTF16LE /BOM $0 "$GameDir"
    FileClose $0
  ${EndIf}
  ClearErrors
  ; What older versions had next to them.
  Delete "$INSTDIR\drop-box.txt"
  Delete "$INSTDIR\friends.txt"
  Push 0
  Call MakeShortcuts
  ${If} ${FileExists} "$DESKTOP\${NAME} Tester Tools.lnk"
    Push 1   ; so the one on the desktop still opens the right folder
    Call MakeShortcuts
  ${EndIf}
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  Delete "$SMPROGRAMS\${NAME}\Uninstall ${NAME}.lnk"   ; its name before the game had its own
  CreateShortcut "$SMPROGRAMS\${NAME}\Uninstall the tester.lnk" "$INSTDIR\Uninstall.exe"
  ${GetSize} "$INSTDIR" "/S=0K" $0 $1 $2
  ${If} $Everyone = 1
    !insertmacro Entry HKLM $0
    WriteRegStr HKLM "${KEY}" "GameLocation" "$GameDir"
  ${Else}
    !insertmacro Entry HKCU $0
    WriteRegStr HKCU "${KEY}" "GameLocation" "$GameDir"
  ${EndIf}
SectionEnd

Function .onInit
  !insertmacro NeedsWindows10
  Call ReadStart
  !ifdef PACK_SHA
    !insertmacro WholeFile
  !endif
  StrCpy $EndTitle "All set!"
  StrCpy $EndText "The tester is in your Start menu, under ${NAME}.$\r$\n$\r$\nNew here? Open the Tester Tools and go from top to bottom. Every step says what it does before you say yes.$\r$\n$\r$\nThank you for helping!"
  Call SetPlace
FunctionEnd

; Sets the folder for "Just me" or "Everyone", and reuses the folder of an earlier install.
Function SetPlace
  ${If} $Everyone = 1
    SetShellVarContext all
    ReadRegStr $0 HKLM "${KEY}" "InstallLocation"
    ReadRegStr $2 HKLM "${KEY}" "GameLocation"
    StrCpy $1 "$PROGRAMFILES64\${FOLDER}"
  ${Else}
    SetShellVarContext current
    ReadRegStr $0 HKCU "${KEY}" "InstallLocation"
    ReadRegStr $2 HKCU "${KEY}" "GameLocation"
    StrCpy $1 "$LOCALAPPDATA\Programs\${FOLDER}"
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
    ; Only if it's on this setup's own list.
    ${If} ${FileExists} "$0\Setup\game.txt"
    ${AndIf} ${FileExists} "$2\*.exe"
      StrCpy $OldGame $2
    ${EndIf}
  ${ElseIf} $INSTDIR == ""
    StrCpy $INSTDIR $1
  ${EndIf}
  StrCpy $GameDir $OldGame
  !ifdef PACK_SHA
    SectionSetSize ${SecBench} ${PACK_KB}
  !endif
FunctionEnd

Function BeforeFolder
  StrCpy $WhereText "It makes its own ${FOLDER} folder in the place you pick. Pick another drive if this one is getting full."
  ${If} $OldDir != ""
    StrCpy $WhereText "It's already here. Leave it as it is to update it, or pick another place to move it there."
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

; Push 1 for the desktop, 0 for the Start menu.
Function MakeShortcuts
  Exch $0
  Push $1
  Push $2
  ${If} $0 = 1
    !insertmacro Shortcut "$DESKTOP" "${NAME} Tester Tools" "$INSTDIR\Tools\ProjectAnimaTools.exe" "$INSTDIR\Tools" "$INSTDIR\Setup\anima.ico"
  ${Else}
    CreateDirectory "$SMPROGRAMS\${NAME}"
    !insertmacro Shortcut "$SMPROGRAMS\${NAME}" "Tester Tools" "$INSTDIR\Tools\ProjectAnimaTools.exe" "$INSTDIR\Tools" "$INSTDIR\Setup\anima.ico"
  ${EndIf}
  SetOutPath "$INSTDIR"
  Pop $2
  Pop $1
  Pop $0
FunctionEnd

; ---- UNINSTALL ----
Section "Uninstall"
  StrCpy $Root $INSTDIR
  ; The benchmark goes too, and only what's on this setup's own list gets removed there.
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
  StrCpy $OldGame ""
  ${If} ${FileExists} "$INSTDIR\Setup\game.txt"
    StrCpy $OldGame $GameDir
  ${EndIf}
  ; Only in a folder this setup made.
  ${IfNot} ${FileExists} "$INSTDIR\Setup\*.*"
    SetErrorLevel 2
    Abort "This isn't a ${TITLE} folder, so nothing was removed."
  ${EndIf}
  Call un.WaitUntilClosed
  SetOutPath "$TEMP"
  Call un.RemoveOldChecks
  Delete "$SMPROGRAMS\${NAME}\Tester Tools.lnk"
  Delete "$SMPROGRAMS\${NAME}\Uninstall the tester.lnk"
  Delete "$DESKTOP\${NAME} Tester Tools.lnk"
  ${If} $OldGame != ""
    Delete "$SMPROGRAMS\${NAME}\Play ${NAME}*.lnk"   ; from up to Alpha 1
    ReadRegStr $0 SHCTX "${LISTED}\VardombraGames.ProjectAnimaGame" "InstallLocation"
    ${If} $0 == ""
      Delete "$DESKTOP\${NAME}.lnk"
    ${EndIf}
    Push "$OldGame"
    Push "game.txt"
    Call un.RemoveListed
  ${EndIf}
  RMDir "$SMPROGRAMS\${NAME}"
  Push "$INSTDIR\Tools"
  Push "tools.txt"
  Call un.RemoveListed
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
    DetailPrint "Some files here weren't put there by this setup, like something the benchmark saved, so they were left alone:"
    DetailPrint "$INSTDIR"
  ${EndIf}
  ${If} $OldGame != ""
  ${AndIf} $OldGame != "$INSTDIR\Game"
  ${AndIf} ${FileExists} "$OldGame\*.*"
    DetailPrint "And here:"
    DetailPrint "$OldGame"
  ${EndIf}
SectionEnd
