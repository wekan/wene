Imports Amiga
Imports CopperSharp.Compiler

Public Class Program
    <M68kEntryPoint>
    Public Shared Function Main() As Integer
        Dim dosBase = Exec.OpenLibrary("dos.library", 0)
        If Not dosBase.HasValue Then Return DOS.RETURN_FAIL
        DOS.DOSLibraryBase = dosBase.Value
        Dim result As Integer = DOS.RETURN_OK
        For i As Integer = 0 To 11
            Dim role = SecurityCore.Reader
            If i >= 4 Then role = SecurityCore.AssignedEditor
            If i >= 8 Then role = SecurityCore.Editor
            Dim facts = SecurityCore.LiveBoard Or SecurityCore.ActiveGrant Or SecurityCore.CardPermission
            If (i And 2) <> 0 Then facts = facts Or SecurityCore.Assigned
            If (i And 1) = 0 Then facts = facts Or SecurityCore.SourceListPermission
            Dim allowed = SecurityCore.Allows(SecurityCore.EditCard, role, facts)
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
