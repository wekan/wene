Imports Amiga

Partial Public Class Program
    Private Shared detailId, detailPage, detailSlot As Integer
    Private Shared detailLines As APTR
    Private Const LineBytes As Integer = 33 * 128

    Private Shared Sub CloseDetail()
        If detailLines.IsNotNull Then Exec.FreeMem(detailLines,LineBytes+1)
        detailLines = APTR.FromPointer(0UI)
        detailId = 0
        notice = 0
    End Sub

    Private Shared Sub FetchDetail()
        Dim visible = Limit((high-57) \ 11,32)
        Dim chars = Limit((wide-32) \ 8,120)
        APTR.WriteUInt8(packet,10,3)
        APTR.WriteUInt8(packet,11,CByte(detailId))
        APTR.WriteUInt8(packet,120,CByte(visible))
        APTR.WriteUInt8(packet,121,CByte(chars))
        APTR.WriteUInt8(packet,122,CByte(detailPage))
        If DOS.SetVar("WeNePage",packet,PacketSize,LocalBytes) = 0 OrElse
            Not Worker("page" & ChrW(10),5) OrElse
            DOS.GetVar("WeNeLines",detailLines,LineBytes+1,LocalBytes) <> LineBytes Then
            CloseDetail()
            notice = 8
        End If
        DOS.DeleteVar("WeNeLines",LocalBytes)
    End Sub

    Private Shared Sub OpenDetail(b As APTR, slot As Integer)
        selected = -1
        detailLines = Exec.AllocMem(LineBytes+1,Exec.MemoryFlags.Clear)
        If detailLines.IsNull Then
            notice = 8
            Return
        End If
        detailId = APTR.ReadUInt8(b,slot)
        detailSlot = slot
        detailPage = 0
        FetchDetail()
    End Sub

    Private Shared Sub DetailKey(b As APTR, code As Integer)
        Select Case code
            Case 27, 8
                CloseDetail()
            Case 13, 69, 101
                Dim id = detailId
                CloseDetail()
                BeginEdit(b,id,detailSlot)
            Case 80, 112
                If detailPage = 0 Then Return
                detailPage -= 1
                FetchDetail()
            Case 78, 110, 32
                If detailPage >= 255 OrElse APTR.ReadUInt8(detailLines,1) = 0 Then Return
                detailPage += 1
                FetchDetail()
        End Select
    End Sub

    Private Shared Sub DrawDetail(rp As UInteger, b As APTR)
        Graphics.SetDrMd(rp,0UI)
        Box(rp,0UI,5,14,wide-10,high-25)
        Box(rp,1UI,6,15,wide-12,14)
        Graphics.SetAPen(rp,2UI)
        Caption(rp,12,25,"< Board",7UI)
        NameAt(rp,b,detailId,92,25,(wide-188) \ 8)
        Caption(rp,wide-85,25,"Edit [E]",8UI)
        For i As Integer = 1 To CInt(APTR.ReadUInt8(detailLines,0))
            Dim y = 31 + (i-1)*11
            Dim off = i*128
            If APTR.ReadUInt8(detailLines,off) <> 0 Then Box(rp,3UI,7,y,wide-14,11)
            Graphics.SetAPen(rp,1UI)
            TextAt(rp,detailLines,off+2,APTR.ReadUInt8(detailLines,off+1),14,y+8)
        Next
        Box(rp,1UI,6,high-25,wide-12,13)
        Graphics.SetAPen(rp,2UI)
        If detailPage > 0 Then Caption(rp,12,high-15,"< Prev [P]",10UI)
        Caption(rp,145,high-15,"Esc: Board",10UI)
        If APTR.ReadUInt8(detailLines,1) <> 0 Then Caption(rp,wide-98,high-15,"Next [N] >",10UI)
    End Sub
End Class
