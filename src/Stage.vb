Imports Amiga

Public Class BoardState
    ' -1 means no saved state. Do not overwrite malformed files.
    Public Shared Function Load() As Integer
        Dim src = DOS.OpenRaw("vb-demo.stage", DOS.FileMode.OldFile)
        If BPTR.ToUInt32(src) = 0UI Then
            If DOS.IoErr() = DOS.Error.ObjectNotFound Then Return -1
            Return 20
        End If
        Dim code = DOS.FGetC(src)
        Dim extra = DOS.FGetC(src)
        DOS.Close(src)
        If extra <> -1 Then Return 20
        Select Case code
            Case 48
                Return 0
            Case 49
                Return 1
            Case 50
                Return 2
        End Select
        Return 20
    End Function
End Class
