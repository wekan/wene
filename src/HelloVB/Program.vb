Imports Amiga
Imports CopperSharp.Compiler

Public Class Program
    <M68kEntryPoint>
    Public Shared Function Main() As Integer
        Dim dosBase = Exec.OpenLibrary("dos.library", 0)
        If Not dosBase.HasValue Then Return DOS.RETURN_FAIL
        DOS.DOSLibraryBase = dosBase.Value
        DOS.PutStr("Hello from VB.NET on Amiga!" & ChrW(10))
        Exec.CloseLibrary(DOS.DOSLibraryBase)
        DOS.DOSLibraryBase = APTR.Null
        Return DOS.RETURN_OK
    End Function
End Class
