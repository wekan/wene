Imports Amiga
Imports CopperSharp.Compiler

Public Class Program

    Private Const LeftX As Integer = 92
    Private Const TopY As Integer = 46
    Private Const Pitch As Integer = 17
    Private Shared wide, high, cols, rows, colW, totalRows, numLists, numLanes As Integer
    Private Shared leftCol, firstRow, selected, editing, notice, scroll As Integer
    Private Shared editSlot, length, anchor, origin As Integer
    Private Shared deleting, mapped As Boolean

    Private Shared Function Limit(n As Integer, maximum As Integer) As Integer
        If n < 0 Then Return 0
        If n > maximum Then Return maximum
        Return n
    End Function

    Private Shared Function LaneRows(b As APTR, lane As Integer) As Integer
#If SQLITE_BOARD Then
        Return APTR.ReadUInt8(packet,(Lanes+lane)*128+115)
#Else
        Dim size As Integer = 3
        For c As Integer = 0 To numLists - 1
            Dim wanted = Count(b, lane * Axis + c) + 1
            If wanted > size Then size = wanted
        Next
        Return size
#End If
    End Function

    Private Shared Sub Layout(b As APTR)
#If SQLITE_BOARD Then
        If Not Refresh(b,0) Then failed = True
#Else
        numLists = 0
        numLanes = 0
        While numLists < Axis AndAlso Available(b, Lists + numLists)
            numLists += 1
        End While
        While numLanes < Axis AndAlso Available(b, Lanes + numLanes)
            numLanes += 1
        End While
        totalRows = 0
        For lane As Integer = 0 To numLanes - 1
            totalRows += LaneRows(b, lane)
        Next
        cols = Limit((wide - 110) \ 150, numLists)
        rows = (high - 81) \ Pitch
        colW = (wide - 110) \ cols
        leftCol = Limit(leftCol, Limit(numLists - cols, Axis))
        firstRow = Limit(firstRow, Limit(totalRows - rows, Slots))
#End If
    End Sub

    Private Shared Function ViewRow() As Integer
#If SQLITE_BOARD Then
        Return 0
#Else
        Return firstRow
#End If
    End Function

    Private Shared Function ViewCol() As Integer
#If SQLITE_BOARD Then
        Return 0
#Else
        Return leftCol
