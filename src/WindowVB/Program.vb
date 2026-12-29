Imports Amiga
Imports CopperSharp.Compiler

Public Class Program
    Private Shared Sub LabelAt(rp As UInteger, x As Integer, y As Integer, label As CString, length As UInteger)
        Graphics.Move(rp, x, y)
        Graphics.Text(rp, CString.ToUInt32(label), length)
    End Sub

    Private Shared Function Draw() As Integer
        Dim stage = BoardState.Load()
        If stage > 2 Then Return 20
        If stage < 0 Then stage = 0
        ' Classic NewWindow structure, word aligned on 68k.
        Dim nw = Exec.AllocMem(48UI, Exec.MemoryFlags.Clear)
        If nw.IsNull Then Return DOS.RETURN_FAIL
        APTR.WriteUInt16(nw, 0, 12)
        APTR.WriteUInt16(nw, 2, 20)
        APTR.WriteUInt16(nw, 4, 444)
        APTR.WriteUInt16(nw, 6, 116)
        APTR.WriteUInt32(nw, 14, &H100EUI)
        APTR.WriteUInt32(nw, 26, CString.ToUInt32("Kanban | VB.NET"))
        APTR.WriteUInt16(nw, 46, 1)
        Dim win = Intuition.OpenWindow(nw.Raw)
        Exec.FreeMem(nw, 48UI)
        If win = 0UI Then Return DOS.RETURN_FAIL
        Dim rp = APTR.ReadUInt32(APTR.FromPointer(win), 50)
        Graphics.SetDrMd(rp, 0UI)
        Graphics.SetAPen(rp, 1UI)
        Graphics.RectFill(rp, 6, 15, 437, 33)
        Graphics.SetAPen(rp, 2UI)
        LabelAt(rp, 14, 27, "TO DO", 5UI)
        LabelAt(rp, 158, 27, "IN PROGRESS", 11UI)
        LabelAt(rp, 302, 27, "DONE", 4UI)
        Dim x As Integer = 7
        Dim y As Integer = 40
        If stage = 1 Then
            x = 152
            y = 69
        ElseIf stage = 2 Then
            x = 297
            y = 69
        End If
        Graphics.RectFill(rp, x, y, x + 139, y + 26)
        Graphics.RectFill(rp, 152, 40, 291, 66)
        Graphics.RectFill(rp, 297, 40, 436, 66)
        Graphics.SetAPen(rp, 1UI)
        LabelAt(rp, x + 7, y + 16, "Test HTTP", 9UI)
        LabelAt(rp, 158, 56, "Build GUI", 9UI)
        LabelAt(rp, 302, 56, "Hello Amiga", 11UI)
        LabelAt(rp, 14, 106, "3 cards  |  Auto-close in 5 seconds", 35UI)
        DOS.Delay(250)
        Intuition.CloseWindow(win)
        Return DOS.RETURN_OK
    End Function

    <M68kEntryPoint>
    Public Shared Function Main() As Integer
        Dim d = Exec.OpenLibrary("dos.library", 0)
        If Not d.HasValue Then Return 20
        DOS.DOSLibraryBase = d.Value
        Dim g = Exec.OpenLibrary("graphics.library", 0)
        Dim ui = Exec.OpenLibrary("intuition.library", 0)
        Dim result As Integer = 20
        If g.HasValue AndAlso ui.HasValue Then
            Graphics.GraphicsLibraryBase = g.Value
            Intuition.IntuitionLibraryBase = ui.Value
            result = Draw()
        End If
        If ui.HasValue Then Exec.CloseLibrary(ui.Value)
        If g.HasValue Then Exec.CloseLibrary(g.Value)
        Exec.CloseLibrary(d.Value)
        Return result
    End Function
End Class
