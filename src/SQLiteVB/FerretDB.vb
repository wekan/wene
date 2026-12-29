Imports Amiga
Imports CopperSharp.Compiler

Partial Public Class Program
    ' Record 0 selects the board. The other records follow the DAT title IDs.
    ' Each holds UTF-8 title[64], immutable ID[48], list, lane, rank and padding.
    Private Const PacketSize As Integer = 37 * 128

    Private Shared Function FromPacket(b As APTR, packet As APTR) As Boolean
        For id As Integer = 1 To 36
            Dim pos = id * 128
            If APTR.ReadUInt8(packet, pos + 64) = 0 Then Continue For
            If Not DecodeTitle(b, packet, id) Then Return False
            If id > Capacity Then Continue For
            Dim col = CInt(APTR.ReadUInt8(packet, pos + 112)) - Lists
            Dim lane = CInt(APTR.ReadUInt8(packet, pos + 113)) - Lanes
            Dim rank = CInt(APTR.ReadUInt8(packet, pos + 114))
            If col < 0 OrElse col >= Axis OrElse lane < 0 OrElse lane >= Axis OrElse rank >= Capacity Then Return False
            APTR.WriteUInt8(b, (lane * Axis + col) * Capacity + rank, CByte(id))
        Next
        Return ValidBoard(b)
    End Function

    Private Shared Function ToPacket(b As APTR, packet As APTR) As Boolean
        For id As Integer = 1 To 36
            If Available(b,id) <> (APTR.ReadUInt8(packet,id * 128 + 64) <> 0) Then Return False
            If Available(b,id) Then EncodeTitle(b,packet,id)
        Next
        For slot As Integer = 0 To Slots - 1
            Dim id = CInt(APTR.ReadUInt8(b,slot))
            If id = 0 Then Continue For
            Dim pos = id * 128
            Dim cell = slot \ Capacity
            APTR.WriteUInt8(packet,pos + 112,CByte(Lists + cell Mod Axis))
            APTR.WriteUInt8(packet,pos + 113,CByte(Lanes + cell \ Axis))
            APTR.WriteUInt8(packet,pos + 114,CByte(slot Mod Capacity))
        Next
        Return True
    End Function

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
        If Not seg.HasValue Then Return Problem("Cannot load WeSQLite.hunk beside ReadVB.hunk and WriteVB.hunk.")
        Dim status = DOS.RunCommand(seg.Value, 131072, APTR.FromPointer(CString.ToUInt32(args)), size)
        DOS.UnLoadSeg(seg.Value)
        If status <> 0 Then Return Problem("WeSQLite.hunk failed. Check the snapshot and board ID.")
        Return True
    End Function

    Private Shared Function Missing(path As CString) As Boolean
        Dim f = DOS.OpenRaw(path, DOS.FileMode.OldFile)
        If BPTR.ToUInt32(f) = 0UI Then Return DOS.IoErr() = DOS.Error.ObjectNotFound
        DOS.Close(f)
        Return False
    End Function

    Private Shared Function Transfer(b As APTR, packet As APTR) As Boolean
#If EXPORT_BOARD Then
        If Missing("Board.map") OrElse Missing("KanbanVB.dat") Then Return Problem("Run ReadVB.hunk before export. Board.map and KanbanVB.dat are required.")
        If Not Missing("Edited.sqlite") Then Return Problem("Move the previous Edited.sqlite before exporting again.")
        If Not LoadBoard(b) Then Return Problem("Cannot load KanbanVB.dat.")
#Else
        If Not Missing("KanbanVB.dat") OrElse Not Missing("KanbanVB.bak") OrElse Not Missing("KanbanVB.new") OrElse Not Missing("Board.map") Then
            Return Problem("Board files already exist. Import in a fresh directory.")
        End If
#End If
        If Missing("wekan.sqlite") Then Return Problem("Missing wekan.sqlite in the current directory.")
        If Missing("Board.id") Then Return Problem("Missing Board.id. Copy it alongside wekan.sqlite.")
#If Not EXPORT_BOARD Then
        If Not Worker("read" & ChrW(10), 5) Then Return False
#End If
        Dim f = DOS.OpenRaw("Board.map", DOS.FileMode.OldFile)
        If BPTR.ToUInt32(f) = 0UI Then Return Problem("Cannot open Board.map.")
        Dim n = DOS.Read(f,packet,PacketSize + 1)
        DOS.Close(f)
        If n <> PacketSize Then Return Problem("Invalid Board.map size.")
#If EXPORT_BOARD Then
        If Not ToPacket(b,packet) Then Return Problem("Board.map does not match KanbanVB.dat.")
        f = DOS.OpenRaw("Board.edit", DOS.FileMode.NewFile)
        If BPTR.ToUInt32(f) = 0UI Then Return Problem("Cannot open Board.edit.")
        n = DOS.Write(f,packet,PacketSize)
        Dim closed = DOS.Close(f)
        If n <> PacketSize OrElse closed = 0 Then Return Problem("Cannot write Board.edit.")
        Return Worker("write" & ChrW(10), 6)
#Else
        If FromPacket(b,packet) AndAlso SaveBoard(b) Then Return True
        DOS.DeleteFile("Board.map")
        Return Problem("Cannot import. Check disk, board limits and Latin-1 titles.")
#End If
    End Function

    <M68kEntryPoint>
    Public Shared Function Main() As Integer
        Dim d = Exec.OpenLibrary("dos.library",36)
        If Not d.HasValue Then Return 20
        DOS.DOSLibraryBase = d.Value
        Dim b = Exec.AllocMem(BufferSize,Exec.MemoryFlags.Clear)
        Dim packet = Exec.AllocMem(PacketSize + 1,Exec.MemoryFlags.Clear)
        Dim ok As Boolean = False
        If b.IsNotNull AndAlso packet.IsNotNull Then
            ok = Transfer(b,packet)
        Else
            DOS.PutStr("Not enough memory for board transfer." & ChrW(10))
        End If
        If packet.IsNotNull Then Exec.FreeMem(packet,PacketSize + 1)
        If b.IsNotNull Then Exec.FreeMem(b,BufferSize)
        If ok Then
#If EXPORT_BOARD Then
            DOS.PutStr("Saved Edited.sqlite. The source database is unchanged." & ChrW(10))
#Else
            DOS.PutStr("Imported SQLite board. Run KanbanVB.hunk, then WriteVB.hunk." & ChrW(10))
#End If
        End If
        Exec.CloseLibrary(d.Value)
        If ok Then Return 0
        Return 20
    End Function
End Class
