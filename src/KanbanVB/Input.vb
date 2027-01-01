Imports Amiga

Partial Public Class Program
    Private Shared Sub ResizeWindow(ptr As APTR)
        wide = CInt(APTR.ReadUInt16(ptr, 8))
        high = CInt(APTR.ReadUInt16(ptr, 10))
        If wide < 420 Then wide = 420
        If high < 128 Then high = 128
        selected = -1
        scroll = 0
    End Sub

    Private Shared Sub BeginScroll(direction As Integer, pos As Integer, track As Integer, shown As Integer, total As Integer, current As Integer)
        If shown >= total Then Return
        Dim size = Thumb(track, shown, total)
        Dim start = current * (track - size) \ (total - shown)
        If pos >= start AndAlso pos < start + size Then
            scroll = direction
            anchor = pos
            origin = current
        Else
            If pos < start Then
                current -= shown
            Else
                current += shown
            End If
            If direction = 1 Then
                leftCol = current
            Else
                firstRow = current
            End If
        End If
    End Sub

    Private Shared Sub Slide(x As Integer, y As Integer)
        If scroll = 1 Then
            Dim track = cols * colW
            Dim span = track - Thumb(track, cols, numLists)
            If span > 0 Then leftCol = origin + (x - LeftX - anchor) * (numLists - cols) \ span
        Else
            Dim track = rows * Pitch
            Dim span = track - Thumb(track, rows, totalRows)
            If span > 0 Then firstRow = origin + (y - TopY - anchor) * (totalRows - rows) \ span
        End If
    End Sub

    Private Shared Function Press(b As APTR, x As Integer, y As Integer) As Integer
        If editing > 0 Then
            If y < high - 25 OrElse y >= high - 10 Then Return -1
            If x >= 273 AndAlso x < 309 Then
                Key(b, 13)
            ElseIf x >= 309 AndAlso x < 355 Then
                Key(b, 27)
            ElseIf x >= 355 AndAlso x < 400 Then
                Key(b, 127)
            End If
            Return -1
        End If
        notice = 0
        If y >= 15 AndAlso y < 29 Then
            If x >= 90 AndAlso x < 160 Then
                If numLists = Axis Then
                    notice = 5
                Else
                    BeginEdit(b, Lists + numLists, -1)
                End If
            ElseIf x >= 168 AndAlso x < 266 Then
                If numLanes = Axis Then
                    notice = 5
                Else
                    BeginEdit(b, Lanes + numLanes, -1)
                End If
            End If
        ElseIf y >= 30 AndAlso y < TopY Then
            If x >= LeftX AndAlso x < LeftX + cols * colW Then BeginEdit(b, Lists + ViewCol() + (x - LeftX) \ colW, -1)
        ElseIf y >= high - 34 AndAlso y < high - 25 AndAlso x >= LeftX AndAlso x < LeftX + cols * colW Then
            BeginScroll(1, x - LeftX, cols * colW, cols, numLists, leftCol)
        ElseIf y >= TopY AndAlso y < TopY + rows * Pitch Then
            If x >= wide - 17 Then
                BeginScroll(2, y - TopY, rows * Pitch, rows, totalRows, firstRow)
            ElseIf x < LeftX Then
                Dim lane = LaneAt(b, ViewRow() + (y - TopY) \ Pitch)
                If lane >= 0 Then BeginEdit(b, Lanes + lane, -1)
            Else
                Dim slot = Target(b, x, y, -1)
                If slot < 0 Then Return -1
                If APTR.ReadUInt8(b, slot) <> 0 Then
                    notice = 1
                    selected = slot
                    Return slot
                End If
                For card As Integer = 1 To Capacity
                    If Not Available(b, card) Then
                        BeginEdit(b, card, slot)
                        Return -1
                    End If
                Next
                notice = 5
            End If
        End If
        Return -1
    End Function

    Private Shared Sub Events(win As UInteger, b As APTR)
        Dim ptr = APTR.FromPointer(win)
        Dim rp = APTR.ReadUInt32(ptr, 50)
        Dim port = APTR.FromPointer(APTR.ReadUInt32(ptr, 86))
        Dim src As Integer = -1
        Dim prev As Integer = -1
        Dim moved As Boolean = False
        ResizeWindow(ptr)
        Paint(rp, b)
#If SQLITE_BOARD Then
        If Not failed Then
            DOS.PutStr("SQLite board ready." & ChrW(10))
            DOS.Flush(DOS.Output())
        End If
#End If
        Do
#If SQLITE_BOARD Then
            If failed Then Return
#End If
            If serving Then
                PollHttp(b)
            Else
                Exec.WaitPort(port)
            End If
            Dim msg = Exec.GetMsg(port)
            While msg.IsNotNull
#If SQLITE_BOARD Then
                If failed Then
                    Exec.ReplyMsg(msg)
                    Return
                End If
#End If
                Dim kind = APTR.ReadUInt32(msg, 20)
                Dim code = APTR.ReadUInt16(msg, 24)
                Dim x = CInt(CShort(APTR.ReadUInt16(msg, 32)))
                Dim y = CInt(CShort(APTR.ReadUInt16(msg, 34)))
                Exec.ReplyMsg(msg)
                If kind = &H200UI Then Return
                If calMode <> 0 Then
                    If kind = 2UI Then ResizeWindow(ptr)
                    If kind = 8UI AndAlso code = &H68 Then CalendarClick(b,x,y)
                    If kind = &H200000UI Then CalKey(b,CInt(code))
                    If kind <> 16UI Then Paint(rp,b)
                    msg = Exec.GetMsg(port)
                    Continue While
                End If
                If settings Then
                    If kind = 2UI Then ResizeWindow(ptr)
                    If kind = 8UI AndAlso code = &H68 Then DesktopClick(x,y)
                    If kind = &H200000UI Then DesktopKey(CInt(code))
                    If kind <> 16UI Then Paint(rp,b)
                    msg = Exec.GetMsg(port)
                    Continue While
                End If
