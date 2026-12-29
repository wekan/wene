Imports Amiga
Imports CopperSharp.Compiler

Public Class Program
    Private Enum Role
        Reader
        AssignedOnly
        Editor
    End Enum

    Private Shared Function CanEdit(roleId As Role, assigned As Boolean, locked As Boolean) As Boolean
        If locked Then Return False
        Select Case roleId
            Case Role.Editor
                Return True
            Case Role.AssignedOnly
                Return assigned
            Case Else
                Return False
        End Select
    End Function

    <M68kEntryPoint>
    Public Shared Function Main() As Integer
        Dim dosBase = Exec.OpenLibrary("dos.library", 0)
        If Not dosBase.HasValue Then Return DOS.RETURN_FAIL
        DOS.DOSLibraryBase = dosBase.Value
        Dim result As Integer = DOS.RETURN_OK
        For i As Integer = 0 To 11
            Dim allowed = CanEdit(CType(i >> 2, Role), (i And 2) <> 0, (i And 1) <> 0)
            Dim expected = i = 6 OrElse i = 8 OrElse i = 10
            If allowed <> expected Then result = DOS.RETURN_FAIL
            If allowed Then
                DOS.PutStr("1")
            Else
                DOS.PutStr("0")
            End If
        Next
        DOS.PutStr(ChrW(10))
        Exec.CloseLibrary(DOS.DOSLibraryBase)
        DOS.DOSLibraryBase = APTR.Null
        Return result
    End Function
End Class
