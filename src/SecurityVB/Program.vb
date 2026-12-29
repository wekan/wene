Imports Amiga
Imports CopperSharp.Compiler

Public Class Program
    Private Shared Function Emit(buf As APTR) As Integer
        If SecurityCore.Allows(99, 5, 1023) OrElse SecurityCore.Allows(10, 6, 1023) OrElse SecurityCore.Allows(1, 4, -1) Then Return 20
        For op As Integer = 0 To 10
            For role As Integer = 0 To 5
                For facts As Integer = 0 To 1023
                    Dim digit As Byte = 48
                    If SecurityCore.Allows(op, role, facts) Then digit = 49
                    APTR.WriteUInt8(buf, facts, digit)
                Next
                If DOS.Write(DOS.Output(), buf, 1024) <> 1024 Then Return 20
            Next
        Next
        Return 0
    End Function

    <M68kEntryPoint>
    Public Shared Function Main() As Integer
        Dim d = Exec.OpenLibrary("dos.library", 0)
        If Not d.HasValue Then Return 20
        DOS.DOSLibraryBase = d.Value
        Dim buf = Exec.AllocMem(1024UI, Exec.MemoryFlags.Clear)
        Dim result As Integer = 20
        If buf.IsNotNull Then
            result = Emit(buf)
            Exec.FreeMem(buf, 1024UI)
        End If
        Exec.CloseLibrary(d.Value)
        Return result
    End Function
End Class
