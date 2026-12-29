Imports Amiga

' Only existing typed string fields are editable. SQLite verifies the SJSON
' type tags before saving. Keep the original BSON schema and IDs intact.
Partial Public Class Program
    Private Shared Function DecodeTitle(b As APTR, packet As APTR, id As Integer) As Boolean
        Dim p = id * 128
        Dim n As Integer = 0
        For j As Integer = 0 To 63
            Dim ch = CInt(APTR.ReadUInt8(packet, p + j))
            If ch = 0 Then
                APTR.WriteUInt8(b, Title(id), CByte(n))
                Return n > 0
            End If
            If n >= 31 Then Return False
            If ch >= 128 Then
                If (ch <> 194 AndAlso ch <> 195) OrElse j = 63 Then Return False
                j += 1
                Dim tail = CInt(APTR.ReadUInt8(packet, p + j))
                If tail < 128 OrElse tail > 191 Then Return False
                ch = (ch - 194) * 64 + tail
            End If
            If ch < 32 OrElse (ch >= 127 AndAlso ch < 160) Then Return False
            n += 1
            APTR.WriteUInt8(b, Title(id) + n, CByte(ch))
        Next
        Return False
    End Function

    Private Shared Sub EncodeTitle(b As APTR, packet As APTR, id As Integer)
        Dim p = id * 128
        For j As Integer = 0 To 63
            APTR.WriteUInt8(packet, p + j, 0)
        Next
        For j As Integer = 1 To CInt(APTR.ReadUInt8(b, Title(id)))
            Dim ch = CInt(APTR.ReadUInt8(b, Title(id) + j))
            If ch >= 128 Then
                APTR.WriteUInt8(packet, p, CByte(192 + ch \ 64))
                p += 1
                ch = 128 + (ch Mod 64)
            End If
            APTR.WriteUInt8(packet, p, CByte(ch))
            p += 1
        Next
    End Sub
End Class