#If SQLITE_BOARD Then
                If detailId > 0 Then
                    If kind = 2UI Then
                        CloseDetail()
                        ResizeWindow(ptr)
                    ElseIf kind = &H200000UI Then
                        DetailKey(b,code)
                    ElseIf kind = 8UI AndAlso code = &H68 Then
                        If y >= 15 AndAlso y < 30 Then
                            If x < 90 Then
                                DetailKey(b,27)
                            Else
                                DetailKey(b,13)
                            End If
                        ElseIf y >= high-25 AndAlso y < high-10 Then
                            If x < 116 Then
                                DetailKey(b,80)
                            ElseIf x >= wide-110 Then
                                DetailKey(b,78)
                            Else
                                DetailKey(b,27)
                            End If
                        End If
                    End If
                    If kind <> 16UI Then Paint(rp,b)
                    msg = Exec.GetMsg(port)
                    Continue While
                End If
#End If
                If editing = 0 AndAlso src < 0 AndAlso scroll = 0 AndAlso
                   ((kind = 8UI AndAlso code = &H68 AndAlso y >= 15 AndAlso y < 30 AndAlso x >= 404 AndAlso x < 480) OrElse
                   (kind = &H200000UI AndAlso (code = 67 OrElse code = 99))) Then
                    CalKey(b,67)
                    Paint(rp,b)
                ElseIf editing = 0 AndAlso src < 0 AndAlso scroll = 0 AndAlso
                   ((kind = 8UI AndAlso code = &H68 AndAlso y >= 15 AndAlso y < 30 AndAlso x >= 278 AndAlso x < 404) OrElse
                   (kind = &H200000UI AndAlso (code = 68 OrElse code = 100))) Then
                    settings = True
                    freshPort = True
                    Paint(rp,b)
                ElseIf kind = 2UI OrElse kind = &H80000UI Then
                    src = -1
                    notice = 0
                    ResizeWindow(ptr)
                    Paint(rp, b)
                ElseIf kind = &H200000UI AndAlso editing > 0 Then
                    Key(b, code)
                    If editing > 0 Then
                        Footer(rp, b)
                    Else
                        Paint(rp, b)
                    End If
                ElseIf kind = 8UI AndAlso code = &H68 Then
                    src = Press(b, x, y)
#If SQLITE_BOARD Then
                    If src >= 0 Then
                        Dim cardId = CInt(APTR.ReadUInt8(b,src))
                        dragFacts = CardFacts(cardId)
                        CopyBytes(packet,72,cardId*128+64,48)
                    End If
#End If
                    prev = src
                    moved = False
                    Paint(rp, b)
                ElseIf kind = 16UI AndAlso scroll <> 0 Then
                    Slide(x, y)
                    Paint(rp, b)
                ElseIf kind = 16UI AndAlso src >= 0 Then
                    ' Hover over a header or scrollbar to reach an offscreen cell.
                    If y < TopY AndAlso firstRow > 0 Then firstRow -= 1
                    If y >= TopY + rows * Pitch AndAlso firstRow + rows < totalRows Then firstRow += 1
                    If x < LeftX AndAlso leftCol > 0 Then leftCol -= 1
                    If x >= wide - 17 AndAlso leftCol + cols < numLists Then leftCol += 1
#If SQLITE_BOARD Then
                    ' Page slots are reused. Keep the original document ID in the header.
                    If oldLeft <> leftCol OrElse oldTop <> firstRow Then src = Slots
#End If
                    Dim dst = Target(b, x, y, src)
                    If dst <> prev OrElse dst < 0 Then
                        moved = True
                        selected = dst
#If Not SQLITE_BOARD Then
                        If dst >= 0 AndAlso dst <> src Then MoveCard(b, src, dst)
#End If
                        Paint(rp, b)
#If Not SQLITE_BOARD Then
                        If dst >= 0 AndAlso dst <> src Then MoveCard(b, dst, src)
                        Layout(b)
#End If
                        prev = dst
                    End If
                ElseIf kind = 8UI AndAlso code = &HE8 Then
                    If scroll <> 0 Then
                        Slide(x, y)
                        scroll = 0
                        Paint(rp, b)
                    ElseIf src >= 0 Then
                        Dim dest = Target(b, x, y, src)
                        selected = -1
                        notice = 0
                        If dest >= 0 AndAlso dest <> src Then
#If SQLITE_BOARD Then
                            StoreChange(b,dest)
#Else
                            MoveCard(b, src, dest)
                            Commit(b)
#End If
                        ElseIf dest = src AndAlso Not moved Then
#If SQLITE_BOARD Then
                            OpenDetail(b,src)
#Else
                            BeginEdit(b, APTR.ReadUInt8(b, src), src)
#End If
                        End If
                        src = -1
                        Paint(rp, b)
                    End If
                End If
                msg = Exec.GetMsg(port)
            End While
        Loop
    End Sub
End Class