#End If
    End Function

    Private Shared Function LaneAt(b As APTR, row As Integer) As Integer
        For i As Integer = 0 To numLanes - 1
            row -= LaneRows(b, i)
            If row < 0 Then Return i
        Next
        Return -1
    End Function

    Private Shared Function Target(b As APTR, x As Integer, y As Integer, src As Integer) As Integer
        If x < LeftX OrElse y < TopY OrElse x >= LeftX + colW * cols OrElse y >= TopY + Pitch * rows Then Return -1
        Dim row = ViewRow() + (y - TopY) \ Pitch
        Dim lane = LaneAt(b, row)
        If lane < 0 Then Return -1
        For i As Integer = 0 To lane - 1
            row -= LaneRows(b, i)
        Next
        Dim cell = lane * Axis + ViewCol() + (x - LeftX) \ colW
        Dim n = Count(b, cell)
        If src >= 0 AndAlso src \ Capacity = cell Then n -= 1
        If row > n Then row = n
        If row >= Capacity Then Return -1
        Return cell * Capacity + row
    End Function

    Private Shared Sub RemoveAt(b As APTR, src As Integer)
        Dim last = (src \ Capacity + 1) * Capacity - 1
        For i As Integer = src To last - 1
            APTR.WriteUInt8(b, i, APTR.ReadUInt8(b, i + 1))
        Next
        APTR.WriteUInt8(b, last, 0)
    End Sub

    Private Shared Sub MoveCard(b As APTR, src As Integer, dest As Integer)
        Dim item = APTR.ReadUInt8(b, src)
        RemoveAt(b, src)
        For j As Integer = (dest \ Capacity + 1) * Capacity - 1 To dest + 1 Step -1
            APTR.WriteUInt8(b, j, APTR.ReadUInt8(b, j - 1))
        Next
        APTR.WriteUInt8(b, dest, item)
    End Sub

    Private Shared Sub CopyBytes(b As APTR, dest As Integer, src As Integer, n As Integer)
        For i As Integer = 0 To n - 1
            APTR.WriteUInt8(b, dest + i, APTR.ReadUInt8(b, src + i))
        Next
    End Sub

    Private Shared Function RemoveAxis(b As APTR, id As Integer) As Boolean
        Dim base = Lists
        Dim size = numLists
        Dim stride As Integer = 1
        Dim other As Integer = Axis
        If id >= Lanes Then
            base = Lanes
            size = numLanes
            stride = Axis
            other = 1
        End If
        If size <= 1 Then Return False
        For i As Integer = 0 To Axis - 1
            If Count(b, (id - base) * stride + i * other) > 0 Then Return False
        Next
        For pos As Integer = id To base + size - 2
            CopyBytes(b, Title(pos), Title(pos + 1), 32)
            For j As Integer = 0 To Axis - 1
                Dim dest = ((pos - base) * stride + j * other) * Capacity
                CopyBytes(b, dest, dest + stride * Capacity, Capacity)
            Next
        Next
        For k As Integer = 0 To Axis - 1
            Dim start = ((size - 1) * stride + k * other) * Capacity
            For idx As Integer = 0 To Capacity - 1
                APTR.WriteUInt8(b, start + idx, 0)
            Next
        Next
        ClearTitle(b, base + size - 1)
        Return True
    End Function

    Private Shared Sub ClearTitle(b As APTR, id As Integer)
        For i As Integer = 0 To 31
            APTR.WriteUInt8(b, Title(id) + i, 0)
        Next
    End Sub

    Private Shared Sub BeginEdit(b As APTR, id As Integer, slot As Integer)
#If SQLITE_BOARD Then
        If Available(b,id) AndAlso Not MayRename(id) Then
            notice = 9
            Return
        End If
        If APTR.ReadUInt8(packet,id*128+120) <> 0 Then
            notice = 7
            Return
        End If
#End If
        If mapped AndAlso Not Available(b,id) Then
            notice = 6
            Return
        End If
        editing = id
        editSlot = slot
        deleting = False
        length = APTR.ReadUInt8(b, Title(id))
        CopyBytes(b, DataSize, Title(id) + 1, length)
    End Sub

    Private Shared Sub Commit(b As APTR)
        notice = 2
#If SQLITE_BOARD Then
        StoreChange(b, -1)
#Else
        If Not SaveBoard(b) Then notice = 3
