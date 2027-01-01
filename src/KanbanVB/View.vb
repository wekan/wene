Imports Amiga

Partial Public Class Program
    Private Shared Sub TextAt(rp As UInteger, b As APTR, off As Integer, n As Integer, x As Integer, y As Integer)
        If n <= 0 Then Return
        Graphics.Move(rp, x, y)
        Graphics.Text(rp, b.Raw + CUInt(off), CUInt(n))
    End Sub

    Private Shared Sub NameAt(rp As UInteger, b As APTR, id As Integer, x As Integer, y As Integer, width As Integer)
        Dim off = Title(id)
        Dim n = Limit(APTR.ReadUInt8(b, off), width)
        TextAt(rp, b, off + 1, n, x, y)
    End Sub

    Private Shared Sub Footer(rp As UInteger, b As APTR)
        Dim y = high - 15
        Box(rp, 1UI, 6, y - 10, wide - 26, 13)
        Graphics.SetAPen(rp, 2UI)
        If editing > 0 Then
            If deleting Then
                Caption(rp, 10, y, "Delete?  Return confirms   Esc cancels", 38UI)
                Return
            End If
            Box(rp, 2UI, 10, y - 9, 260, 11)
            Graphics.SetAPen(rp, 1UI)
            TextAt(rp, b, DataSize, length, 12, y)
            Box(rp, 1UI, 13 + length * 8, y - 7, 2, 9)
            Graphics.SetAPen(rp, 2UI)
            Caption(rp, 278, y, "OK    ESC", 9UI)
            If Not mapped AndAlso Available(b, editing) Then Caption(rp, 365, y, "DEL", 3UI)
            Return
        End If
        Select Case notice
            Case 1
                Caption(rp, 10, y, "Drop on a row or outside to cancel", 34UI)
            Case 2
#If SQLITE_BOARD Then
                Caption(rp, 10, y, "Saved to wekan.sqlite", 21UI)
#Else
                Caption(rp, 10, y, "Saved to KanbanVB.dat", 21UI)
#End If
            Case 3
                Caption(rp, 10, y, "Not saved - check disk", 22UI)
            Case 4
                Caption(rp, 10, y, "Only empty, non-final lists or lanes can go", 43UI)
            Case 9
                Caption(rp, 10, y, "List write denied", 17UI)
            Case 8
                Caption(rp, 10, y, "Cannot open card", 16UI)
            Case 7
                Caption(rp, 10, y, "Title outside 31-char Latin-1 limit", 35UI)
            Case 6
                Caption(rp, 10, y, "SQLite: rename or move existing items", 37UI)
            Case 5
                Caption(rp, 10, y, "Limit reached", 13UI)
            Case Else
                If mapped Then
                    Caption(rp, 10, y, "Click to open  /  Drag to move", 30UI)
                    Return
                End If
                Caption(rp, 10, y, "Click to edit  /  Drag to move  /  + Add", 40UI)
        End Select
    End Sub

    Private Shared Function Thumb(track As Integer, shown As Integer, total As Integer) As Integer
        If shown >= total Then Return track
        Dim size = track * shown \ total
        If size < 12 Then Return 12
        Return size
    End Function

    Private Shared Sub Bars(rp As UInteger)
        Dim w = cols * colW
        Dim h = rows * Pitch
        Dim size = Thumb(w, cols, numLists)
        Box(rp, 0UI, LeftX, high - 34, w, 9)
        If cols < numLists Then
            Box(rp, 1UI, LeftX, high - 33, w, 7)
            Box(rp, 3UI, LeftX + leftCol * (w - size) \ (numLists - cols), high - 33, size, 7)
        End If
        size = Thumb(h, rows, totalRows)
        If rows < totalRows Then
            Box(rp, 1UI, wide - 17, TopY, 10, h)
            Box(rp, 3UI, wide - 17, TopY + firstRow * (h - size) \ (totalRows - rows), 10, size)
        End If
    End Sub

    Private Shared Sub Paint(rp As UInteger, b As APTR)
