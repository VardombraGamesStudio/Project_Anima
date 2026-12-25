; How the setup looks: dark, with the game's own picture and letters. look.py makes the pictures and the bigger windows.
; This only gives colors to the setup's own window. It changes nothing in Windows, and the letters are gone when it closes.
!define BONE "E4DCCB"
!define DUST "9A988F"
!define EMBER "E0634A"
!define NIGHT "171514"
!define HEAD "0E0D0C"
!define PIT "0A0A09"
!define RUST "4C1712"
Var BigLetters    ; the game's letters, for the titles
Var BoldLetters
Var ArtSize       ; 100, 150 or 200, whichever fits this screen
Var FullPicture

!macro LookShared UN
  ; Gives a window and everything in it the dark colors. Push the window first.
  Function ${UN}Darken
    Exch $0
    Push $1
    Push $2
    Push $3
    SetCtlColors $0 "${BONE}" "${NIGHT}"
    StrCpy $1 0
    ${Do}
      FindWindow $1 "" "" $0 $1
      ${If} $1 = 0
        ${Break}
      ${EndIf}
      System::Call 'user32::GetClassNameW(p r1, w .r2, i 64)'
      System::Call 'user32::GetWindowLongW(p r1, i -16) i .r3'
      ${If} $2 == "Static"
        IntOp $3 $3 & 0x1F
        ${If} $3 <> 14   ; not a picture
          SetCtlColors $1 "${BONE}" "${NIGHT}"
        ${EndIf}
      ${ElseIf} $2 == "Edit"
        SetCtlColors $1 "${BONE}" "${PIT}"
      ${ElseIf} $2 == "Button"
        IntOp $3 $3 & 0x0F
        ${If} $3 = 7   ; a frame around things, not needed here
          ShowWindow $1 ${SW_HIDE}
        ${ElseIf} $3 > 1
          SetCtlColors $1 "${BONE}" "${NIGHT}"
        ${Else}
          ; Windows' own dark buttons. A Windows that doesn't have them keeps the light ones.
          System::Call 'uxtheme::SetWindowTheme(p r1, w "DarkMode_Explorer", p 0)'
        ${EndIf}
      ${EndIf}
    ${Loop}
    Pop $3
    Pop $2
    Pop $1
    Pop $0
  FunctionEnd

  ; Once, when the window opens.
  Function ${UN}DarkWindow
    InitPluginsDir
    System::Call 'user32::GetDC(p 0) p .r0'
    System::Call 'gdi32::GetDeviceCaps(p r0, i 88) i .r1'
    System::Call 'user32::ReleaseDC(p 0, p r0)'
    ${If} $1 <= 110
      StrCpy $ArtSize 100
    ${ElseIf} $1 <= 160
      StrCpy $ArtSize 150
    ${Else}
      StrCpy $ArtSize 200
    ${EndIf}
    File "/oname=$PLUGINSDIR\head-100.bmp" "look/head-100.bmp"
    File "/oname=$PLUGINSDIR\head-150.bmp" "look/head-150.bmp"
    File "/oname=$PLUGINSDIR\head-200.bmp" "look/head-200.bmp"
    SetBrandingImage /IMGID=1046 /RESIZETOFIT "$PLUGINSDIR\head-$ArtSize.bmp"
    ; The game's letters, only for this program.
    File "/oname=$PLUGINSDIR\letters.ttf" "../App/art/IMFellEnglish.ttf"
    System::Call 'gdi32::AddFontResourceExW(w "$PLUGINSDIR\letters.ttf", i 0x10, p 0)'
    CreateFont $BigLetters "IM FELL English" 17 400
    CreateFont $BoldLetters "$(^Font)" "$(^FontSize)" 700

    ; A dark title bar. Older versions of Windows just keep theirs.
    System::Call 'dwmapi::DwmSetWindowAttribute(p $HWNDPARENT, i 20, *i 1, i 4)'
    System::Call 'dwmapi::DwmSetWindowAttribute(p $HWNDPARENT, i 35, *i 0x0C0D0E, i 4)'
    Push $HWNDPARENT
    Call ${UN}Darken
    SetCtlColors $mui.Header.Background "" "${HEAD}"
    SetCtlColors $mui.Header.Text "${BONE}" "${HEAD}"
    SetCtlColors $mui.Header.SubText "${DUST}" "${HEAD}"
    SendMessage $mui.Header.Text ${WM_SETFONT} $BigLetters 1
    SetCtlColors $mui.Branding.Text "${DUST}" "${NIGHT}"
    ShowWindow $mui.Branding.Background ${SW_HIDE}
    SetCtlColors $mui.Line.Standard "" "${RUST}"
    SetCtlColors $mui.Line.FullWindow "" "${RUST}"
    GetDlgItem $0 $HWNDPARENT 1036
    SetCtlColors $0 "" "${RUST}"
  FunctionEnd

  Function ${UN}DropLetters
    System::Call 'gdi32::RemoveFontResourceExW(w "$PLUGINSDIR\letters.ttf", i 0x10, p 0)'
  FunctionEnd

  ; NSIS' own pages: the agreement, the choices, the folders and the copying.
  Function ${UN}DarkPage
    Push $0
    Push $1
    FindWindow $0 "#32770" "" $HWNDPARENT
    Push $0
    Call ${UN}Darken
    GetDlgItem $1 $0 1004                                ; the bar
    ${If} $1 <> 0
      System::Call 'uxtheme::SetWindowTheme(p r1, w " ", w " ")'
      SendMessage $1 0x409 0 0x181F8F                    ; its color, as blue, green, red
      SendMessage $1 0x2001 0 0x090A0A
    ${EndIf}
    GetDlgItem $1 $0 1032                                ; the list of choices
    ${If} $1 <> 0
      SendMessage $1 0x111D 0 0x090A0A
      SendMessage $1 0x111E 0 0xCBDCE4
    ${EndIf}
    Pop $1
    Pop $0
  FunctionEnd
