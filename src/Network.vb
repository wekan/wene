Imports Amiga
Imports CopperSharp.Compiler

Public Class Program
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

#If SERVER Then
    Private Shared Sub Respond(peer As Integer)
        Const nl As String = ChrW(13) & ChrW(10)
        Const headers As String = "Connection: close" & nl & "Cache-Control: no-store" & nl & "Content-Type: text/html" & nl & nl
        Const unavailable As String = "HTTP/1.0 503 Service Unavailable" & nl & headers & "Cannot read board"
        Const page As String = "HTTP/1.0 200 OK" & nl & headers & "<title>Kanban</title><h1>VB.NET on Amiga</h1><p>DOING: Build GUI</p><p>DONE: Hello Amiga</p>"
        Const todo As String = "<p>TODO: Test HTTP</p>"
        Const doing As String = "<p>DOING: Test HTTP</p>"
        Const done As String = "<p>DONE: Test HTTP</p>"
        Dim stage = BoardState.Load()
        If stage > 2 Then
            SendAll(peer, unavailable, unavailable.Length)
            Return
        End If
        If Not SendAll(peer, page, page.Length) Then Return
        Select Case stage
            Case 1
                SendAll(peer, doing, doing.Length)
            Case 2
                SendAll(peer, done, done.Length)
            Case Else
                SendAll(peer, todo, todo.Length)
        End Select
    End Sub
#End If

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
                Respond(peer)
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
End Class
