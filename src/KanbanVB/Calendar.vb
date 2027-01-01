Imports Amiga
Imports CopperSharp.Compiler

Partial Public Class Program
    Private Shared calMode, calYear, calMonth, todayYear, todayMonth, todayDay As Integer

    Private Shared Function MonthSize(yr As Integer, m As Integer) As Integer
        If m = 2 Then
            If yr Mod 4 = 0 AndAlso (yr Mod 100 <> 0 OrElse yr Mod 400 = 0) Then Return 29
            Return 28
        End If
        If m = 4 OrElse m = 6 OrElse m = 9 OrElse m = 11 Then Return 30
        Return 31
    End Function

    Private Shared Sub CalendarToday(b As APTR)
        ' AmigaDOS ds_Days counts from Sunday, 1 January 1978.
        Dim stamp = APTR.FromPointer(b.Raw + CUInt(DataSize))
        DOS.DateStamp(stamp)
        Dim days = Limit(CInt(APTR.ReadUInt32(stamp,0)), 146096)
        Dim yr As Integer = 1978
        Dim m As Integer = 1
        Do
            Dim length = MonthSize(yr,m)
            If days < length Then Exit Do
            days = days - length
            m += 1
            If m = 13 Then
                m = 1
                yr += 1
            End If
        Loop
        calYear = yr
        calMonth = m
        todayYear = calYear
        todayMonth = calMonth
        todayDay = days + 1
    End Sub

    Private Shared Function FirstWeekday(m As Integer) As Integer
        Dim y = calYear - 1
        Dim days = y * 365 + y \ 4 - y \ 100 + y \ 400
        For i As Integer = 1 To m - 1
            days += MonthSize(calYear,i)
        Next
        Return days Mod 7
    End Function

    Private Shared Sub CalKey(b As APTR, code As Integer)
        Dim previous = calYear
        If code >= 97 AndAlso code <= 122 Then code -= 32
        Select Case code
            Case 27, 66
                calMode = 0
                Return
            Case 67, 84
                If calMode = 0 Then calMode = 1
                CalendarToday(b)
                previous = 0
            Case 89
                calMode = 2
            Case 77
                calMode = 1
            Case 78, 80
                Dim delta As Integer = 1
                If code = 80 Then delta = -1
                If calMode = 2 Then
                    calYear += delta
                Else
                    calMonth += delta
                    If calMonth = 0 Then
                        calMonth = 12
                        calYear -= 1
                    ElseIf calMonth = 13 Then
                        calMonth = 1
                        calYear += 1
                    End If
                End If
                If calYear < 1 OrElse calYear > 9999 Then
                    calYear = previous
                    calMonth = 1
                    If previous = 9999 Then calMonth = 12
                End If
        End Select
#If SQLITE_BOARD Then
        If previous <> calYear Then
            APTR.WriteUInt16(packet,120,CUShort(calYear))
            APTR.WriteUInt8(packet,10,4)
            Dim ok = Worker("page" & ChrW(10),5)
            APTR.WriteUInt8(packet,10,0)
            If Not ok Then
                notice = 8
                calMode = 0
            End If
        End If