!macroend
!insertmacro LookShared ""
!insertmacro LookShared "un."
Function un.onGUIEnd
  Call un.DropLetters
FunctionEnd

; The first and last page have no header, but the big picture on the left.
Function FullPage
  GetDlgItem $0 $HWNDPARENT 1036
  ShowWindow $0 ${SW_HIDE}
  ShowWindow $mui.Header.Background ${SW_HIDE}
  ShowWindow $mui.Header.Text ${SW_HIDE}
  ShowWindow $mui.Header.SubText ${SW_HIDE}
  ShowWindow $mui.Header.Image ${SW_HIDE}
  nsDialogs::Create 1044
  Pop $1
  File "/oname=$PLUGINSDIR\side-100.bmp" "look/side-100.bmp"
  File "/oname=$PLUGINSDIR\side-150.bmp" "look/side-150.bmp"
  File "/oname=$PLUGINSDIR\side-200.bmp" "look/side-200.bmp"
  ${NSD_CreateBitmap} 0 0 150u 238u ""
  Pop $0
  ${NSD_SetStretchedBitmap} $0 "$PLUGINSDIR\side-$ArtSize.bmp" $FullPicture
FunctionEnd
Function ShowFullPage
  nsDialogs::Show
  ${NSD_FreeImage} $FullPicture
  GetDlgItem $0 $HWNDPARENT 1036
  ShowWindow $0 ${SW_SHOW}
  ShowWindow $mui.Header.Background ${SW_SHOW}
  ShowWindow $mui.Header.Text ${SW_SHOW}
  ShowWindow $mui.Header.SubText ${SW_SHOW}
  ShowWindow $mui.Header.Image ${SW_SHOW}
FunctionEnd

; A tick box or a round one, with its words as a part of their own next to it. Windows draws a tick box's own words in black,
; and those can't be read on a dark page. The words are still in there, for programs that read the screen aloud.
; KIND is Checkbox or RadioButton. A click on the words has to do the same, so WORDS gets a function for that.
!macro DarkBox KIND BOX WORDS LEFT TOP WIDTH TEXT CLICK
  ${NSD_Create${KIND}} ${LEFT}u ${TOP}u 9u 10u "${TEXT}"
  Pop ${BOX}
  !define /math WORDS_LEFT ${LEFT} + 13
  ${NSD_CreateLabel} ${WORDS_LEFT}u ${TOP}u ${WIDTH}u 10u "${TEXT}"
  Pop ${WORDS}
  ${NSD_AddStyle} ${WORDS} 0x100   ; it can be clicked
  ${NSD_OnClick} ${WORDS} ${CLICK}
  !undef WORDS_LEFT
!macroend
