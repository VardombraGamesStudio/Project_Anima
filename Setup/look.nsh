; How the setup looks: the same moon rock edge, reaper and letters as the tester tools. look.py makes the pictures and the bigger windows.
; This only gives colors to the setup's own window. It changes nothing in Windows, and the letters are gone when it closes.
!define BONE "EFE6D8"
!define DUST "B3A99E"
!define EMBER "E8604A"
!define NIGHT "151011"
!define PIT "190E0F"
!define RUST "5A2A27"
Var BigLetters    ; the game's letters, for the titles
Var BoldLetters
Var ArtSize       ; 100, 150 or 200, whichever fits this screen
Var Behind        ; the picture behind everything, with the frame
Var PagePicture
Var FirstPicture

; Takes the light edge off a box, and gives it Windows' own dark scroll bar. A Windows that doesn't have that one keeps the light one.
!macro Flat
  System::Call 'uxtheme::SetWindowTheme(p r1, w "DarkMode_Explorer", p 0)'
  System::Call 'user32::GetWindowLongW(p r1, i -20) i .r3'
  IntOp $3 $3 & 0xFFFFFDFF
  System::Call 'user32::SetWindowLongW(p r1, i -20, i r3)'
  System::Call 'user32::SetWindowPos(p r1, p 0, i 0, i 0, i 0, i 0, i 0x37)'
!macroend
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
        SendMessage $1 0xD3 3 0x60006   ; a little room on both sides
        !insertmacro Flat
      ${ElseIf} $2 == "SysListView32"
      ${OrIf} $2 == "SysTreeView32"
      ${OrIf} $2 == "RichEdit20A"
      ${OrIf} $2 == "RichEdit20W"
        !insertmacro Flat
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
    ShowWindow $mui.Header.Image ${SW_HIDE}
    ShowWindow $mui.Header.Background ${SW_HIDE}
    File "/oname=$PLUGINSDIR\page-100.bmp" "look\page-100.bmp"
    File "/oname=$PLUGINSDIR\page-150.bmp" "look\page-150.bmp"
    File "/oname=$PLUGINSDIR\page-200.bmp" "look\page-200.bmp"
    ; As big as the window, and under everything else in it. The style: a picture that never paints over what's on top.
    System::Call '*(i, i, i, i) p .r0'
    System::Call 'user32::GetClientRect(p $HWNDPARENT, p r0)'
    System::Call '*$0(i, i, i .r1, i .r2)'
    System::Free $0
    System::Call 'user32::CreateWindowExW(i 0, w "STATIC", w "", i 0x5400000E, i 0, i 0, i r1, i r2, p $HWNDPARENT, p 0, p 0, p 0) p .s'
    Pop $Behind
    System::Call 'user32::LoadImageW(p 0, w "$PLUGINSDIR\page-$ArtSize.bmp", i 0, i r1, i r2, i 0x10) p .s'
    Pop $PagePicture
    SendMessage $Behind 0x172 0 $PagePicture
    System::Call 'user32::SetWindowPos(p $Behind, p 1, i 0, i 0, i 0, i 0, i 0x13)'
    ; The game's letters, only for this program.
    File "/oname=$PLUGINSDIR\letters.ttf" "..\App\art\GrenzeGotisch.ttf"
    System::Call 'gdi32::AddFontResourceExW(w "$PLUGINSDIR\letters.ttf", i 0x10, p 0)'
    CreateFont $BigLetters "Grenze Gotisch" 19 400
    CreateFont $BoldLetters "$(^Font)" "$(^FontSize)" 700

    ; A dark title bar. Older versions of Windows just keep theirs.
    System::Call 'dwmapi::DwmSetWindowAttribute(p $HWNDPARENT, i 20, *i 1, i 4)'
    System::Call 'dwmapi::DwmSetWindowAttribute(p $HWNDPARENT, i 35, *i 0x111015, i 4)'
    Push $HWNDPARENT
    Call ${UN}Darken
    SetCtlColors $mui.Header.Text "${BONE}" "${NIGHT}"
    SetCtlColors $mui.Header.SubText "${DUST}" "${NIGHT}"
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
    System::Call 'gdi32::DeleteObject(p $PagePicture)'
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
      SendMessage $1 0x409 0 0x120E8E                    ; its color, as blue, green, red
      SendMessage $1 0x2001 0 0x0F0E19
    ${EndIf}
    GetDlgItem $1 $0 1032                                ; the list of choices
    ${If} $1 <> 0
      SendMessage $1 0x111D 0 0x0F0E19
      SendMessage $1 0x111E 0 0xD8E6EF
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

!macro Header SHOW
  GetDlgItem $0 $HWNDPARENT 1036
  ShowWindow $0 ${SHOW}
  ShowWindow $mui.Header.Text ${SHOW}
  ShowWindow $mui.Header.SubText ${SHOW}
!macroend
; The first and last page have the whole reaper and the logo, and no header.
Function FullPage
  !insertmacro Header ${SW_HIDE}
  ${If} $FirstPicture = 0
    File "/oname=$PLUGINSDIR\first-100.bmp" "look\first-100.bmp"
    File "/oname=$PLUGINSDIR\first-150.bmp" "look\first-150.bmp"
    File "/oname=$PLUGINSDIR\first-200.bmp" "look\first-200.bmp"
    System::Call '*(i, i, i, i) p .r0'
    System::Call 'user32::GetClientRect(p $HWNDPARENT, p r0)'
    System::Call '*$0(i, i, i .r1, i .r2)'
    System::Free $0
    System::Call 'user32::LoadImageW(p 0, w "$PLUGINSDIR\first-$ArtSize.bmp", i 0, i r1, i r2, i 0x10) p .s'
    Pop $FirstPicture
  ${EndIf}
  SendMessage $Behind 0x172 0 $FirstPicture
  nsDialogs::Create 1044
  Pop $1
FunctionEnd
Function ShowFullPage
  nsDialogs::Show
  SendMessage $Behind 0x172 0 $PagePicture
  !insertmacro Header ${SW_SHOW}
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
