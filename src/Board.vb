Imports Amiga

' Shared by the Intuition editor and the read-only HTTP view.
' Cell order is lane-major. A cell holds up to 24 nonzero card IDs,
' followed by zeroes. Titles 1..24 are cards, 25..30 lists, 31..36 lanes.
Partial Public Class Program
    Private Const Capacity As Integer = 24
    Private Const Axis As Integer = 6
#If SQLITE_BOARD Then
    ' Up to 6 columns by 24 visible rows. Two edge lanes may be partial.
    Private Const Slots As Integer = Capacity * Axis * 9
    Private Const Lists As Integer = 145
    Private Const Lanes As Integer = 151
    Private Const DataSize As Integer = Slots + 159 * 32
    Private Const BufferSize As UInteger = DataSize + 64
#Else
    Private Const Slots As Integer = Capacity * Axis * Axis
    Private Const Lists As Integer = 25
    Private Const Lanes As Integer = 31
    Private Const DataSize As Integer = Slots + 36 * 32
    Private Const BufferSize As UInteger = 2080UI
#End If

    Private Shared Function Title(id As Integer) As Integer
        Return Slots + (id - 1) * 32
    End Function

    Private Shared Function Available(b As APTR, id As Integer) As Boolean
        Return APTR.ReadUInt8(b, Title(id)) <> 0
    End Function

    Private Shared Function Count(b As APTR, cell As Integer) As Integer
        Dim n As Integer = 0
        While n < Capacity AndAlso APTR.ReadUInt8(b, cell * Capacity + n) <> 0
            n += 1
        End While
        Return n
    End Function

#If Not SQLITE_BOARD Then
    Private Shared Sub Label(b As APTR, id As Integer, value As CString)
        Dim p = APTR.FromPointer(CString.ToUInt32(value))
        Dim n As Integer = 0
        While n < 31 AndAlso APTR.ReadUInt8(p, n) <> 0
            APTR.WriteUInt8(b, Title(id) + 1 + n, APTR.ReadUInt8(p, n))
            n += 1
        End While
        APTR.WriteUInt8(b, Title(id), CByte(n))
    End Sub

    Private Shared Sub Defaults(b As APTR)
        Label(b, 1, "Test HTTP")
        Label(b, 2, "Add search")
        Label(b, 3, "Build GUI")
        Label(b, 4, "Hello Amiga")
        Label(b, 5, "Write docs")
        Label(b, 6, "Package ZIP")
        Label(b, Lists, "TO DO")
        Label(b, Lists + 1, "IN PROGRESS")
        Label(b, Lists + 2, "DONE")
        Label(b, Lanes, "PRODUCT")
        Label(b, Lanes + 1, "RELEASE")
    End Sub

    Private Shared Function ValidBoard(b As APTR) As Boolean
        Dim expected As Integer = 0
        For id As Integer = 1 To 36
            Dim off = Title(id)
            Dim n = CInt(APTR.ReadUInt8(b, off))
            If n > 31 Then Return False
            For j As Integer = 1 To n
                Dim ch = APTR.ReadUInt8(b, off + j)
                If ch < 32 OrElse (ch >= 127 AndAlso ch < 160) Then Return False
            Next
            If id <= Capacity AndAlso n > 0 Then expected = expected Or (1 << id)
        Next
        If Not Available(b, Lists) OrElse Not Available(b, Lanes) Then Return False
        For i As Integer = 1 To Axis - 1
            If Available(b, Lists + i) AndAlso Not Available(b, Lists + i - 1) Then Return False
            If Available(b, Lanes + i) AndAlso Not Available(b, Lanes + i - 1) Then Return False
        Next
        For slot As Integer = 0 To Slots - 1
            Dim card = CInt(APTR.ReadUInt8(b, slot))
            If card = 0 Then Continue For
            If card > Capacity OrElse (expected And (1 << card)) = 0 Then Return False
            If slot Mod Capacity <> 0 AndAlso APTR.ReadUInt8(b, slot - 1) = 0 Then Return False
            Dim cell = slot \ Capacity
            If Not Available(b, Lists + cell Mod Axis) OrElse Not Available(b, Lanes + cell \ Axis) Then Return False
            expected = expected And Not (1 << card)
        Next
        Return expected = 0
    End Function

    Private Shared Function LoadBoard(b As APTR) As Boolean
        ' Caller supplies a cleared buffer, with one extra byte for oversize detection.
        Dim f = DOS.OpenRaw("KanbanVB.dat", DOS.FileMode.OldFile)
        If BPTR.ToUInt32(f) = 0UI Then
            If DOS.IoErr() <> DOS.Error.ObjectNotFound Then Return False
            f = DOS.OpenRaw("KanbanVB.bak", DOS.FileMode.OldFile)
            If BPTR.ToUInt32(f) = 0UI Then
                If DOS.IoErr() <> DOS.Error.ObjectNotFound Then Return False
                Defaults(b)
                APTR.WriteUInt8(b, 0, 1)
                APTR.WriteUInt8(b, 1, 2)
                APTR.WriteUInt8(b, Capacity, 3)
                APTR.WriteUInt8(b, 2 * Capacity, 4)
                APTR.WriteUInt8(b, Axis * Capacity, 5)
                APTR.WriteUInt8(b, (Axis + 1) * Capacity, 6)
                Return True
            End If
        End If
        Dim size = DOS.Read(f, b, DataSize + 1)
        DOS.Close(f)
        If size = 36 Then
            ' Expand old ASCII 3 x 2 saves backwards so input is never overwritten.
            Defaults(b)
            For i As Integer = 35 To 0 Step -1
                Dim card = CInt(APTR.ReadUInt8(b, i)) - 48
                If card < 0 OrElse card > 6 Then Return False
                APTR.WriteUInt8(b, i, 0)
                Dim oldCell = i \ 6
                Dim cell = (oldCell \ 3) * Axis + oldCell Mod 3
                APTR.WriteUInt8(b, cell * Capacity + i Mod 6, CByte(card))
            Next
        ElseIf size <> DataSize Then
            Return False
        End If
        Return ValidBoard(b)
    End Function

    Private Shared Function SaveBoard(b As APTR) As Boolean
        If Not ValidBoard(b) Then Return False
        Dim f = DOS.OpenRaw("KanbanVB.new", DOS.FileMode.NewFile)
        If BPTR.ToUInt32(f) = 0UI Then Return False
        Dim written = DOS.Write(f, b, DataSize)
        Dim closed = DOS.Close(f)
        If written <> DataSize OrElse closed = 0 Then Return False
        ' Keep the previous complete board while replacing the main file.
        Dim old = DOS.OpenRaw("KanbanVB.dat", DOS.FileMode.OldFile)
        If BPTR.ToUInt32(old) <> 0UI Then
            DOS.Close(old)
            If DOS.DeleteFile("KanbanVB.bak") = 0 AndAlso DOS.IoErr() <> DOS.Error.ObjectNotFound Then Return False
            If DOS.Rename("KanbanVB.dat", "KanbanVB.bak") = 0 Then Return False
        ElseIf DOS.IoErr() <> DOS.Error.ObjectNotFound Then
            Return False
        End If
        Return DOS.Rename("KanbanVB.new", "KanbanVB.dat") <> 0
    End Function
#End If
End Class
