Imports Amiga

Partial Public Class Program
    Private Shared settings, serving, freshPort As Boolean
    Private Shared httpPort, listener, clientFd, idle, errorCode As Integer
    Private Shared netBase, netBuffer As APTR

    Private Shared Sub StopHttp()
        If Not serving Then Return
        serving = False
        If clientFd >= 0 Then BsdSocket.CloseSocket(clientFd)
        If listener >= 0 Then BsdSocket.CloseSocket(listener)
        If netBuffer.IsNotNull Then Exec.FreeMem(netBuffer, 512UI)
        Exec.CloseLibrary(netBase)
    End Sub

    Private Shared Function ListenLocal() As Boolean
        If netBuffer.IsNull Then Return False
        listener = BsdSocket.Socket(2, 1, 0)
        If listener < 0 OrElse listener >= 32 Then Return False
        APTR.WriteUInt8(netBuffer,0,16)
        APTR.WriteUInt8(netBuffer,1,2)
        APTR.WriteUInt16(netBuffer,2,CUShort(httpPort))
        APTR.WriteUInt32(netBuffer,4,&H7F000001UI)
        APTR.WriteUInt32(netBuffer,16,1UI)
        BsdSocket.SetSockOpt(listener,65535,4,netBuffer.Raw + 16UI,4)
        If BsdSocket.Bind(listener,netBuffer.Raw,16) <> 0 Then Return False
        Return BsdSocket.Listen(listener, 3) = 0
    End Function

    Private Shared Sub StartHttp()
        If serving Then Return
        errorCode = 1
        If httpPort < 1 OrElse httpPort > 65535 Then Return
        errorCode = 2
        Dim net = Exec.OpenLibrary("bsdsocket.library", 0)
        If Not net.HasValue Then Return
        netBase = net.Value
        BsdSocket.BsdSocketLibraryBase = netBase
        listener = -1
        clientFd = -1
        netBuffer = Exec.AllocMem(512UI,Exec.MemoryFlags.Clear)
        serving = True
        If Not ListenLocal() Then
            StopHttp()
            errorCode = 3
            Return
        End If
        errorCode = 0
        freshPort = True
    End Sub

    ' Bound the time spent waiting for a browser before handling Intuition.
    ' A slow client gets a nonblocking socket and a limited number of polls.
    Private Shared Sub PollHttp(b As APTR)
        Dim fd = listener
        If clientFd >= 0 Then fd = clientFd
        APTR.WriteUInt32(netBuffer,0,1UI << fd)
        APTR.WriteUInt32(netBuffer,4,0UI)
        APTR.WriteUInt32(netBuffer,8,40000UI)
        Dim ready = BsdSocket.WaitSelect(fd+1,netBuffer.Raw,0UI,0UI,netBuffer.Raw+4UI,0UI)
        If ready < 0 Then
            StopHttp()
            errorCode = 3
            Return
        End If
        If clientFd < 0 Then
            If ready = 0 Then Return
            clientFd = BsdSocket.Accept(listener,0UI,0UI)
            If clientFd < 0 Then Return
            idle = 0
            APTR.WriteUInt32(netBuffer,0,1UI)
            ' FIONBIO, one LONG argument.
            If clientFd < 32 AndAlso BsdSocket.IoctlSocket(clientFd,&H8004667E,netBuffer.Raw) = 0 Then Return
        ElseIf ready = 0 Then
            idle += 1
            If idle < 50 Then Return
        Else
            Dim received = BsdSocket.Recv(clientFd,netBuffer.Raw,512,0)
            If received >= 4 AndAlso APTR.ReadUInt32(netBuffer,0) = &H47455420UI AndAlso editing = 0 Then
                Render(clientFd,b)
            End If
        End If
        BsdSocket.CloseSocket(clientFd)
        clientFd = -1
    End Sub

    Private Shared Sub DesktopKey(code As Integer)
        Select Case code
            Case 27, 75, 107
                settings = False
            Case 13, 83, 115
                If serving Then
                    StopHttp()
                Else
                    StartHttp()
                End If
            Case 82, 114
                StopHttp()
                StartHttp()
            Case 8, 127
                If serving Then Return
                httpPort = httpPort \ 10
                freshPort = False
                errorCode = 0
            Case 48 To 57
                If serving Then Return
                If freshPort Then httpPort = 0
                freshPort = False
                If httpPort < 10000 Then httpPort = httpPort * 10 + code - 48
                errorCode = 0
        End Select
    End Sub

    Private Shared Sub DesktopClick(x As Integer,y As Integer)
        If y >= 15 AndAlso y < 30 AndAlso x < 100 Then settings = False
        If y >= 38 AndAlso y < 55 Then freshPort = True
        If y < 60 OrElse y >= 77 Then Return
        If x >= 12 AndAlso x < 110 Then DesktopKey(13)
        If x >= 120 AndAlso x < 228 Then DesktopKey(82)
    End Sub

    Private Shared Sub PaintSettings(rp As UInteger,b As APTR)
        Graphics.SetDrMd(rp,0UI)
        Box(rp,0UI,5,14,wide-10,high-25)
        Box(rp,1UI,6,15,wide-12,14)
        Graphics.SetAPen(rp,2UI)
        Caption(rp,12,25,"< Kanban     WeKan Desktop",26UI)
        Graphics.SetAPen(rp,1UI)
        Caption(rp,14,49,"HTTP  http://127.0.0.1:",23UI)
        Dim n = httpPort
        Dim pos = 5
        Do
            pos -= 1
            APTR.WriteUInt8(b,DataSize+pos,CByte(48 + n Mod 10))
            n = n \ 10
        Loop While n > 0
        TextAt(rp,b,DataSize+pos,5-pos,198,49)
        Box(rp,1UI,12,60,98,17)
        Box(rp,1UI,120,60,108,17)
        Graphics.SetAPen(rp,2UI)
        If serving Then
            Caption(rp,24,72,"[S] Stop",8UI)
        Else
            Caption(rp,24,72,"[S] Start",9UI)
        End If
        Caption(rp,130,72,"[R] Restart",11UI)
        Graphics.SetAPen(rp,1UI)
        If serving Then
            Caption(rp,14,94,"Running - local read-only board",31UI)
        ElseIf errorCode = 1 Then
            Caption(rp,14,94,"Invalid port (1-65535)",22UI)
        ElseIf errorCode = 2 Then
            Caption(rp,14,94,"Missing bsdsocket.library",25UI)
        ElseIf errorCode = 3 Then
            Caption(rp,14,94,"Cannot listen - check port and TCP/IP",37UI)
        Else
            Caption(rp,14,94,"Stopped - type port and press Return",36UI)
        End If
    End Sub
End Class