#End If
    End Sub

    Private Shared Sub CalendarClick(b As APTR,x As Integer,y As Integer)
        If y >= 15 AndAlso y < 30 Then
            If x < 82 Then
                CalKey(b,27)
            ElseIf x < 138 Then
                CalKey(b,77)
            ElseIf x < 188 Then
                CalKey(b,89)
            ElseIf x < 237 Then
                CalKey(b,80)
            ElseIf x < 285 Then
                CalKey(b,78)
            ElseIf x < 338 Then
                CalKey(b,84)
            End If
        ElseIf calMode = 2 AndAlso high >= 160 AndAlso y >= 43 Then
            Dim m = (y - 43) \ ((high - 54) \ 12) + 1
            If m <= 12 Then
                calMonth = m
                calMode = 1
            End If
        End If
    End Sub

    Private Shared Sub CalNumber(rp As UInteger,b As APTR,x As Integer,y As Integer,n As Integer,width As Integer)
        For i As Integer = width - 1 To 0 Step -1
            APTR.WriteUInt8(b,DataSize+i,CByte(48 + n Mod 10))
            n = n \ 10
        Next
        TextAt(rp,b,DataSize,width,x,y)
    End Sub

    Private Shared Sub MonthName(rp As UInteger,x As Integer,y As Integer,m As Integer)
        Dim names As CString = "JanFebMarAprMayJunJulAugSepOctNovDec"
        Graphics.Move(rp,x,y)
        Graphics.Text(rp,CString.ToUInt32(names)+CUInt((m-1)*3),3UI)
    End Sub

    Private Shared Sub PaintCalendar(rp As UInteger,b As APTR)
        Graphics.SetDrMd(rp,0UI)
        Box(rp,0UI,5,14,wide-10,high-25)
        Box(rp,1UI,6,15,wide-12,14)
        Graphics.SetAPen(rp,2UI)
        Caption(rp,10,25,"< Board   Month  Year  Prev  Next  Today",40UI)
        If calMode = 1 Then MonthName(rp,344,25,calMonth)
        CalNumber(rp,b,376,25,calYear,4)
        Graphics.SetAPen(rp,1UI)
        Dim week As CString = "MoTuWeThFrSaSu"
        Dim cell = (wide-16) \ 7
        Dim pitchY = (high-54) \ 6
        Dim first = calMonth
        Dim last = calMonth
        If calMode = 2 Then
            If high < 160 Then
                Caption(rp,12,52,"Resize to 160 pixels high for Year",34UI)
                Return
            End If
            cell = (wide-48) \ 31
            pitchY = (high-54) \ 12
            first = 1
            last = 12
            For d As Integer = 1 To 31
                If cell >= 16 Then
                    CalNumber(rp,b,40+(d-1)*cell,40,d,2)
                Else
                    CalNumber(rp,b,40+(d-1)*cell,40,d Mod 10,1)
                End If
            Next
        Else
            For i As Integer = 0 To 6
                Graphics.Move(rp,12+i*cell,40)
                Graphics.Text(rp,CString.ToUInt32(week)+CUInt(i*2),2UI)
            Next
        End If
        For m As Integer = first To last
            Dim offset = FirstWeekday(m)
            If calMode = 2 Then
                Graphics.SetAPen(rp,1UI)
                MonthName(rp,9,50+(m-1)*pitchY,m)
            End If
            For d As Integer = 1 To MonthSize(calYear,m)
                Dim pos = offset+d-1
                Dim weekday = pos Mod 7
                Dim x = 8+weekday*cell
                Dim y = 43+(pos \ 7)*pitchY
                If calMode = 2 Then
                    x = 40+(d-1)*cell
                    y = 43+(m-1)*pitchY
                End If
                Dim bg As UInteger = 2UI
                Dim fg As UInteger = 1UI
                If weekday >= 5 Then bg = 3UI
                If calYear = todayYear AndAlso m = todayMonth AndAlso d = todayDay Then
                    bg = 1UI
                    fg = 2UI
                End If
                Box(rp,bg,x,y,cell-1,pitchY-1)
                Graphics.SetAPen(rp,fg)
                If calMode = 1 Then
                    CalNumber(rp,b,x+3,y+8,d,2)
                Else
                    Graphics.Move(rp,x,y+7)
                    Graphics.Text(rp,CString.ToUInt32(week)+CUInt(weekday*2),CUInt(Limit(cell \ 8,2)))
                End If
#If SQLITE_BOARD Then
                Dim count = CInt(APTR.ReadUInt16(packet,PacketSize+((m-1)*31+d-1)*2))
                If count > 0 Then
                    If calMode = 2 Then
                        Box(rp,fg,x,y+pitchY-2,cell-2,1)
                    Else
                        Dim digits As Integer = 1
                        If count >= 10 Then digits = 2
                        If count >= 100 Then digits = 3
                        If count >= 1000 Then digits = 4
                        CalNumber(rp,b,x+cell-3-digits*8,y+8,count,digits)
                    End If
                End If
#End If
            Next
        Next
    End Sub
End Class
