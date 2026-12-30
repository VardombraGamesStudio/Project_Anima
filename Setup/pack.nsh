; Vardombra Games - a setup with a whole Unreal game behind it, in the same file. game.nsi uses this, and setup.nsi for the benchmark.
; Made with NSIS (open source, zlib license). pack.py puts the files there and gives PACK_KB, PACK_BYTES, PACK_MOVES and PACK_SHA.
; NSIS can't hold more than 2 GB itself. Behind it there's room for more, and the files don't have to be packed twice.
!define PIECE 4194304      ; it reads and writes this many bytes at a time

Var Has         ; the open setup file itself
Var Out         ; the file that's being written
Var Buffer
Var Todo        ; pieces done so far
Var Bad         ; what went wrong, or empty
Var PackTo      ; the folder they go in

; ---- THE GAME FILES BEHIND THE SETUP ----
; They're the last PACK_BYTES of it. The first 16 of those say so, which shows if a download stopped halfway.
Function OpenPack
  StrCpy $Bad ""
  System::Call 'kernel32::CreateFileW(w "$EXEPATH", i 0x80000000, i 1, p 0, i 3, i 0x08000000, p 0) p .s'
  Pop $Has
  ${If} $Has = -1
    StrCpy $Bad "This file can't be read."
    Return
  ${EndIf}
  System::Call 'kernel32::GetFileSizeEx(p $Has, *l .r0) i .r1'
  System::Int64Op $0 - ${PACK_BYTES}
  Pop $0
  System::Call 'kernel32::SetFilePointerEx(p $Has, l r0, p 0, i 0) i .r1'
  System::Call '*(&m17 "") p .r2'
  System::Call 'kernel32::ReadFile(p $Has, p r2, i 16, *i .r3, p 0) i .r1'
  System::Call '*$2(&m17 .r4)'
  System::Free $2
  ${If} $4 != "ANIMA-GAME-FILES"
    StrCpy $Bad "This download isn't whole. It probably stopped halfway."
    Call ClosePack
  ${EndIf}
FunctionEnd
Function ClosePack
  System::Call 'kernel32::CloseHandle(p $Has)'
FunctionEnd

; Moves the bar one step. PACK_MOVES is how many pieces get checked and written in all.
Function Move
  IntOp $Todo $Todo + 1
  ${IfNot} ${Silent}
    System::Call 'kernel32::MulDiv(i $Todo, i 30000, i ${PACK_MOVES}) i .r8'
    FindWindow $9 "#32770" "" $HWNDPARENT
    GetDlgItem $9 $9 1004
    SendMessage $9 ${PBM_SETPOS} $8 0
  ${EndIf}
FunctionEnd

; Reads all of it once and works out its SHA-256, before anything on the PC changes.
Function CheckPack
  StrCpy $Todo 0
  ${If} $Buffer == ""
    System::Call 'kernel32::GlobalAlloc(i 0, p ${PIECE}) p .s'
    Pop $Buffer
  ${EndIf}
  DetailPrint "Checking that the whole download is here and nothing in it changed."
  Push $0
  Push $1
  Push $2
  Push $3
  Push $4
  Push $5
  Call OpenPack
  ${If} $Bad == ""
    System::Call 'bcrypt::BCryptOpenAlgorithmProvider(*p .r1, w "SHA256", p 0, i 0) i .r0'
    System::Call 'bcrypt::BCryptCreateHash(p r1, *p .r2, p 0, i 0, p 0, i 0, i 0) i .r0'
    ${Do}
      System::Call 'kernel32::ReadFile(p $Has, p $Buffer, i ${PIECE}, *i .r3, p 0) i .r0'
      ${If} $0 = 0
        StrCpy $Bad "Windows couldn't read all of this file."
        ${Break}
      ${EndIf}
      ${If} $3 = 0
        ${Break}
      ${EndIf}
      System::Call 'bcrypt::BCryptHashData(p r2, p $Buffer, i r3, i 0)'
      Call Move
    ${Loop}
    System::Call 'bcrypt::BCryptFinishHash(p r2, p $Buffer, i 32, i 0) i .r0'
    System::Call 'crypt32::CryptBinaryToStringW(p $Buffer, i 32, i 0x4000000C, w .r5, *i 1000) i .r4'
    System::Call 'bcrypt::BCryptDestroyHash(p r2)'
    System::Call 'bcrypt::BCryptCloseAlgorithmProvider(p r1, i 0)'
    Call ClosePack
    ${If} $Bad == ""
    ${AndIf} $5 != "${PACK_SHA}"
      StrCpy $Bad "Something in this download got damaged."
    ${EndIf}
  ${EndIf}
  Pop $5
  Pop $4
  Pop $3
  Pop $2
  Pop $1
  Pop $0
