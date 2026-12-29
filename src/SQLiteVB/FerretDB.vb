Imports Amiga
Imports CopperSharp.Compiler

Partial Public Class Program
    Private Shared Function Problem(message As CString) As Boolean
        DOS.PutStr(message)
        DOS.PutStr(ChrW(10) & "")
        Return False
    End Function

    Private Shared Function Worker(args As CString, size As Integer) As Boolean
        Dim folder = DOS.GetProgramDir()
        If Not folder.HasValue Then Return Problem("Cannot locate the program directory.")
        Dim previous = DOS.CurrentDirRaw(folder.Value)
        Dim seg = DOS.LoadSeg("WeSQLite.hunk")
        DOS.CurrentDirRaw(previous)
        If Not seg.HasValue Then Return Problem("Cannot load WeSQLite.hunk beside KanbanVB.hunk.")
        ' RunCommand is synchronous and uses the caller's Exec task.
        ' ExecBase.ThisTask and Task.tc_UserData use the classic m68k ABI.
        Dim sys = APTR.FromPointer(APTR.ReadUInt32(APTR.FromPointer(4UI),0))
        Dim task = APTR.FromPointer(APTR.ReadUInt32(sys,276))
        Dim previousData = APTR.ReadUInt32(task,88)
        APTR.WriteUInt32(exchange,0,&H574E4531UI)
        APTR.WriteUInt32(task,88,APTR.ToUInt32(exchange))
        Dim status = DOS.RunCommand(seg.Value, 131072, APTR.FromPointer(CString.ToUInt32(args)), size)
        APTR.WriteUInt32(task,88,previousData)
        DOS.UnLoadSeg(seg.Value)
        If status <> 0 Then Return Problem("WeSQLite.hunk failed. Check the snapshot and board ID.")
        If APTR.ReadUInt32(exchange,0) <> &H574E4F4BUI Then Return Problem("SQLite worker did not return a page.")
        Return True
    End Function

    Private Shared exchange As APTR
    Private Const ExchangeSize As Integer = 4 + PacketSize + LineBytes
    Private Const PacketSize As Integer = 160 * 128
    Private Shared packet As APTR
    Private Shared failed As Boolean
    Private Shared oldTop, oldLeft, oldWidth, oldHeight As Integer

    Private Shared Function Refresh(b As APTR, action As Integer) As Boolean
        If failed Then Return False
        If action = 0 AndAlso oldWidth = wide AndAlso oldHeight = high AndAlso oldTop = firstRow AndAlso oldLeft = leftCol Then Return True
        rows = Limit((high - 81) \ Pitch, 24)
        cols = Limit((wide - 110) \ 150, 6)
        firstRow = Limit(firstRow,1000000)
        leftCol = Limit(leftCol,1000000)
        APTR.WriteUInt32(packet,0,CUInt(firstRow))
        APTR.WriteUInt32(packet,4,CUInt(leftCol))
        APTR.WriteUInt8(packet,8,CByte(cols))
        APTR.WriteUInt8(packet,9,CByte(rows))
        APTR.WriteUInt8(packet,10,CByte(action))
        If Not Worker("page" & ChrW(10),5) Then Return False
        firstRow = CInt(APTR.ReadUInt32(packet,0))
        leftCol = CInt(APTR.ReadUInt32(packet,4))
        totalRows = CInt(APTR.ReadUInt32(packet,16))
        numLists = CInt(APTR.ReadUInt32(packet,20))
        cols = Limit(cols,numLists)
        If cols < 1 Then Return False
        colW = (wide - 110) \ cols
        For pos As Integer = 0 To Slots - 1
            APTR.WriteUInt8(b,pos,0)
        Next
        numLanes = 0
        For id As Integer = 1 To 159
            Dim off = id * 128
            APTR.WriteUInt8(b,Title(id),0)
            If APTR.ReadUInt8(packet,off+64) = 0 Then Continue For
            If Not DecodeTitle(b,packet,id) Then
                ' Preserve unsupported titles on disk. A placeholder cannot be edited.
                APTR.WriteUInt8(packet,off+120,1)
                APTR.WriteUInt8(b,Title(id),3)
                For j As Integer = 1 To 3
                    APTR.WriteUInt8(b,Title(id)+j,46)
                Next
            End If
            If id >= Lanes Then
                numLanes += 1
            ElseIf id < Lists Then
                Dim col = CInt(APTR.ReadUInt8(packet,off+112)) - Lists
                Dim lane = CInt(APTR.ReadUInt8(packet,off+113)) - Lanes
                Dim rank = CInt(APTR.ReadUInt8(packet,off+114))
                If col < 0 OrElse col >= cols OrElse lane < 0 OrElse lane >= 9 OrElse rank >= rows Then Return False
                APTR.WriteUInt8(b,(lane*Axis+col)*Capacity+rank,CByte(id))
            End If
        Next
        oldTop = firstRow
        oldLeft = leftCol
        oldWidth = wide
        oldHeight = high
        Return True
    End Function

    ' A loaded page is a private offline copy, never an authenticated session.
    ' Item byte 121 is set by WeSQLite only for writable live lists.
    Private Const LocalFacts As Integer = SecurityCore.LiveBoard Or SecurityCore.ActiveGrant
    Private Shared dragFacts As Integer

    Private Shared Function WritableList(id As Integer) As Boolean
        Return id >= Lists AndAlso id < Lists + cols AndAlso APTR.ReadUInt8(packet,id*128+121) = 1
    End Function

    Private Shared Function CardFacts(id As Integer) As Integer
        If id <= 0 OrElse id >= Lists Then Return 0
        If APTR.ReadUInt8(packet,id*128+64) = 0 Then Return 0
        Dim facts = LocalFacts Or SecurityCore.CardPermission
        If WritableList(APTR.ReadUInt8(packet,id*128+112)) Then facts = facts Or SecurityCore.SourceListPermission
        Return facts
    End Function

    Private Shared Function MayRename(id As Integer) As Boolean
        If id < Lists Then Return SecurityCore.Allows(SecurityCore.EditCard, SecurityCore.Editor, CardFacts(id))
        If id < Lanes AndAlso Not WritableList(id) Then Return False
        Return SecurityCore.Allows(SecurityCore.WriteBoard, SecurityCore.Editor, LocalFacts)
    End Function

    Private Shared Sub StoreChange(b As APTR, dest As Integer)
        Dim action As Integer = 1
        If dest < 0 Then
            APTR.WriteUInt8(packet,11,CByte(editing))
            EncodeTitle(b,packet,editing)
        Else
            action = 2
            Dim cell = dest \ Capacity
            Dim facts = dragFacts
            If WritableList(Lists + cell Mod Axis) Then facts = facts Or SecurityCore.DestinationListPermission
            If Not SecurityCore.Allows(SecurityCore.MoveCard, SecurityCore.Editor, facts) Then
                notice = 9
                Return
            End If
            APTR.WriteUInt8(packet,12,CByte(Lists + cell Mod Axis))
            APTR.WriteUInt8(packet,13,CByte(Lanes + cell \ Axis))
            APTR.WriteUInt8(packet,14,CByte(dest Mod Capacity))
        End If
        notice = 2
        If Not Refresh(b,action) Then
            notice = 3
            oldWidth = 0
        End If
    End Sub
End Class
