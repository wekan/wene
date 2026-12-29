Imports Amiga
Imports CopperSharp.Compiler

Public Class Program
    ' Six cells in row-major order. Each can hold all six cards.
    ' Leave space for a comfortable mouse target, even on a 200-line screen.
    Private Shared Function Pitch(n As Integer) As Integer
        If n <= 3 Then Return 22
        Return 66 \ n
    End Function
    Private Const LeftX As Integer = 90
    Private Const TopY As Integer = 34
    Private Const ColW As Integer = 176
    Private Const LaneH As Integer = 67
    Private Const Slots As Integer = 36

    Private Shared Function Count(board As APTR, cell As Integer) As Integer
        Dim n As Integer = 0
        While n < 6
            If APTR.ReadUInt8(board, cell * 6 + n) = 0 Then Exit While
            n += 1
        End While
        Return n
    End Function

    Private Shared Sub Initial(board As APTR)
        APTR.WriteUInt8(board, 0, 1)
        APTR.WriteUInt8(board, 1, 2)
        APTR.WriteUInt8(board, 6, 3)
        APTR.WriteUInt8(board, 12, 4)
        APTR.WriteUInt8(board, 18, 5)
        APTR.WriteUInt8(board, 24, 6)
    End Sub

    Private Shared Function LoadBoard(board As APTR) As Boolean
        Dim src = DOS.OpenRaw("KanbanVB.dat", DOS.FileMode.OldFile)
        If BPTR.ToUInt32(src) = 0UI Then
            If DOS.IoErr() <> DOS.Error.ObjectNotFound Then Return False
            Initial(board)
            Return True
        End If
        Dim mask As Integer = 0
        Dim gap As Boolean = False
        Dim valid As Boolean = True
        For i As Integer = 0 To Slots - 1
            Dim card = DOS.FGetC(src) - 48
            If i Mod 6 = 0 Then gap = False
            If card = 0 Then
                gap = True
            ElseIf card < 1 OrElse card > 6 OrElse gap Then
                valid = False
                Exit For
            Else
                If (mask And (1 << card)) <> 0 Then
                    valid = False
                    Exit For
                End If
                mask = mask Or (1 << card)
            End If
            APTR.WriteUInt8(board, i, CByte(card))
        Next
        Dim extra = DOS.FGetC(src)
        DOS.Close(src)
        Return valid AndAlso extra = -1 AndAlso mask = 126
    End Function

    Private Shared Function SaveBoard(board As APTR) As Boolean
        Dim f = DOS.OpenRaw("KanbanVB.dat", DOS.FileMode.NewFile)
        If BPTR.ToUInt32(f) = 0UI Then Return False
        Dim ok As Boolean = True
        For i As Integer = 0 To Slots - 1
            If DOS.FPutC(f, 48 + CInt(APTR.ReadUInt8(board, i))) < 0 Then
                ok = False
                Exit For
            End If
        Next
        Dim closed = DOS.Close(f)
        Return ok AndAlso closed <> 0
    End Function

    Private Shared Function Target(board As APTR, x As Integer, y As Integer, src As Integer) As Integer
        If x < LeftX OrElse y < TopY OrElse x >= LeftX + ColW * 3 OrElse y >= TopY + LaneH * 2 Then Return -1
        Dim cell = (x - LeftX) \ ColW + 3 * ((y - TopY) \ LaneH)
        Dim n = Count(board, cell)
        Dim offset = (y - TopY) Mod LaneH
        Dim row As Integer
        If src < 0 Then
            Dim stepY = Pitch(n)
            row = offset \ stepY
            Dim tileHeight = stepY - 1
            If stepY >= 16 Then tileHeight = stepY - 3
            If row >= n OrElse offset Mod stepY >= tileHeight OrElse (x - LeftX) Mod ColW >= ColW - 5 Then Return -1
        Else
            If src \ 6 = cell Then n -= 1
            row = offset \ Pitch(n + 1)
            If row > n Then row = n
        End If
        Return cell * 6 + row
    End Function

    Private Shared Sub MoveCard(board As APTR, src As Integer, dest As Integer)
        Dim item = APTR.ReadUInt8(board, src)
        Dim last = (src \ 6) * 6 + 5
        For i As Integer = src To last - 1
            APTR.WriteUInt8(board, i, APTR.ReadUInt8(board, i + 1))
        Next
        APTR.WriteUInt8(board, last, 0)
        last = (dest \ 6) * 6 + 5
        For j As Integer = last To dest + 1 Step -1
            APTR.WriteUInt8(board, j, APTR.ReadUInt8(board, j - 1))
        Next
        APTR.WriteUInt8(board, dest, item)
    End Sub

    Private Shared Sub Box(rp As UInteger, pen As UInteger, x As Integer, y As Integer, w As Integer, h As Integer)
        Graphics.SetAPen(rp, pen)
        Graphics.RectFill(rp, x, y, x + w - 1, y + h - 1)
    End Sub

    Private Shared Sub Caption(rp As UInteger, x As Integer, y As Integer, label As CString, length As UInteger)
        Graphics.Move(rp, x, y)
        Graphics.Text(rp, CString.ToUInt32(label), length)
    End Sub

    Private Shared Sub Tile(rp As UInteger, card As Integer, x As Integer, y As Integer, h As Integer, active As Boolean)
        Dim bg As UInteger = 2UI
        Dim fg As UInteger = 1UI
        If active Then
            bg = 1UI
            fg = 2UI
        End If
        Box(rp, bg, x, y, 170, h)
        Box(rp, 3UI, x, y, 4, h)
        If h >= 14 Then
            Box(rp, 1UI, x + 1, y + h, 170, 1)
            Box(rp, 1UI, x + 170, y + 1, 1, h)
            Box(rp, 0UI, x + 157, y + h \ 2 - 2, 8, 1)
            Box(rp, 0UI, x + 157, y + h \ 2 + 1, 8, 1)
        End If
        Dim baseline = y + (h - 8) \ 2 + 6
        Graphics.SetAPen(rp, fg)
        Select Case card
            Case 1
                Caption(rp, x + 8, baseline, "01  Test HTTP", 13UI)
            Case 2
                Caption(rp, x + 8, baseline, "02  Add search", 14UI)
            Case 3
                Caption(rp, x + 8, baseline, "03  Build GUI", 13UI)
            Case 4
                Caption(rp, x + 8, baseline, "04  Hello Amiga", 15UI)
            Case 5
                Caption(rp, x + 8, baseline, "05  Write docs", 14UI)
            Case 6
                Caption(rp, x + 8, baseline, "06  Package ZIP", 15UI)
        End Select
    End Sub

    Private Shared Sub PaintCell(rp As UInteger, board As APTR, cell As Integer, selected As Integer)
        Dim x = LeftX + ColW * (cell Mod 3)
        Dim y = TopY + LaneH * (cell \ 3)
        Box(rp, 0UI, x, y, ColW - 1, LaneH - 1)
        Dim n = Count(board, cell)
        Dim stepY = Pitch(n)
        Dim height = stepY - 1
        If stepY >= 16 Then height = stepY - 3
        For i As Integer = 0 To n - 1
            Dim slot = cell * 6 + i
            Tile(rp, CInt(APTR.ReadUInt8(board, slot)), x, y + i * stepY, height, slot = selected)
        Next
    End Sub

    Private Shared Sub Status(rp As UInteger, state As Integer)
        Box(rp, 1UI, 6, 169, 612, 12)
        Graphics.SetAPen(rp, 2UI)
        Select Case state
            Case 1
                Caption(rp, 12, 178, "Release to move  |  Drop outside to cancel", 42UI)
            Case 2
                Caption(rp, 12, 178, "Saved to KanbanVB.dat", 21UI)
            Case 3
                Caption(rp, 12, 178, "Save failed - check disk", 24UI)
            Case Else
                Caption(rp, 12, 178, "Drag a card to another list or swimlane", 39UI)
        End Select
        Caption(rp, 526, 178, "06 CARDS", 8UI)
    End Sub

    Private Shared Sub Paint(rp As UInteger, board As APTR)
        Graphics.SetDrMd(rp, 0UI)
        Box(rp, 0UI, 5, 14, 614, 168)
        Box(rp, 1UI, 6, 15, 612, 16)
        Graphics.SetAPen(rp, 2UI)
        Caption(rp, 12, 26, "KANBAN", 6UI)
        Caption(rp, 98, 26, "TO DO", 5UI)
        Caption(rp, 274, 26, "IN PROGRESS", 11UI)
        Caption(rp, 450, 26, "DONE", 4UI)
        For i As Integer = 0 To 1
            Dim y = TopY + i * LaneH
            Box(rp, 3UI, 6, y, 79, LaneH - 2)
            Graphics.SetAPen(rp, 1UI)
            If i = 0 Then
                Caption(rp, 13, y + 34, "PRODUCT", 7UI)
            Else
                Caption(rp, 13, y + 34, "RELEASE", 7UI)
            End If
        Next
        Box(rp, 1UI, 6, 100, 612, 1)
        Box(rp, 1UI, 265, 32, 1, 135)
        Box(rp, 1UI, 441, 32, 1, 135)
        For cell As Integer = 0 To 5
            PaintCell(rp, board, cell, -1)
        Next
        Status(rp, 0)
    End Sub

    Private Shared Sub Preview(rp As UInteger, board As APTR, src As Integer, prev As Integer, dest As Integer)
        ' Preview a snapped tile without changing the saved order.
        If dest >= 0 AndAlso dest <> src Then MoveCard(board, src, dest)
        PaintCell(rp, board, src \ 6, dest)
        If prev >= 0 AndAlso prev \ 6 <> src \ 6 Then PaintCell(rp, board, prev \ 6, dest)
        If dest >= 0 AndAlso dest \ 6 <> src \ 6 AndAlso (prev < 0 OrElse prev \ 6 <> dest \ 6) Then
            PaintCell(rp, board, dest \ 6, dest)
        End If
        If dest >= 0 AndAlso dest <> src Then MoveCard(board, dest, src)
    End Sub

    Private Shared Sub Events(win As UInteger, board As APTR)
        ' Window.RPort and Window.UserPort in the 68k Intuition ABI.
        Dim windowPtr = APTR.FromPointer(win)
        Dim rp = APTR.ReadUInt32(windowPtr, 50)
        Dim port = APTR.FromPointer(APTR.ReadUInt32(windowPtr, 86))
        Dim src As Integer = -1
        Dim prev As Integer = -1
        Paint(rp, board)
        Do
            Exec.WaitPort(port)
            Dim msg = Exec.GetMsg(port)
            While msg.IsNotNull
                ' Copy IntuiMessage fields before returning the message to Intuition.
                Dim kind = APTR.ReadUInt32(msg, 20)
                Dim code = APTR.ReadUInt16(msg, 24)
                Dim x = CInt(CShort(APTR.ReadUInt16(msg, 32)))
                Dim y = CInt(CShort(APTR.ReadUInt16(msg, 34)))
                Exec.ReplyMsg(msg)
                If kind = &H200UI Then Return
                If kind = 8UI AndAlso code = &H68 Then
                    src = Target(board, x, y, -1)
                    If src >= 0 Then
                        prev = src
                        PaintCell(rp, board, src \ 6, src)
                        Status(rp, 1)
                    End If
                ElseIf src >= 0 AndAlso kind = 16UI Then
                    Dim dst = Target(board, x, y, src)
                    If dst <> prev Then
                        Preview(rp, board, src, prev, dst)
                        prev = dst
                    End If
                ElseIf src >= 0 AndAlso ((kind = 8UI AndAlso code = &HE8) OrElse kind = &H80000UI) Then
                    Dim dest As Integer = -1
                    If kind = 8UI Then dest = Target(board, x, y, src)
                    Dim notice As Integer = 0
                    If dest >= 0 AndAlso dest <> src Then
                        MoveCard(board, src, dest)
                        notice = 2
                        If Not SaveBoard(board) Then notice = 3
                    End If
                    src = -1
                    prev = -1
                    Paint(rp, board)
                    Status(rp, notice)
                End If
                msg = Exec.GetMsg(port)
            End While
        Loop
    End Sub

    Private Shared Function Draw() As Integer
        Dim board = Exec.AllocMem(36UI, Exec.MemoryFlags.Clear)
        If board.IsNull Then Return 20
        If Not LoadBoard(board) Then
            DOS.PutStr("Cannot load KanbanVB.dat" & ChrW(10))
            Exec.FreeMem(board, 36UI)
            Return 20
        End If
        Dim nw = Exec.AllocMem(48UI, Exec.MemoryFlags.Clear)
        If nw.IsNull Then
            Exec.FreeMem(board, 36UI)
            Return 20
        End If
        APTR.WriteUInt16(nw, 0, 8)
        APTR.WriteUInt16(nw, 2, 12)
        APTR.WriteUInt16(nw, 4, 624)
        APTR.WriteUInt16(nw, 6, 185)
        ' Inactive, close, mouse move and mouse buttons. Smart refresh.
        APTR.WriteUInt32(nw, 10, &H80218UI)
        APTR.WriteUInt32(nw, 14, &H2120EUI)
        APTR.WriteUInt32(nw, 26, CString.ToUInt32("KanbanVB  |  Amiga"))
        APTR.WriteUInt16(nw, 46, 1)
        Dim win = Intuition.OpenWindow(nw.Raw)
        Exec.FreeMem(nw, 48UI)
        If win <> 0UI Then
            Events(win, board)
            Intuition.CloseWindow(win)
        End If
        Exec.FreeMem(board, 36UI)
        If win = 0UI Then Return 20
        Return 0
    End Function

    <M68kEntryPoint>
    Public Shared Function Main() As Integer
        Dim d = Exec.OpenLibrary("dos.library", 0)
        If Not d.HasValue Then Return 20
        DOS.DOSLibraryBase = d.Value
        Dim g = Exec.OpenLibrary("graphics.library", 0)
        Dim ui = Exec.OpenLibrary("intuition.library", 0)
        Dim result As Integer = 20
        If g.HasValue AndAlso ui.HasValue Then
            Graphics.GraphicsLibraryBase = g.Value
            Intuition.IntuitionLibraryBase = ui.Value
            result = Draw()
        End If
        If ui.HasValue Then Exec.CloseLibrary(ui.Value)
        If g.HasValue Then Exec.CloseLibrary(g.Value)
        Exec.CloseLibrary(d.Value)
        Return result
    End Function
End Class
