Imports Amiga
Imports CopperSharp.Compiler

Partial Public Class Program
    Private Shared Function SendAll(fd As Integer, text As CString, size As Integer) As Boolean
        Dim pos = CString.ToUInt32(text)
        While size > 0
            Dim n = BsdSocket.Send(fd, pos, size, 0)
            If n <= 0 Then Return False
            pos += CUInt(n)
            size -= n
        End While
        Return True
    End Function

#If SERVER OrElse DESKTOP Then
    Private Shared Function SendTitle(peer As Integer, board As APTR, id As Integer) As Boolean
        Dim pos = Title(id)
        Dim n = CInt(APTR.ReadUInt8(board, pos))
        Dim start As Integer = 1
        For j As Integer = 1 To n
            Dim ch = APTR.ReadUInt8(board, pos + j)
            If ch <> 38 AndAlso ch <> 60 AndAlso ch <> 62 Then Continue For
            If Not SendAll(peer, CString.FromPointer(board.Raw + CUInt(pos + start)), j - start) Then Return False
            Select Case ch
                Case 38
                    If Not SendAll(peer, "&amp;", 5) Then Return False
                Case 60
                    If Not SendAll(peer, "&lt;", 4) Then Return False
                Case 62
                    If Not SendAll(peer, "&gt;", 4) Then Return False
            End Select
            start = j + 1
        Next
        Return SendAll(peer, CString.FromPointer(board.Raw + CUInt(pos + start)), n + 1 - start)
    End Function

    Private Shared Sub Render(peer As Integer, board As APTR)
        Const nl As String = ChrW(13) & ChrW(10)
        Const headers As String = "Connection: close" & nl & "Cache-Control: no-store" & nl & "Content-Type: text/html; charset=iso-8859-1" & nl & nl
        Const page As String = "HTTP/1.0 200 OK" & nl & headers & "<title>WeNe</title><h1>WeNe</h1><table border=1 cellpadding=6><tr><th>Swimlane</th>"
#If Not DESKTOP Then
        Const unavailable As String = "HTTP/1.0 503 Service Unavailable" & nl & headers & "Cannot read board"
        If Not LoadBoard(board) Then
            SendAll(peer, unavailable, unavailable.Length)
            Return
        End If
#End If
        If Not SendAll(peer, page, page.Length) Then Return
        For col As Integer = 0 To Axis - 1
            If Not Available(board, Lists + col) Then Exit For
            If Not SendAll(peer, "<th>", 4) OrElse Not SendTitle(peer, board, Lists + col) OrElse Not SendAll(peer, "</th>", 5) Then Return
        Next
#If SQLITE_BOARD Then
        For lane As Integer = 0 To numLanes - 1
#Else
        For lane As Integer = 0 To Axis - 1
#End If
            If Not Available(board, Lanes + lane) Then Exit For
            If Not SendAll(peer, "</tr><tr><th>", 13) OrElse Not SendTitle(peer, board, Lanes + lane) OrElse Not SendAll(peer, "</th>", 5) Then Return
            For col As Integer = 0 To Axis - 1
                If Not Available(board, Lists + col) Then Exit For
                If Not SendAll(peer, "<td valign=top>", 15) Then Return
                Dim cell = lane * Axis + col
                For row As Integer = 0 To Count(board, cell) - 1
                    Dim card = APTR.ReadUInt8(board, cell * Capacity + row)
                    If Not SendAll(peer, "<p>", 3) OrElse Not SendTitle(peer, board, card) OrElse Not SendAll(peer, "</p>", 4) Then Return
                Next
                If Not SendAll(peer, "</td>", 5) Then Return
            Next
        Next
        SendAll(peer, "</tr></table>", 13)
    End Sub
#End If

#If Not DESKTOP Then
    Private Shared Function Exchange(fd As Integer, buf As APTR) As Integer
        ' sockaddr_in for 127.0.0.1:18087, in 68k network byte order.
        APTR.WriteUInt8(buf, 0, 16)
        APTR.WriteUInt8(buf, 1, 2)
        APTR.WriteUInt16(buf, 2, 18087)
        APTR.WriteUInt32(buf, 4, &H7F000001UI)
#If SERVER Then
        ' Allow immediate restart on the same local port.
        APTR.WriteUInt32(buf, 16, 1UI)
        BsdSocket.SetSockOpt(fd, 65535, 4, buf.Raw + 16UI, 4)
        If BsdSocket.Bind(fd, buf.Raw, 16) <> 0 Then Return 20
        If BsdSocket.Listen(fd, 5) <> 0 Then Return 20
        DOS.PutStr("Listening on http://127.0.0.1:18087/" & ChrW(10))
        Do
            Dim peer = BsdSocket.Accept(fd, 0UI, 0UI)
            If peer < 0 Then
                ' The default Amiga break signal interrupts a blocking accept.
                If BsdSocket.Errno() = 4 Then Return 0
                Return 20
            End If
            If BsdSocket.Recv(peer, buf.Raw, 512, 0) > 0 Then
                Dim board = Exec.AllocMem(BufferSize, Exec.MemoryFlags.Clear)
                If board.IsNotNull Then
                    Render(peer, board)
                    Exec.FreeMem(board, BufferSize)
                End If
            End If
            BsdSocket.CloseSocket(peer)
        Loop
#Else
        If BsdSocket.Connect(fd, buf.Raw, 16) <> 0 Then Return 20
        Const request As String = "GET / HTTP/1.0" & ChrW(13) & ChrW(10) & ChrW(13) & ChrW(10)
        If Not SendAll(fd, request, request.Length) Then Return 20
        Do
            Dim n = BsdSocket.Recv(fd, buf.Raw, 512, 0)
            If n < 0 Then Return 20
            If n = 0 Then Exit Do
            If DOS.Write(DOS.Output(), buf, n) <> n Then Return 20
        Loop
        Return 0
#End If
    End Function

    <M68kEntryPoint>
    Public Shared Function Main() As Integer
        Dim d = Exec.OpenLibrary("dos.library", 0)
        If Not d.HasValue Then Return 20
        DOS.DOSLibraryBase = d.Value
        Dim net = Exec.OpenLibrary("bsdsocket.library", 0)
        Dim result As Integer = 20
        If net.HasValue Then
            BsdSocket.BsdSocketLibraryBase = net.Value
            Dim fd = BsdSocket.Socket(2, 1, 0)
            If fd >= 0 Then
                Dim buf = Exec.AllocMem(512UI, Exec.MemoryFlags.Clear)
                If buf.IsNotNull Then
                    result = Exchange(fd, buf)
                    Exec.FreeMem(buf, 512UI)
                End If
                BsdSocket.CloseSocket(fd)
            End If
            Exec.CloseLibrary(net.Value)
        Else
            DOS.PutStr("Missing bsdsocket.library" & ChrW(10))
        End If
        Exec.CloseLibrary(d.Value)
        Return result
    End Function
#End If
End Class