#If SQLITE_BOARD Then
        If detailId > 0 Then
            DrawDetail(rp,b)
            Return
        End If
#End If
        If calMode <> 0 Then
            PaintCalendar(rp,b)
            Return
        End If
        If settings Then
            PaintSettings(rp,b)
            Return
        End If
        Layout(b)
#If SQLITE_BOARD Then
        If failed Then Return
#End If
        Graphics.SetDrMd(rp, 0UI)
        Box(rp, 0UI, 5, 14, wide - 10, high - 25)
        Box(rp, 1UI, 6, 15, wide - 12, 14)
        Graphics.SetAPen(rp, 2UI)
        Caption(rp, 12, 25, "WeNe", 4UI)
        If mapped Then
            Caption(rp, 96, 25, "SQLite", 6UI)
        Else
            Caption(rp, 96, 25, "+ LIST", 6UI)
            Caption(rp, 176, 25, "+ SWIMLANE", 10UI)
        End If
        If editing > 0 Then
            Caption(rp, 282, 25, "Ctrl-U clears", 13UI)
            If wide >= 560 Then Caption(rp, 408, 25, "Return saves", 12UI)
        Else
            Caption(rp, 282, 25, "WeKan Desktop", 13UI)
            If wide >= 480 Then Caption(rp,408,25,"Calendar",8UI)
        End If
        Box(rp, 3UI, LeftX, 30, cols * colW, 14)
        Graphics.SetAPen(rp, 1UI)
        Caption(rp, 10, 40, "SWIMLANE", 8UI)
        For col As Integer = 0 To cols - 1
            Dim x = LeftX + col * colW
            NameAt(rp, b, Lists + ViewCol() + col, x + 6, 40, (colW - 12) \ 8)
        Next
        Dim start As Integer = -ViewRow()
        For lane As Integer = 0 To numLanes - 1
            Dim lines = LaneRows(b, lane)
            Dim top = Limit(start, rows)
            Dim bottom = Limit(start + lines, rows)
            If top < bottom Then
                Dim y = TopY + top * Pitch
                Box(rp, 3UI, 6, y, 82, (bottom - top) * Pitch - 2)
                Graphics.SetAPen(rp, 1UI)
                NameAt(rp, b, Lanes + lane, 10, y + 11, 9)
                For col As Integer = 0 To cols - 1
                    Dim x = LeftX + col * colW
                    Dim cell = lane * Axis + ViewCol() + col
                    Dim n = Count(b, cell)
                    For line As Integer = top To bottom - 1
                        Dim row = line - start
                        Dim slot = cell * Capacity + row
                        Dim cy = TopY + line * Pitch
                        If row < n Then
                            Dim bg As UInteger = 2UI
                            Dim fg As UInteger = 1UI
                            If slot = selected Then
                                bg = 1UI
                                fg = 2UI
                            End If
                            Box(rp, bg, x, cy, colW - 6, 15)
                            Box(rp, 3UI, x, cy, 4, 15)
                            Box(rp, 1UI, x + 1, cy + 15, colW - 6, 1)
                            Box(rp, 0UI, x + colW - 18, cy + 5, 7, 1)
                            Box(rp, 0UI, x + colW - 18, cy + 8, 7, 1)
                            Graphics.SetAPen(rp, fg)
                            NameAt(rp, b, APTR.ReadUInt8(b, slot), x + 8, cy + 10, (colW - 28) \ 8)
                        ElseIf Not mapped AndAlso row = n AndAlso n < Capacity Then
                            Graphics.SetAPen(rp, 1UI)
                            Caption(rp, x + 8, cy + 11, "+ Card", 6UI)
                        End If
                    Next
                Next
                Box(rp, 1UI, 6, TopY + bottom * Pitch - 1, wide - 25, 1)
            End If
            start += lines
        Next
        Bars(rp)
        Footer(rp, b)
    End Sub
End Class
