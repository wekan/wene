Imports Amiga
Imports CopperSharp.Compiler

Public Class Program
    Private Shared Function NextStage() As Integer
        Dim previous = BoardState.Load()
        If previous > 2 Then Return 20
        Dim stage = (previous + 1) Mod 3
        Dim dest = DOS.OpenRaw("vb-demo.stage", DOS.FileMode.NewFile)
        If BPTR.ToUInt32(dest) = 0UI Then Return 20
        Dim written = DOS.FPutC(dest, 48 + stage)
        Dim closed = DOS.Close(dest)
        If written < 0 OrElse closed = 0 Then Return 20
        Return stage
    End Function

    <M68kEntryPoint>
    Public Shared Function Main() As Integer
        Dim dosBase = Exec.OpenLibrary("dos.library", 0)
        If Not dosBase.HasValue Then Return DOS.RETURN_FAIL
        DOS.DOSLibraryBase = dosBase.Value
        Dim stage = NextStage()
        Dim result = DOS.RETURN_OK
        Select Case stage
            Case 0
                DOS.PutStr("TODO: Test HTTP" & ChrW(10))
            Case 1
                DOS.PutStr("DOING: Test HTTP" & ChrW(10))
            Case 2
                DOS.PutStr("DONE: Test HTTP" & ChrW(10))
            Case Else
                result = DOS.RETURN_FAIL
        End Select
        Exec.CloseLibrary(DOS.DOSLibraryBase)
        Return result
    End Function
End Class
