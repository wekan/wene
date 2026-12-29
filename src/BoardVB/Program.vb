Imports Amiga
Imports CopperSharp.Compiler

Public Class Card
    Public Title As String
    Public Stage As Integer
    Public Sub New(name As String, column As Integer)
        Title = name
        Stage = column
    End Sub
End Class

Public Class Program
    Private Shared Function RunBoard(count As Integer) As Integer
        Dim cards(count - 1) As Card
        cards(0) = New Card("Read", 0)
        cards(1) = New Card("Build", 1)
        cards(2) = New Card("Test", 2)
        GC.Collect()
        For i As Integer = 0 To count - 1
            Select Case cards(i).Stage
                Case 0
                    DOS.PutStr("TODO  ")
                Case 1
                    DOS.PutStr("DOING ")
                Case 2
                    DOS.PutStr("DONE  ")
            End Select
            Dim text = cards(i).Title & " card" & ChrW(10)
            For j As Integer = 0 To text.Length - 1
                DOS.FPutC(DOS.Output(), AscW(text(j)))
            Next
        Next
        Return DOS.RETURN_OK
    End Function

    <M68kEntryPoint>
    Public Shared Function Main() As Integer
        Dim dosBase = Exec.OpenLibrary("dos.library", 0)
        If Not dosBase.HasValue Then Return DOS.RETURN_FAIL
        DOS.DOSLibraryBase = dosBase.Value
        Dim result = RunBoard(3)
        Exec.CloseLibrary(DOS.DOSLibraryBase)
        Return result
    End Function
End Class