#End If
        selected = -1
        editing = 0
    End Sub

    Private Shared Sub Key(b As APTR, code As Integer)
        If code = 27 Then
            editing = 0
            deleting = False
            notice = 0
        ElseIf deleting Then
            If code <> 13 Then Return
            notice = 4
            If editing < Lists Then
                RemoveAt(b, editSlot)
                ClearTitle(b, editing)
                Commit(b)
            ElseIf RemoveAxis(b, editing) Then
                Commit(b)
            End If
            deleting = False
            editing = 0
        ElseIf code = 127 AndAlso Available(b, editing) Then
            If mapped Then
                notice = 6
                editing = 0
                Return
            End If
            deleting = True
        ElseIf code = 8 Then
            If length > 0 Then length -= 1
        ElseIf code = 21 Then
            length = 0
        ElseIf code = 13 Then
            Dim meaningful As Boolean = False
            For j As Integer = 0 To length - 1
                If APTR.ReadUInt8(b, DataSize + j) > 32 Then meaningful = True
            Next
            If Not meaningful Then Return
            Dim adding = Not Available(b, editing)
            If adding Then
                If editing < Lists Then
                    APTR.WriteUInt8(b, editSlot, CByte(editing))
                ElseIf editing < Lanes Then
                    leftCol = numLists
                Else
                    firstRow = totalRows
                End If
            End If
            ClearTitle(b, editing)
            APTR.WriteUInt8(b, Title(editing), CByte(length))
            CopyBytes(b, Title(editing) + 1, DataSize, length)
            Commit(b)
        ElseIf length < 31 AndAlso ((code >= 32 AndAlso code <= 126) OrElse (code >= 160 AndAlso code <= 255)) Then
            APTR.WriteUInt8(b, DataSize + length, CByte(code))
            length += 1
        End If
    End Sub

    Private Shared Sub Box(rp As UInteger, pen As UInteger, x As Integer, y As Integer, w As Integer, h As Integer)
        Graphics.SetAPen(rp, pen)
        Graphics.RectFill(rp, x, y, x + w - 1, y + h - 1)
    End Sub

    Private Shared Sub Caption(rp As UInteger, x As Integer, y As Integer, label As CString, length As UInteger)
        Graphics.Move(rp, x, y)
        Graphics.Text(rp, CString.ToUInt32(label), length)
    End Sub

    Private Shared Function Draw() As Integer
        Dim board = Exec.AllocMem(BufferSize, Exec.MemoryFlags.Clear)
        If board.IsNull Then Return 20
#If SQLITE_BOARD Then
        mapped = True
#Else
        If Not LoadBoard(board) Then
            DOS.PutStr("Cannot load KanbanVB.dat" & ChrW(10))
            Exec.FreeMem(board, BufferSize)
            Return 20
        End If
#End If
        Dim nw = Exec.AllocMem(48UI, Exec.MemoryFlags.Clear)
        If nw.IsNull Then
            Exec.FreeMem(board, BufferSize)
            Return 20
        End If
        APTR.WriteUInt16(nw, 0, 8)
        APTR.WriteUInt16(nw, 2, 12)
        APTR.WriteUInt16(nw, 4, 624)
        APTR.WriteUInt16(nw, 6, 185)
        ' NEWSIZE, VANILLAKEY, inactive, close, mouse move and mouse buttons.
        APTR.WriteUInt32(nw, 10, &H28021AUI)
        ' Reserve the bottom border for the sizing gadget.
        APTR.WriteUInt32(nw, 14, &H2122FUI)
        APTR.WriteUInt32(nw, 26, CString.ToUInt32("KanbanVB  |  Amiga"))
        APTR.WriteUInt16(nw, 38, 420)
        APTR.WriteUInt16(nw, 40, 128)
        APTR.WriteUInt16(nw, 42, 1600)
        APTR.WriteUInt16(nw, 44, 1000)
        APTR.WriteUInt16(nw, 46, 1)
        Dim win = Intuition.OpenWindow(nw.Raw)
        Exec.FreeMem(nw, 48UI)
        If win <> 0UI Then
            httpPort = 18087
            Events(win, board)
            StopHttp()
            Intuition.CloseWindow(win)
#If SQLITE_BOARD Then
            If detailId > 0 Then CloseDetail()
            If failed Then win = 0UI
#End If
        End If
        Exec.FreeMem(board, BufferSize)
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
#If SQLITE_BOARD Then
            exchange = Exec.AllocMem(ExchangeSize,Exec.MemoryFlags.Clear)
            If exchange.IsNotNull Then
                packet = APTR.FromPointer(APTR.ToUInt32(exchange)+4UI)
                detailLines = APTR.FromPointer(APTR.ToUInt32(packet)+CUInt(PacketSize))
                result = Draw()
                Exec.FreeMem(exchange,ExchangeSize)
            End If
#Else
            result = Draw()
#End If
        End If
        If ui.HasValue Then Exec.CloseLibrary(ui.Value)
        If g.HasValue Then Exec.CloseLibrary(g.Value)
        Exec.CloseLibrary(d.Value)
        Return result
    End Function
End Class