FunctionEnd

; Puts every file in its place, in the order of pack.txt: whole pieces, the bytes after those, and the name.
Function Unpack
  Push $0
  Push $1
  Push $2
  Push $3
  Push $4
  Push $5
  InitPluginsDir
  File "/oname=$PLUGINSDIR\pack.txt" "pack.txt"
  Call OpenPack
  FileOpen $0 "$PLUGINSDIR\pack.txt" r
  ${DoWhile} $Bad == ""
    ClearErrors
    FileReadUTF16LE $0 $1
    ${If} ${Errors}
      ${Break}
    ${EndIf}
    ${TrimNewLines} "$1" $1
    ${WordFind} "$1" "|" "+1" $2
    ${WordFind} "$1" "|" "+2" $3
    ${WordFind} "$1" "|" "+3" $4
    ${If} $2 == "folder"
      CreateDirectory "$PackTo\$4"
      ${Continue}
    ${EndIf}
    SetFileAttributes "$PackTo\$4" NORMAL
    System::Call 'kernel32::CreateFileW(w "$PackTo\$4", i 0x40000000, i 0, p 0, i 2, i 0x80, p 0) p .s'
    Pop $Out
    ${If} $Out = -1
      StrCpy $Bad "Windows didn't let it write $4."
      ${Break}
    ${EndIf}
    ${Do}
      ${If} $2 > 0
        StrCpy $5 ${PIECE}
        IntOp $2 $2 - 1
      ${Else}
        StrCpy $5 $3
        StrCpy $3 0
      ${EndIf}
      ${If} $5 = 0
        ${Break}
      ${EndIf}
      Call OnePiece
    ${LoopUntil} $Bad != ""
    System::Call 'kernel32::CloseHandle(p $Out)'
  ${Loop}
  FileClose $0
  ${If} $Has <> -1
    Call ClosePack
  ${EndIf}
  ClearErrors
  Pop $5
  Pop $4
  Pop $3
  Pop $2
  Pop $1
  Pop $0
FunctionEnd
; $5 bytes from this file to the open one.
Function OnePiece
  System::Call 'kernel32::ReadFile(p $Has, p $Buffer, i r5, *i .r6, p 0) i .r7'
  ${If} $7 = 0
  ${OrIf} $6 <> $5
    StrCpy $Bad "Windows couldn't read all of this file."
    Return
  ${EndIf}
  System::Call 'kernel32::WriteFile(p $Out, p $Buffer, i r5, *i .r6, p 0) i .r7'
  ${If} $7 = 0
  ${OrIf} $6 <> $5
    StrCpy $Bad "The drive is probably full."
    Return
  ${EndIf}
  Call Move
FunctionEnd

; Only with admin, and only if Unreal put it in the build.
!macro MicrosoftFiles WHERE
  ${If} $Everyone = 1
  ${AndIf} ${FileExists} "${WHERE}\Engine\Extras\Redist\en-us\UEPrereqSetup_x64.exe"
    DetailPrint "Installing Microsoft's files that Unreal games need."
    ExecWait '"${WHERE}\Engine\Extras\Redist\en-us\UEPrereqSetup_x64.exe" /passive /norestart' $0
    DetailPrint "Finished with code $0."
  ${EndIf}
!macroend

; For .onInit: a download that stopped halfway shows right away.
!macro WholeFile
  Call OpenPack
  ${If} $Bad != ""
    MessageBox MB_ICONSTOP "$Bad$\r$\n$\r$\nDownload it again from the dev's website." /SD IDOK
    SetErrorLevel 3
    Quit
  ${EndIf}
  Call ClosePack
!macroend
