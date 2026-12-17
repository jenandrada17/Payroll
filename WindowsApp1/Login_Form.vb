Imports System.Collections.Generic
Imports FirebirdSql.Data.FirebirdClient

Public Class Login_Form

    Dim loginNo As Integer

    Private Sub btnLogin_Click(sender As Object, e As EventArgs) Handles btnLogin.Click
        If txtUser.Text <> Nothing AndAlso txtPass.Text <> Nothing Then
            Dim mysql As String = "SELECT ID, USER_FULLNAME FROM PAYROLL_USER WHERE USERNAME = @username AND PASSWORD = @password"
            Dim params As New List(Of FbParameter) From {
                New FbParameter("@username", txtUser.Text),
                New FbParameter("@password", EncryptString(txtPass.Text))
            }

            Using ds As DataSet = LoadSQL_Param(mysql, params, "PAYROLL_USER")
                If ds Is Nothing Then Exit Sub

                If ds.Tables.Count > 0 AndAlso ds.Tables(0).Rows.Count > 0 Then
                    Dim dr As DataRow = ds.Tables(0).Rows(0)
                    Dim idx As Integer = Convert.ToInt32(dr("ID"))
                    Dim user As String = If(IsDBNull(dr("USER_FULLNAME")), "", dr("USER_FULLNAME").ToString())

                    frmMainForm.UserName_LBL.Text = user
                    frmMainForm.UserName_LBL.Tag = idx
                    userID = idx
                    loginNo = 0

                    txtUser.Clear()
                    txtPass.Clear()
                    Close()
                    frmMainForm.Accessibility(idx)
                Else
                    loginNo += 1
                    MsgBox("Invalid Username or password", MsgBoxStyle.Critical, "Error")
                End If
            End Using
        Else
            MsgBox("Please complete username and password", MsgBoxStyle.Exclamation, "Error")
        End If
    End Sub

    Friend Function validLogin(user As String, pass As String) As String
        Dim username As String = Nothing
        Dim mysql As String = "SELECT USER_FULLNAME FROM PAYROLL_USER WHERE USERNAME = @username AND PASSWORD = @password"
        Dim params As New List(Of FbParameter) From {
            New FbParameter("@username", user),
            New FbParameter("@password", EncryptString(pass))
        }

        Using ds As DataSet = LoadSQL_Param(mysql, params, "PAYROLL_USER")
            If ds IsNot Nothing AndAlso ds.Tables.Count > 0 AndAlso ds.Tables(0).Rows.Count > 0 Then
                Dim val As Object = ds.Tables(0).Rows(0)("USER_FULLNAME")
                username = If(IsDBNull(val), Nothing, val.ToString())
            End If
        End Using

        Return username
    End Function

    Private Sub txtPass_KeyPress(sender As Object, e As KeyPressEventArgs) Handles txtUser.KeyPress, txtPass.KeyPress
        If e.KeyChar = ChrW(Keys.Enter) Then
            btnLogin.PerformClick()
        End If
    End Sub

    Private Sub Login_Form_Load(sender As Object, e As EventArgs) Handles MyBase.Load
        Me.CenterToScreen()

        Console.WriteLine(EncryptString("jen"))
    End Sub

    Private Sub Box_X_Click(sender As Object, e As EventArgs) Handles Box_X.Click
        txtUser.Clear()
        txtPass.Clear()
        frmMainForm.Close()
    End Sub
End Class