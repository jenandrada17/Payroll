Imports System.Data.Common
Imports System.Data.SqlClient
Imports System.Globalization
Imports System.Security
Imports System.Security.Policy
Imports System.Windows.Forms.VisualStyles.VisualStyleElement
Imports FirebirdSql.Data

Public Class frmReport

    Private allowCoolMove As Boolean = False
    Private myCoolPoint As New Point
    Dim PlusS As String = ""

    Private isPaydatesLoaded As Boolean = False
    Private isAllowComboLoaded As Boolean = False
    Private isSILComboLoaded As Boolean = False
    Private isReassignLoaded As Boolean = False
    Private isDeductionLoaded As Boolean = False
    Private isSBULoaded As Boolean = False
    Private is13MonthLoaded As Boolean = False
    Private isPayoutAddLoaded As Boolean = False
    Private isUpdatingPayoutAddCombo As Boolean = False

    Private Sub StartProgress(Optional maxVal As Integer = 100, Optional initialVal As Integer = 10)
        Cursor = System.Windows.Forms.Cursors.WaitCursor
        Me.Update()
        frmMainForm.AppProgressBar.Maximum = Math.Max(10, maxVal)
        frmMainForm.AppProgressBar.Value = Math.Min(Math.Max(0, initialVal), frmMainForm.AppProgressBar.Maximum)
        frmMainForm.AppProgressBar.Visible = True
        frmMainForm.AppProgressBar.Refresh()
    End Sub

    Private Sub StepProgress(currentVal As Integer, Optional stepInterval As Integer = 1)
        If stepInterval <= 1 OrElse (currentVal Mod stepInterval) = 0 OrElse currentVal >= frmMainForm.AppProgressBar.Maximum Then
            frmMainForm.AppProgressBar.Value = Math.Min(Math.Max(0, currentVal), frmMainForm.AppProgressBar.Maximum)
            frmMainForm.AppProgressBar.Refresh()
        End If
    End Sub

    Private Sub EndProgress()
        frmMainForm.AppProgressBar.Value = 0
        frmMainForm.AppProgressBar.Maximum = 1000
        frmMainForm.AppProgressBar.Visible = False
        frmMainForm.AppProgressBar.Refresh()
        Cursor = System.Windows.Forms.Cursors.Default
    End Sub

    Private Sub frmReport_Load(sender As Object, e As EventArgs) Handles MyBase.Load
        EnableDoubleBuffer(SBU_LV)
        EnableDoubleBuffer(DeducHistory_List)
        EnableDoubleBuffer(Month_LV)
        EnableDoubleBuffer(SIL_list)

        cbDeductionStatus.SelectedIndex = 1
    End Sub

    Private Sub frmReport_Shown(sender As Object, e As EventArgs) Handles Me.Shown
        Me.BeginInvoke(New Action(AddressOf InitializeReportsForm))
    End Sub

    Private Sub InitializeReportsForm()
        StartProgress(100, 20)
        Try
            If Not isPaydatesLoaded Then
                Dim comboBoxes As New List(Of System.Windows.Forms.ComboBox) From {
                    PaydateNet_ComboB,
                    PaydateCom_Combo,
                    SumPaydate_Combo,
                    Rem_Paydate_Combo,
                    CostPaydate_Combo,
                    PaydateSBU_Combo,
                    LoanPaydate_Combo,
                    cbPayoutAdd_Paydate
                }
                PopulateComboBoxes_PayDate(comboBoxes, "PAYROLL_PAYOUT", "PAYDATE")
                isPaydatesLoaded = True
            End If

            StepProgress(70)
            LoadActiveReportTab()
        Finally
            EndProgress()
        End Try
    End Sub

    Private Sub EnableDoubleBuffer(ctrl As System.Windows.Forms.Control)
        Dim prop = ctrl.GetType().GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance Or System.Reflection.BindingFlags.NonPublic)
        If prop IsNot Nothing Then prop.SetValue(ctrl, True, Nothing)
    End Sub

    Private Function IsInTab(tp As System.Windows.Forms.TabPage, ctrl As System.Windows.Forms.Control) As Boolean
        Dim cur As System.Windows.Forms.Control = ctrl
        While cur IsNot Nothing
            If cur Is tp Then Return True
            cur = cur.Parent
        End While
        Return False
    End Function

    Private Sub LoadActiveReportTab()
        Dim tab As System.Windows.Forms.TabPage = Reports_Tab.SelectedTab
        If tab Is Nothing Then Exit Sub

        StartProgress(100, 25)
        Try
            If tab Is tabReassignment AndAlso Not isReassignLoaded Then
                PopulatePaydate_Monthly(cbDateEffectivity, "HR_LETTER", "EFFECTIVE_DATE", " WHERE ACTION_NAME = 'REASSIGNMENT'")
                StepProgress(60)
                LoadReassigment()
                isReassignLoaded = True

            ElseIf tab Is tabDeduction AndAlso Not isDeductionLoaded Then
                Lists_Deduction_History(DeducHistory_List)
                isDeductionLoaded = True

            ElseIf tab Is tabSBU AndAlso Not isSBULoaded Then
                Lists_SBU(SBU_LV)
                isSBULoaded = True

            ElseIf tab Is tab13month AndAlso Not is13MonthLoaded Then
                PopulateDateRange13Month()
                is13MonthLoaded = True

            ElseIf Not isAllowComboLoaded AndAlso IsInTab(tab, Allow_Paydate_Combo) Then
                PopulatePaydate_Monthly(Allow_Paydate_Combo, "RECORDED_ALLOW_DEDUC", "PAYDATE")
                isAllowComboLoaded = True

            ElseIf Not isSILComboLoaded AndAlso IsInTab(tab, SILYear_Combo) Then
                PopulatePaydate_Yearly(SILYear_Combo, "PAYROLL_ATTENDANCE", "PAYDATE")
                isSILComboLoaded = True
            ElseIf Not isPayoutAddLoaded AndAlso IsInTab(tab, cbPayoutAdd_Category) Then
                LoadPayoutAdditionalCategories()
                isPayoutAddLoaded = True
            End If
        Finally
            EndProgress()
        End Try
    End Sub

    Private Sub SearchSBU_BTN_Click(sender As Object, e As EventArgs) Handles SearchSBU_BTN.Click
        Lists_SBU(SBU_LV, SearchSBU_TXT.Text)
    End Sub

    Private Sub SearchSBU_TXT_KeyPress(sender As Object, e As KeyPressEventArgs) Handles SearchSBU_TXT.KeyPress
        If IsEnter(e) Then SearchSBU_BTN.PerformClick()
    End Sub

    Friend Sub LoadSBU(Optional bioNo As Integer = 0)
        Rpt_SBU.LocalReport.DataSources.Clear()

        Try
            Dim dt As New DataTable()
            With dt
                .Columns.Add("NAME")
                .Columns.Add("P_AMOUNT")
                .Columns.Add("A_AMOUNT")
                .Columns.Add("PRINCIPAL")
                .Columns.Add("CREDIT")
                .Columns.Add("BALANCE")
                .Columns.Add("DATE")
                .Columns.Add("RECORDS_")
                .Columns.Add("AMOUNT")
            End With


            Dim credit As Decimal = 0
            Dim totalCredit As Decimal = 0
            Dim principal As Decimal = 0
            Dim balance As Decimal = 0

            Dim mysql As String
            Dim fullname As String = Nothing

            mysql = $"select  COALESCE(sum(C.AMOUNT), 0) AS TOTALS, CREDIT, PRINCIPAL, A.DATEHIRED, B.AMOUNT as amnt, DATE_ADDED, BALANCE,
                            LASTNAME || ', ' || FIRSTNAME || 
                            CASE
                                WHEN MIDDLENAME IS NOT NULL AND MIDDLENAME <> '' THEN ' ' || LEFT(MIDDLENAME, 1) || '.' 
                                ELSE ''
                            END || 
                            CASE 
                                WHEN SUFFIX IS NOT NULL AND SUFFIX <> '' THEN ' ' || SUFFIX
                                ELSE ''
                            END AS FULLNAME
                            from TBL_EMPLOYEE A 
                            inner join PAYROLL_SBU B on B.BIO_NO = A.BIOMETRICID 
                            left join RECORDED_ALLOW_DEDUC C on C.BIO_NO = A.BIOMETRICID and C.CATEGORY = 'SBU' and PAYDATE <> '12/15/2021' 
                            WHERE  B.BIO_NO = '{bioNo}' GROUP BY C.AMOUNT, FULLNAME, CREDIT, PRINCIPAL, A.DATEHIRED, B.AMOUNT, DATE_ADDED, BALANCE   ORDER BY FULLNAME ASC "

            Using ds As DataSet = LoadSQL(mysql, "TBL_EMPLOYEE")
                If ds.Tables(0).Rows.Count > 0 Then
                    With ds.Tables(0).Rows(0)
                        fullname = .Item("FULLNAME")
                        credit = IIf(IsDBNull(.Item("CREDIT")), 0, .Item("CREDIT"))
                        totalCredit = credit + CDbl(.Item("TOTALS"))
                        principal = IIf(IsDBNull(.Item("PRINCIPAL")), 0, .Item("PRINCIPAL"))
                        balance = principal - totalCredit

                        Dim datee As Date = IIf(IsDBNull(.Item("DATE_ADDED")), .Item("DATEHIRED"), .Item("DATE_ADDED"))
                        dt.Rows.Add(fullname, principal, principal, FormatNumber(principal), FormatNumber(totalCredit), FormatNumber(balance), datee.ToString("MM/dd/yyyy"), "NO", .Item("amnt"))

                        If credit <> 0 Then     'IF NOT ZERO PARA DILI MASOBRA ANG COUNT NG DATE
                            dt.Rows.Add(fullname, credit, credit, FormatNumber(principal), FormatNumber(totalCredit), FormatNumber(balance), "12/15/2021", "YES", .Item("amnt"))
                        End If

                    End With
                End If
            End Using

            Dim mysqll As String = $"Select  PAYDATE, B.DATEHIRED, AMOUNT  from RECORDED_ALLOW_DEDUC A  
                            left join TBL_EMPLOYEE B on B.BIOMETRICID = A.BIO_NO 
                            WHERE  A.BIO_NO = '{bioNo}'  and A.CATEGORY = 'SBU' and PAYDATE <> '12/15/2021' ORDER BY PAYDATE ASC "

            Using dss As DataSet = LoadSQL(mysqll, "RECORDED_ALLOW_DEDUC")
                If dss.Tables(0).Rows.Count > 0 Then
                    For Each dr In dss.Tables(0).Rows
                        With dr

                            Dim datee As Date = .Item("PAYDATE")
                            Dim amount As Double = .Item("AMOUNT")

                            dt.Rows.Add(fullname, amount, amount, FormatNumber(principal), FormatNumber(totalCredit), FormatNumber(balance), Format(datee, "MM/dd/yyyy"), "YES", amount)

                        End With
                    Next
                End If
            End Using

            Dim DATASET As New Microsoft.Reporting.WinForms.ReportDataSource("DataSet1", dt)
            Rpt_SBU.LocalReport.DataSources.Add(DATASET)
            Rpt_SBU.RefreshReport()

        Catch ex As Exception
            MsgBox(ex.ToString)
        End Try

    End Sub

    Friend Sub LoadSBU_Company(company As String)
        Rpt_SBU.LocalReport.DataSources.Clear()

        Try
            Dim dt As New DataTable()
            With dt
                .Columns.Add("NAME")
                .Columns.Add("P_AMOUNT")
                .Columns.Add("A_AMOUNT")
                .Columns.Add("PRINCIPAL")
                .Columns.Add("CREDIT")
                .Columns.Add("BALANCE")
                .Columns.Add("DATE")
                .Columns.Add("RECORDS_")
                .Columns.Add("AMOUNT")
            End With

            Dim remanticCredit As Decimal = 0
            Dim totalCredit As Decimal = 0
            Dim principal As Decimal = 0
            Dim balance As Decimal = 0
            Dim newPayrollCredit As Decimal = 0
            Dim totalAmount As Decimal = 0
            Dim companyName As String = Nothing

            principal = GetTotal("PRINCIPAL", $"PAYROLL_SBU A LEFT JOIN TBL_EMPLOYEE B ON B.BIOMETRICID = A.BIO_NO WHERE COMPANY = '{company}' AND A.CATEGORY = 'SBU'")
            remanticCredit = GetTotal("CREDIT", $"PAYROLL_SBU A LEFT JOIN TBL_EMPLOYEE B ON B.BIOMETRICID = A.BIO_NO WHERE COMPANY = '{company}' AND A.CATEGORY = 'SBU'")
            totalAmount = GetTotal("AMOUNT", $"PAYROLL_SBU A LEFT JOIN TBL_EMPLOYEE B ON B.BIOMETRICID = A.BIO_NO WHERE COMPANY = '{company}' AND A.CATEGORY = 'SBU'")
            newPayrollCredit = GetTotal("AMOUNT", $"RECORDED_ALLOW_DEDUC A LEFT JOIN TBL_EMPLOYEE B ON B.BIOMETRICID = A.BIO_NO WHERE COMPANY = '{company}' AND A.CATEGORY = 'SBU' AND PAYDATE <> '12/15/2021' ")
            totalCredit = remanticCredit + newPayrollCredit
            balance = principal - totalCredit

            dt.Rows.Add(company, principal, principal, FormatNumber(principal), FormatNumber(totalCredit), FormatNumber(balance), "Principal", "NO", totalAmount)

            If remanticCredit <> 0 Then     'IF NOT ZERO PARA DILI MASOBRA ANG COUNT NG DATE
                dt.Rows.Add(company, remanticCredit, remanticCredit, FormatNumber(principal), FormatNumber(totalCredit), FormatNumber(balance), "From Remantic", "YES", totalAmount)
            End If

            Dim mysqll As String = $"SELECT
                                    EXTRACT(MONTH FROM A.PAYDATE) AS MONTHH,
                                    EXTRACT(YEAR FROM A.PAYDATE) AS YEARR,
                                    SUM(AMOUNT) AS TOTAL_AMOUNT
                                FROM
                                    RECORDED_ALLOW_DEDUC A
                                LEFT JOIN
                                    TBL_EMPLOYEE B ON B.BIOMETRICID = A.BIO_NO
                                WHERE
                                    COMPANY = '{company}' AND
                                    A.CATEGORY = 'SBU' AND
                                    A.PAYDATE <> '12/15/2021' AND 
                                    SOA_PATH IS NULL
                                GROUP BY
                                    EXTRACT(MONTH FROM A.PAYDATE),
                                    EXTRACT(YEAR FROM A.PAYDATE)
                                ORDER BY
                                    EXTRACT(YEAR FROM A.PAYDATE),
                                    EXTRACT(MONTH FROM A.PAYDATE) ASC; "

            Using dss As DataSet = LoadSQL(mysqll, "RECORDED_ALLOW_DEDUC")
                If dss.Tables(0).Rows.Count > 0 Then
                    progressBarStart(dss.Tables(0).Rows.Count)
                    For Each dr In dss.Tables(0).Rows
                        With dr

                            Dim amount As Double = .Item("TOTAL_AMOUNT")
                            Dim monthName As String = New DateTime(.Item("YEARR"), .Item("MONTHH"), 1).ToString("Y")

                            dt.Rows.Add(company, amount, amount, FormatNumber(principal), FormatNumber(totalCredit), FormatNumber(balance), monthName, "YES", amount)

                        End With
                        frmMainForm.AppProgressBar.Value += 1
                    Next
                    progressBarEnd()
                End If
            End Using

            Dim DATASET As New Microsoft.Reporting.WinForms.ReportDataSource("DataSet1", dt)
            Rpt_SBU.LocalReport.ReportEmbeddedResource = "WindowsApp1.rpt_SBU_Company.rdlc"
            Rpt_SBU.LocalReport.DataSources.Add(DATASET)
            Rpt_SBU.RefreshReport()

        Catch ex As Exception
            MsgBox(ex.ToString)
        End Try

    End Sub

    Friend Sub LoadSBU_ViewList()
        Rpt_SBU.LocalReport.DataSources.Clear()
        StartProgress(100, 15)

        Try
            Dim maxPayDate As DateTime
            If PaydateSBU_Combo.Text <> "" Then
                maxPayDate = CDate(PaydateSBU_Combo.Text)
            Else
                maxPayDate = CDate(GetMAX("PAYROLL_PAYOUT", "PAYDATE"))
            End If
            Dim maxDateIso As String = maxPayDate.ToString("yyyy-MM-dd")

            Dim selectedCompany As String = ""
            Dim empStatus As String = ""
            If statusSBU_combo.SelectedIndex <> 0 Then empStatus = $" AND A.EMP_STATUS = '{statusSBU_combo.Text}'"

            If CompanySBU_CB.SelectedIndex = 1 Then
                selectedCompany = "AND A.COMPANY = 'PHOTO'"
            ElseIf CompanySBU_CB.SelectedIndex = 2 Then
                selectedCompany = "AND A.COMPANY = 'P&G UY'"
            ElseIf CompanySBU_CB.SelectedIndex = 3 Then
                selectedCompany = "AND A.COMPANY = 'DALTON'"
            ElseIf CompanySBU_CB.SelectedIndex = 4 Then
                selectedCompany = "AND (A.COMPANY = 'PERFECOM' OR A.HO_CATEGORY IN ('Perfecom Admin Office','Perfecom Admin Operation'))"
            ElseIf CompanySBU_CB.SelectedIndex = 5 Then
                selectedCompany = "AND A.HO_CATEGORY IN ('Construction' , 'Leasing Admin Office')"
            ElseIf CompanySBU_CB.SelectedIndex = 6 Then
                selectedCompany = "AND A.COMPANY = 'HEAD OFFICE'"
            ElseIf CompanySBU_CB.SelectedIndex = 7 Then
                selectedCompany = "AND A.HO_CATEGORY = 'PGC Head Office'"
            End If

            ' 1. Flat single-table query sa RECORDED_ALLOW_DEDUC (walang mabagal na LEFT JOIN subquery)
            Dim sbuSumMap As New Dictionary(Of String, Decimal)(StringComparer.OrdinalIgnoreCase)
            Dim sqlSums As String = $"SELECT BIO_NO, COALESCE(SUM(AMOUNT), 0) AS SBU_SUM FROM RECORDED_ALLOW_DEDUC WHERE CATEGORY = 'SBU' AND PAYDATE BETWEEN '2021-12-31' AND '{maxDateIso}' GROUP BY BIO_NO"
            Using dsSums As DataSet = LoadSQL(sqlSums, "RECORDED_ALLOW_DEDUC")
                If dsSums IsNot Nothing AndAlso dsSums.Tables.Count > 0 Then
                    For Each r As DataRow In dsSums.Tables(0).Rows
                        If Not IsDBNull(r("BIO_NO")) Then
                            sbuSumMap(r("BIO_NO").ToString().Trim()) = CDec(r("SBU_SUM"))
                        End If
                    Next
                End If
            End Using

            StepProgress(45)

            Dim dt As New DataTable()
            With dt
                .Columns.Add("BRANCH")
                .Columns.Add("NAME")
                .Columns.Add("PRINCIPAL")
                .Columns.Add("AMORT")
                .Columns.Add("CREDIT")
                .Columns.Add("BALANCE")
                .Columns.Add("FORM_NAME")
            End With

            Dim mysqll As String = $"SELECT 
                                    B.BIO_NO,
                                    CASE 
                                        WHEN D.BRANCHNAME IS NOT NULL AND D.BRANCHNAME <> '' THEN D.BRANCHNAME 
                                        ELSE A.HO_CATEGORY 
                                    END AS BRANCHNAME, 
                                    A.LASTNAME || ', ' || A.FIRSTNAME || 
                                    CASE WHEN A.MIDDLENAME IS NOT NULL AND A.MIDDLENAME <> '' THEN ' ' || LEFT(A.MIDDLENAME, 1) || '.' ELSE '' END || 
                                    CASE WHEN A.SUFFIX IS NOT NULL AND A.SUFFIX <> '' THEN ' ' || A.SUFFIX ELSE '' END AS FULLNAME, 
                                    B.PRINCIPAL, 
                                    B.AMOUNT AS AMORT, 
                                    B.CREDIT,
                                    B.BALANCE,
                                    A.COMPANY
                                FROM TBL_EMPLOYEE A 
                                INNER JOIN PAYROLL_SBU B ON B.BIO_NO = A.BIOMETRICID 
                                LEFT JOIN PAYROLL_CITY_BRANCH D ON D.BRANCHCODE = A.BRANCHCODE 
                                WHERE A.SOA_PATH IS NULL {empStatus} {selectedCompany}
                                ORDER BY BRANCHNAME, FULLNAME ASC;"

            TestingScript_String(mysqll)
            Dim formStamp As String = $"LIST OF SBU - {Now}"

            Using dss As DataSet = LoadSQL(mysqll, "TBL_EMPLOYEE")
                If dss IsNot Nothing AndAlso dss.Tables.Count > 0 Then
                    Dim rows As DataRowCollection = dss.Tables(0).Rows
                    Dim totalRows As Integer = Math.Max(1, rows.Count)
                    Dim stepInt As Integer = Math.Max(1, totalRows \ 20)
                    Dim idx As Integer = 0

                    For Each dr As DataRow In rows
                        Dim bioKey As String = dr("BIO_NO").ToString().Trim()
                        Dim sbuPaid As Decimal = 0D
                        sbuSumMap.TryGetValue(bioKey, sbuPaid)

                        Dim principal As Decimal = If(IsDBNull(dr("PRINCIPAL")), 0D, CDec(dr("PRINCIPAL")))
                        Dim amort As Decimal = If(IsDBNull(dr("AMORT")), 0D, CDec(dr("AMORT")))
                        Dim initCredit As Decimal = If(IsDBNull(dr("CREDIT")), 0D, CDec(dr("CREDIT")))
                        Dim credit As Decimal = If(IsDBNull(dr("CREDIT")) AndAlso IsDBNull(dr("BALANCE")), sbuPaid, sbuPaid + initCredit)
                        Dim balance As Decimal = principal - credit

                        Dim branch As String = If(IsDBNull(dr("BRANCHNAME")) OrElse String.IsNullOrEmpty(dr("BRANCHNAME").ToString()), "No branch", dr("BRANCHNAME").ToString())
                        Dim company As String = If(IsDBNull(dr("COMPANY")) OrElse String.IsNullOrEmpty(dr("COMPANY").ToString()), "No company", dr("COMPANY").ToString())
                        If company <> "HEAD OFFICE" Then branch = $"{company} - {branch}"

                        dt.Rows.Add(branch, dr("FULLNAME").ToString(), FormatNumber(principal), FormatNumber(amort), FormatNumber(credit), FormatNumber(balance), formStamp)

                        idx += 1
                        If (idx Mod stepInt) = 0 Then StepProgress(45 + CInt((idx * 40.0) / totalRows))
                    Next
                End If
            End Using

            StepProgress(90)
            Dim paramPaydate As String = If(PaydateSBU_Combo.Text = Nothing, "", $"Payroll Date: {PaydateSBU_Combo.Text} - ({statusSBU_combo.Text})")
            Dim parameter As New List(Of Microsoft.Reporting.WinForms.ReportParameter) From {
                New Microsoft.Reporting.WinForms.ReportParameter("paramPaydate", paramPaydate)
            }

            Dim DATASET As New Microsoft.Reporting.WinForms.ReportDataSource("DataSet1", dt)
            Rpt_SBU.LocalReport.ReportEmbeddedResource = "WindowsApp1.rpt_SBU_All.rdlc"
            Rpt_SBU.LocalReport.SetParameters(parameter)
            Rpt_SBU.LocalReport.DataSources.Add(DATASET)
            Rpt_SBU.RefreshReport()

        Catch ex As Exception
            MsgBox(ex.ToString)
        Finally
            EndProgress()
        End Try
    End Sub

    Private Class DeductGroupAcc
        Public Company As String = ""
        Public PhotoCat As String = ""
        Public HoCat As String = ""
        Public Amort As Decimal = 0D
        Public Credit As Decimal = 0D
        Public Principal As Decimal = 0D
        Public NewCred As Decimal = 0D
        Public PartialAmt As Decimal = 0D
    End Class

    Friend Sub LoadDeduction_Company(conditional As String)
        Rpt_Deduction.LocalReport.DataSources.Clear()
        Dim emp_status As String = If(cbDeductionStatus.SelectedIndex = 0, "1=1", "B.EMP_STATUS = 'ACTIVE'")
        StartProgress(100, 15)

        Try
            Dim dt As New DataTable()
            With dt
                .Columns.Add("COMPANY")
                .Columns.Add("PHOTO_CATEGORY")
                .Columns.Add("AMOUNT")
                .Columns.Add("PRINCIPAL")
                .Columns.Add("CREDIT")
                .Columns.Add("BALANCE")
                .Columns.Add("DATE")
                .Columns.Add("AMOUNT_CREDIT")
                .Columns.Add("RECORDS_")
            End With

            Dim credMap As New Dictionary(Of Integer, Decimal)()
            Using dsCred As DataSet = LoadSQL("SELECT R_DEDUC_ID, COALESCE(SUM(AMOUNT), 0) AS NEW_CRED FROM RECORDED_ALLOW_DEDUC WHERE PAYDATE <> '2021-12-15' AND R_DEDUC_ID IS NOT NULL GROUP BY R_DEDUC_ID", "RECORDED_ALLOW_DEDUC")
                If dsCred IsNot Nothing AndAlso dsCred.Tables.Count > 0 Then
                    For Each r As DataRow In dsCred.Tables(0).Rows
                        Dim idKey As Integer
                        If Integer.TryParse(r("R_DEDUC_ID").ToString(), idKey) Then credMap(idKey) = CDec(r("NEW_CRED"))
                    Next
                End If
            End Using

            Dim partMap As New Dictionary(Of Integer, Decimal)()
            Using dsPart As DataSet = LoadSQL("SELECT DEDUCT_ID, COALESCE(SUM(AMOUNT), 0) AS PART_AMT FROM PARTIAL_PAYMENT WHERE DEDUCT_ID IS NOT NULL GROUP BY DEDUCT_ID", "PARTIAL_PAYMENT")
                If dsPart IsNot Nothing AndAlso dsPart.Tables.Count > 0 Then
                    For Each r As DataRow In dsPart.Tables(0).Rows
                        Dim idKey As Integer
                        If Integer.TryParse(r("DEDUCT_ID").ToString(), idKey) Then partMap(idKey) = CDec(r("PART_AMT"))
                    Next
                End If
            End Using

            StepProgress(45)

            Dim amort As Decimal = 0
            Dim remanticCredit As Decimal = 0
            Dim totalCredit As Decimal = 0
            Dim newPayrollCredit As Decimal = 0
            Dim principal As Decimal = 0
            Dim balance As Decimal = 0
            Dim partialPayment As Decimal = 0
            Dim company As String = ""
            Dim company_category As String = ""
            Dim ho_category As String = ""

            Dim groups As New Dictionary(Of String, DeductGroupAcc)(StringComparer.OrdinalIgnoreCase)
            Dim mysql As String = $"SELECT A.ID, COALESCE(A.AMORT, 0) AS AMORT, COALESCE(A.CREDIT, 0) AS CREDIT, COALESCE(A.PRINCIPAL, 0) AS PRINCIPAL,
                                           B.COMPANY, B.PHOTO_CATEGORY, B.HO_CATEGORY
                                    FROM PAYROLL_DEDUCTION A
                                    INNER JOIN TBL_EMPLOYEE B ON B.BIOMETRICID = A.BIO_NO
                                    WHERE {emp_status} {conditional}
                                    ORDER BY B.COMPANY, B.PHOTO_CATEGORY, B.HO_CATEGORY"

            TestingScript_String(mysql)
            Using ds As DataSet = LoadSQL(mysql, "TBL_EMPLOYEE")
                If ds IsNot Nothing AndAlso ds.Tables.Count > 0 Then
                    For Each dr As DataRow In ds.Tables(0).Rows
                        Dim comp As String = If(IsDBNull(dr("COMPANY")), "", dr("COMPANY").ToString())
                        Dim pCat As String = If(IsDBNull(dr("PHOTO_CATEGORY")), "", dr("PHOTO_CATEGORY").ToString())
                        Dim hCat As String = If(IsDBNull(dr("HO_CATEGORY")), "", dr("HO_CATEGORY").ToString())
                        Dim gKey As String = $"{comp}|{pCat}|{hCat}"

                        Dim acc As DeductGroupAcc = Nothing
                        If Not groups.TryGetValue(gKey, acc) Then
                            acc = New DeductGroupAcc With {.Company = comp, .PhotoCat = pCat, .HoCat = hCat}
                            groups.Add(gKey, acc)
                        End If

                        Dim dId As Integer = CInt(dr("ID"))
                        Dim nc As Decimal = 0D : credMap.TryGetValue(dId, nc)
                        Dim pp As Decimal = 0D : partMap.TryGetValue(dId, pp)

                        acc.Amort += CDec(dr("AMORT"))
                        acc.Credit += CDec(dr("CREDIT"))
                        acc.Principal += CDec(dr("PRINCIPAL"))
                        acc.NewCred += nc
                        acc.PartialAmt += pp
                    Next
                End If
            End Using

            For Each acc As DeductGroupAcc In groups.Values
                amort = acc.Amort
                remanticCredit = acc.Credit
                principal = acc.Principal
                newPayrollCredit = acc.NewCred
                partialPayment = acc.PartialAmt
                totalCredit = remanticCredit + newPayrollCredit + partialPayment
                balance = principal - totalCredit
                company = acc.Company
                ho_category = acc.HoCat
                company_category = ""

                If company = "PHOTO" Then
                    company_category = acc.PhotoCat
                ElseIf ho_category <> "" Then
                    company_category = ho_category
                End If

                dt.Rows.Add(company, company_category, FormatNumber(amort), FormatNumber(principal), FormatNumber(totalCredit), FormatNumber(balance), "Principal", principal.ToString("N"), "NO")
                If remanticCredit <> 0 Then
                    dt.Rows.Add(company, company_category, FormatNumber(amort), FormatNumber(principal), FormatNumber(totalCredit), FormatNumber(balance), "From Remantic", remanticCredit.ToString("N"), "YES")
                End If
                If partialPayment <> 0 Then
                    dt.Rows.Add(company, company_category, FormatNumber(amort), FormatNumber(principal), FormatNumber(totalCredit), FormatNumber(balance), "Partial Payment", partialPayment.ToString("N"), "YES")
                End If
            Next

            StepProgress(70)

            Dim mysqll As String = $"SELECT 
                                        EXTRACT(MONTH FROM C.PAYDATE) AS MONTHH, 
                                        EXTRACT(YEAR FROM C.PAYDATE) AS YEARR,
                                        B.COMPANY, B.PHOTO_CATEGORY, B.HO_CATEGORY,
                                        SUM(C.AMOUNT) AS TOTAL_AMOUNT 
                                    FROM PAYROLL_DEDUCTION A
                                    INNER JOIN TBL_EMPLOYEE B ON B.BIOMETRICID = A.BIO_NO   
                                    INNER JOIN RECORDED_ALLOW_DEDUC C ON C.BIO_NO = A.BIO_NO AND C.R_DEDUC_ID = A.ID  
                                    WHERE {emp_status} {conditional} AND C.PAYDATE <> '2021-12-15'
                                    GROUP BY 
                                        EXTRACT(MONTH FROM C.PAYDATE),
                                        EXTRACT(YEAR FROM C.PAYDATE), 
                                        B.COMPANY, B.PHOTO_CATEGORY, B.HO_CATEGORY
                                    ORDER BY 
                                        EXTRACT(YEAR FROM C.PAYDATE),
                                        EXTRACT(MONTH FROM C.PAYDATE)"

            TestingScript_String(mysqll)
            Using dss As DataSet = LoadSQL(mysqll, "RECORDED_ALLOW_DEDUC")
                If dss IsNot Nothing AndAlso dss.Tables.Count > 0 Then
                    For Each dr As DataRow In dss.Tables(0).Rows
                        Dim amount As Double = CDbl(dr("TOTAL_AMOUNT"))
                        Dim monthName As String = New DateTime(CInt(dr("YEARR")), CInt(dr("MONTHH")), 1).ToString("Y")
                        company = If(IsDBNull(dr("COMPANY")), "", dr("COMPANY").ToString())
                        ho_category = If(IsDBNull(dr("HO_CATEGORY")), "", dr("HO_CATEGORY").ToString())
                        company_category = ""

                        If company = "PHOTO" Then
                            company_category = If(IsDBNull(dr("PHOTO_CATEGORY")), "", dr("PHOTO_CATEGORY").ToString())
                        ElseIf ho_category <> "" Then
                            company_category = ho_category
                        End If

                        dt.Rows.Add(company, company_category, FormatNumber(amort), FormatNumber(principal), FormatNumber(totalCredit), FormatNumber(balance), monthName, amount.ToString("N"), "YES")
                    Next
                End If
            End Using

            StepProgress(90)
            Dim DATASET As New Microsoft.Reporting.WinForms.ReportDataSource("DataSet1", dt)
            Rpt_Deduction.LocalReport.ReportEmbeddedResource = "WindowsApp1.rpt_Deduction_Company.rdlc"
            Rpt_Deduction.LocalReport.DataSources.Add(DATASET)
            Rpt_Deduction.RefreshReport()

        Catch ex As Exception
            MsgBox(ex.ToString)
        Finally
            EndProgress()
        End Try
    End Sub

    Friend Sub LoadDeduction(deduct_id As Integer, category As String, fullname As String)
        Rpt_Deduction.LocalReport.DataSources.Clear()
        StartProgress(100, 20)

        Try
            Dim dt As New DataTable()
            With dt
                .Columns.Add("PAYDATE")
                .Columns.Add("AMOUNT")
                .Columns.Add("RECORDS_")
            End With

            Dim a_amount As Decimal = GetData_Decimal("AMORT", $"PAYROLL_DEDUCTION WHERE ID = '{deduct_id}'")
            Dim credit As Decimal = GetData_Decimal("CREDIT", $"PAYROLL_DEDUCTION WHERE ID = '{deduct_id}'")
            Dim principal As Decimal = GetData_Decimal("PRINCIPAL", $"PAYROLL_DEDUCTION WHERE ID = '{deduct_id}'")
            Dim partialPayment As Decimal = GetData_Decimal("AMOUNT", $"PARTIAL_PAYMENT WHERE DEDUCT_ID = '{deduct_id}'")
            Dim totalCredit As Decimal = credit + partialPayment + GetTotal("AMOUNT", $"RECORDED_ALLOW_DEDUC WHERE R_DEDUC_ID = '{deduct_id}' and PAYDATE <> '12/15/2021'")
            Dim balance As Decimal = principal - totalCredit
            Dim status As String = ""

            Dim datt As Date = GetData("DATEE", $"PAYROLL_DEDUCTION WHERE ID = '{deduct_id}'")

            dt.Rows.Add(Format(datt, "MMMM dd, yyyy"), principal.ToString("N"), "NO")
            dt.Rows.Add("December 15, 2021", credit.ToString("N"), "YES")

            Dim mysqll As String = $"SELECT PAYDATE, AMOUNT FROM RECORDED_ALLOW_DEDUC WHERE R_DEDUC_ID = '{deduct_id}' AND PAYDATE <> '2021-12-15' ORDER BY PAYDATE ASC"
            Using dss As DataSet = LoadSQL(mysqll, "RECORDED_ALLOW_DEDUC")
                If dss IsNot Nothing AndAlso dss.Tables.Count > 0 Then
                    For Each dr As DataRow In dss.Tables(0).Rows
                        Dim datee As Date = dr("PAYDATE")
                        Dim amount As Double = dr("AMOUNT")
                        dt.Rows.Add(Format(datee, "MMMM dd, yyyy"), amount.ToString("N"), "YES")
                    Next
                End If
            End Using

            mysqll = $"SELECT AMOUNT FROM PARTIAL_PAYMENT WHERE DEDUCT_ID = '{deduct_id}' ORDER BY DATEE ASC"
            Using dss As DataSet = LoadSQL(mysqll, "PARTIAL_PAYMENT")
                If dss IsNot Nothing AndAlso dss.Tables.Count > 0 Then
                    For Each dr As DataRow In dss.Tables(0).Rows
                        dt.Rows.Add("Partial Payment", CDbl(dr("AMOUNT")).ToString("N"), "YES")
                    Next
                End If
            End Using

            If GetData("STATUS", $"PAYROLL_DEDUCTION WHERE ID = '{deduct_id}'") <> "" AndAlso balance > 0 Then
                dt.Rows.Add("Advance Payment", balance.ToString("N"), "YES")
                balance = 0
            End If

            StepProgress(85)
            Dim parameter As New List(Of Microsoft.Reporting.WinForms.ReportParameter) From {
                New Microsoft.Reporting.WinForms.ReportParameter("paramName", fullname),
                New Microsoft.Reporting.WinForms.ReportParameter("paramCategory", category),
                New Microsoft.Reporting.WinForms.ReportParameter("paramAmount", a_amount.ToString("N")),
                New Microsoft.Reporting.WinForms.ReportParameter("paramPrincipal", principal.ToString("N")),
                New Microsoft.Reporting.WinForms.ReportParameter("paramAmountPaid", totalCredit.ToString("N")),
                New Microsoft.Reporting.WinForms.ReportParameter("paramCategory", category),
                New Microsoft.Reporting.WinForms.ReportParameter("paramBalance", balance.ToString("N") & status)
            }

            Dim DATASET As New Microsoft.Reporting.WinForms.ReportDataSource("DataSet1", dt)
            Rpt_Deduction.LocalReport.DataSources.Add(DATASET)
            Rpt_Deduction.LocalReport.SetParameters(parameter)
            Rpt_Deduction.RefreshReport()

        Catch ex As Exception
            MsgBox(ex.ToString)
        Finally
            EndProgress()
        End Try
    End Sub

    Private Function GetBranchMinRateLookup(ByRef gensanMin As Double) As Dictionary(Of String, Double)
        Dim lookup As New Dictionary(Of String, Double)(StringComparer.OrdinalIgnoreCase)
        gensanMin = 0
        Using ds As DataSet = LoadSQL("SELECT BRANCHCODE, CITY, MINIMUM_RATE FROM PAYROLL_CITY_BRANCH", "PAYROLL_CITY_BRANCH")
            If ds IsNot Nothing AndAlso ds.Tables.Count > 0 Then
                For Each r As DataRow In ds.Tables(0).Rows
                    Dim rate As Double = If(IsDBNull(r("MINIMUM_RATE")), 0, CDbl(r("MINIMUM_RATE")))
                    If gensanMin = 0 AndAlso Not IsDBNull(r("CITY")) AndAlso r("CITY").ToString().Trim().Equals("GENSAN", StringComparison.OrdinalIgnoreCase) Then
                        gensanMin = rate
                    End If
                    If Not IsDBNull(r("BRANCHCODE")) Then
                        Dim bCode As String = r("BRANCHCODE").ToString().Trim()
                        If bCode <> "" AndAlso Not lookup.ContainsKey(bCode) Then lookup.Add(bCode, rate)
                    End If
                Next
            End If
        End Using
        Return lookup
    End Function

    Private Class EmpPaydateSummary
        Public SBU As Decimal = 0D
        Public MP2 As Decimal = 0D
        Public CA As Decimal = 0D
        Public WHTAX As Decimal = 0D
        Public ECS As Decimal = 0D
        Public SSSLOAN As Decimal = 0D
        Public PAGIBIGLOAN As Decimal = 0D
        Public MONTH13_RECORDED As Decimal = 0D
        Public PI_ECOLA_SIL As Decimal = 0D
        Public SIL As Decimal = 0D
        Public PERF_IN As Decimal = 0D
        Public SALES_IN As Decimal = 0D
        Public OTHER_ADDTL As Decimal = 0D
    End Class

    Private Function LoadPaydateAllowDeducLookup(paydatee As String) As Dictionary(Of String, EmpPaydateSummary)
        Dim dict As New Dictionary(Of String, EmpPaydateSummary)(StringComparer.OrdinalIgnoreCase)
        Dim payDateIso As String = CDate(paydatee).ToString("yyyy-MM-dd")
        Dim sql As String = $"SELECT 
                BIO_NO,
                COALESCE(SUM(CASE WHEN TRANSAC_NAME = 'DEDUCTION' AND CATEGORY = 'SBU' THEN AMOUNT ELSE 0 END), 0) AS SBU_AMT,
                COALESCE(SUM(CASE WHEN TRANSAC_NAME = 'DEDUCTION' AND (CATEGORY LIKE 'MP2 (%' OR CATEGORY = 'MP2') THEN AMOUNT ELSE 0 END), 0) AS MP2_AMT,
                COALESCE(SUM(CASE WHEN TRANSAC_NAME = 'DEDUCTION' AND UPPER(CATEGORY) LIKE '%CASH ADVANCE%' THEN AMOUNT ELSE 0 END), 0) AS CA_AMT,
                COALESCE(SUM(CASE WHEN TRANSAC_NAME = 'DEDUCTION' AND CATEGORY = 'Withholding Tax' THEN AMOUNT ELSE 0 END), 0) AS WHTAX_AMT,
                COALESCE(SUM(CASE WHEN TRANSAC_NAME = 'DEDUCTION' AND UPPER(CATEGORY) LIKE '%ECS%' THEN AMOUNT ELSE 0 END), 0) AS ECS_AMT,
                COALESCE(SUM(CASE WHEN TRANSAC_NAME = 'DEDUCTION' AND CATEGORY = 'SSS LOAN' THEN AMOUNT ELSE 0 END), 0) AS SSS_AMT,
                COALESCE(SUM(CASE WHEN TRANSAC_NAME = 'DEDUCTION' AND CATEGORY = 'PAG-IBIG LOAN' THEN AMOUNT ELSE 0 END), 0) AS PAGIBIG_AMT,
                COALESCE(SUM(CASE WHEN CATEGORY = '13th Month Pay' THEN AMOUNT ELSE 0 END), 0) AS MONTH13_AMT,
                COALESCE(SUM(CASE WHEN TRANSAC_NAME = 'ALLOWANCE' AND CATEGORY <> '13th Month Pay' THEN AMOUNT ELSE 0 END), 0) AS PI_ECOLA_SIL_AMT,
                COALESCE(SUM(CASE WHEN TRANSAC_NAME = 'ALLOWANCE' AND CATEGORY = 'SIL' THEN AMOUNT ELSE 0 END), 0) AS SIL_AMT,
                COALESCE(SUM(CASE WHEN TRANSAC_NAME = 'ALLOWANCE' AND CATEGORY = 'PERFORMANCE INCENTIVES' THEN AMOUNT ELSE 0 END), 0) AS PERF_IN_AMT,
                COALESCE(SUM(CASE WHEN TRANSAC_NAME = 'ALLOWANCE' AND CATEGORY = 'Sales Incentive' THEN AMOUNT ELSE 0 END), 0) AS SALES_IN_AMT,
                COALESCE(SUM(CASE WHEN TRANSAC_NAME = 'ALLOWANCE' AND CATEGORY NOT IN ('13th Month Pay','Sales Incentive','PERFORMANCE INCENTIVES','SIL') THEN AMOUNT ELSE 0 END), 0) AS OTHER_ADDTL_AMT
            FROM RECORDED_ALLOW_DEDUC
            WHERE PAYDATE = '{payDateIso}'
            GROUP BY BIO_NO"

        Using ds As DataSet = LoadSQL(sql, "RECORDED_ALLOW_DEDUC")
            If ds IsNot Nothing AndAlso ds.Tables.Count > 0 Then
                For Each dr As DataRow In ds.Tables(0).Rows
                    If Not IsDBNull(dr("BIO_NO")) Then
                        Dim key As String = dr("BIO_NO").ToString().Trim()
                        dict(key) = New EmpPaydateSummary() With {
                            .SBU = CDec(dr("SBU_AMT")),
                            .MP2 = CDec(dr("MP2_AMT")),
                            .CA = CDec(dr("CA_AMT")),
                            .WHTAX = CDec(dr("WHTAX_AMT")),
                            .ECS = CDec(dr("ECS_AMT")),
                            .SSSLOAN = CDec(dr("SSS_AMT")),
                            .PAGIBIGLOAN = CDec(dr("PAGIBIG_AMT")),
                            .MONTH13_RECORDED = CDec(dr("MONTH13_AMT")),
                            .PI_ECOLA_SIL = CDec(dr("PI_ECOLA_SIL_AMT")),
                            .SIL = CDec(dr("SIL_AMT")),
                            .PERF_IN = CDec(dr("PERF_IN_AMT")),
                            .SALES_IN = CDec(dr("SALES_IN_AMT")),
                            .OTHER_ADDTL = CDec(dr("OTHER_ADDTL_AMT"))
                        }
                    End If
                Next
            End If
        End Using

        Return dict
    End Function

    Public Sub LoadNet_Print(mysqll As String)
        If PaydateNet_ComboB.SelectedIndex < 0 Then Exit Sub

        ReportV_NetPay.LocalReport.DataSources.Clear()
        StartProgress(100, 10)

        Dim paydatee As String = PaydateNet_ComboB.SelectedItem
        Dim linee As String = Nothing
        Dim fullname As String = Nothing

        Dim date_pay As DateTime = Convert.ToDateTime(PaydateNet_ComboB.Text).Date
        Dim payDateIso As String = date_pay.ToString("yyyy-MM-dd")
        Dim period As String = If(IsLastDay(date_pay), "2nd Period", "1st Period")
        Dim is13MonthPaydate As Boolean = (date_pay = New DateTime(Today.Year, 5, 15) OrElse date_pay = New DateTime(Today.Year, 12, 15))

        Try
            Dim dt_NetPay As New DataTable()
            With dt_NetPay
                .Columns.Add("EMP_NO")
                .Columns.Add("FULLNAME")
                .Columns.Add("BASIC")
                .Columns.Add("OVERTIME")
                .Columns.Add("HOLIDAY")
                .Columns.Add("N_DIFF")
                .Columns.Add("PI_ECOLA_SIL")
                .Columns.Add("TARDINESS")
                .Columns.Add("SSS")
                .Columns.Add("PHIC")
                .Columns.Add("PAGIBIG")
                .Columns.Add("CHARGES_SBU")
                .Columns.Add("NET_PAY")
                .Columns.Add("BRANCH_CODE")
                .Columns.Add("PAYDATE")
                .Columns.Add("PERIOD")
                .Columns.Add("COMPANY")
                .Columns.Add("HO_CATEGORY")
                .Columns.Add("PLUS")
                .Columns.Add("MONTH_13")
                .Columns.Add("ACCOUNT_NO")
                .Columns.Add("CHARGES_MP2")
                .Columns.Add("CHARGES_CA")
                .Columns.Add("CHARGES_ECS")
                .Columns.Add("CHARGES_OTHERS")
                .Columns.Add("LOAN_SSS")
                .Columns.Add("LOAN_PAGIBIG")
            End With

            Dim deducLookup As Dictionary(Of String, EmpPaydateSummary) = LoadPaydateAllowDeducLookup(paydatee)
            StepProgress(25)

            TestingScript_String(mysqll)

            Using ds As DataSet = LoadSQL(mysqll, "PAYROLL_PAYOUT")
                If ds IsNot Nothing AndAlso ds.Tables.Count > 0 AndAlso ds.Tables(0).Rows.Count > 0 Then
                    Dim rows As DataRowCollection = ds.Tables(0).Rows
                    Dim totalRows As Integer = Math.Max(1, rows.Count)
                    Dim stepInt As Integer = Math.Max(1, totalRows \ 25)
                    Dim rowIdx As Integer = 0
                    Dim payrollStr As String = date_pay.ToString("MMMM dd, yyyy")
                    Dim hasBranchCodeAlias As Boolean = ds.Tables(0).Columns.Contains("BRANCH_CODE")
                    Dim hasBioIdCol As Boolean = ds.Tables(0).Columns.Contains("BIOMETRIC_ID")

                    For Each dr As DataRow In rows
                        With dr
                            Dim EMP_NO As String = If(IsDBNull(.Item("EMP_NO")), "", .Item("EMP_NO").ToString())
                            Dim BIO_NO As String = If(hasBioIdCol, .Item("BIOMETRIC_ID").ToString(), .Item("BIOMETRICID").ToString()).Trim()

                            linee = "FULLNAME"
                            Dim namee As String = If(ds.Tables(0).Columns.Contains("FULLNAME"), .Item("FULLNAME").ToString(), $"{ .Item("LASTNAME")}, { .Item("FIRSTNAME")}")
                            fullname = namee
                            Dim ACCOUNTNO As String = If(IsDBNull(.Item("ACCOUNTNO")), "", .Item("ACCOUNTNO").ToString())
                            Dim BASIC As Double = .Item("TOTAL_BASIC")
                            Dim OVERTIME As Decimal = .Item("TOTAL_OVERTIME")
                            Dim HOLIDAY As Decimal = .Item("TOTAL_REGHOLIDAY") + .Item("TOTAL_SPECHOLIDAY")
                            Dim N_DIFF As Decimal = .Item("TOTAL_NIGHT_RATE")

                            Dim empSum As EmpPaydateSummary = Nothing
                            If Not deducLookup.TryGetValue(BIO_NO, empSum) Then empSum = New EmpPaydateSummary()

                            linee = "PI_ECOLA_SIL"
                            Dim PI_ECOLA_SIL As Double = CDbl(empSum.PI_ECOLA_SIL)

                            Dim TARDINESS As Double = .Item("TOTAL_LATE_UT")
                            Dim SSS As Double = .Item("SSS_COMP")
                            Dim PHIC As Double = .Item("PHILHEALTH_COMP")
                            Dim PAGIBIG As Double = .Item("PAGIBIG_COMP")
                            Dim NET_PAY As Double = .Item("NET_PAY")
                            Dim COMPANY As String = If(IsDBNull(.Item("COMPANY")), "", .Item("COMPANY").ToString())
                            Dim HO_CATEGORY As String = If(IsDBNull(.Item("HO_CATEGORY")), "", .Item("HO_CATEGORY").ToString())
                            Dim isFixMonthly As Boolean = If(IsDBNull(.Item("FIX_MONTHLY_RATE")), False, CBool(.Item("FIX_MONTHLY_RATE")))

                            Dim CHARGES_SBU As Decimal = empSum.SBU
                            Dim CHARGES_MP2 As Decimal = empSum.MP2
                            Dim CHARGES_CA As Decimal = empSum.CA
                            Dim CHARGES_ECS As Decimal = empSum.ECS
                            Dim LOAN_SSS As Decimal = empSum.SSSLOAN
                            Dim LOAN_PAGIBIG As Decimal = empSum.PAGIBIGLOAN
                            Dim OVERALL_CHARGES As Decimal = .Item("TOTAL_DEDUCTION")
                            Dim COMBINE_CHARGES As Decimal = CHARGES_SBU + CHARGES_MP2 + CHARGES_CA + CHARGES_ECS + LOAN_SSS + LOAN_PAGIBIG
                            Dim CHARGES_OTHERS As Decimal = If(OVERALL_CHARGES >= COMBINE_CHARGES, OVERALL_CHARGES - COMBINE_CHARGES, 0D)

                            Dim rawBranchCode As String = If(hasBranchCodeAlias,
                                                             If(IsDBNull(.Item("BRANCH_CODE")), "", .Item("BRANCH_CODE").ToString()),
                                                             If(IsDBNull(.Item("BRANCHCODE")), "", .Item("BRANCHCODE").ToString()))
                            Dim BRANCH_CODE As String = If(rawBranchCode = "", HO_CATEGORY, If(IsDBNull(.Item("BRANCHNAME")), "", .Item("BRANCHNAME").ToString()))

                            If isFixMonthly Then
                                OVERTIME = 0
                                HOLIDAY = 0
                                TARDINESS = 0
                            End If

                            If COMPANY = "DALTON" Then
                                BRANCH_CODE = If(rawBranchCode = "", HO_CATEGORY, TitleCase(COMPANY) & "-" & .Item("BRANCHNAME"))
                            End If

                            If HO_CATEGORY = "GHS/P&G UY Admin Office" OrElse HO_CATEGORY = "GHS/P&G UY Admin Operation" Then
                                COMPANY = "P&G UY"
                                BRANCH_CODE = HO_CATEGORY
                            ElseIf HO_CATEGORY.Contains("Dalton") Then
                                COMPANY = "DALTON"
                                BRANCH_CODE = HO_CATEGORY
                            ElseIf HO_CATEGORY.Contains("Photo") OrElse HO_CATEGORY.Contains("PGC") Then
                                COMPANY = "PHOTO"
                                BRANCH_CODE = HO_CATEGORY
                            End If

                            If PlusS = "PGC" OrElse PlusS = "PTU" Then
                                COMPANY = "PGC"
                                BRANCH_CODE = HO_CATEGORY
                            End If

                            Dim tempPlus As String = PlusS
                            If PlusS = "DAVAO PERFECT" OrElse (PlusS = "GENSAN PERFECT" AndAlso HO_CATEGORY = "") Then BRANCH_CODE = "Perfect-" & .Item("BRANCHNAME")
                            If PlusS = "JR PHOTO" Then BRANCH_CODE = "JR Photo-" & .Item("BRANCHNAME")
                            If COMPANY = "PHOTO" Then tempPlus = $"{COMPANY}({PlusS})"

                            If PlusS = "ALL" Then
                                COMPANY = "ALL COMPANY"
                                BRANCH_CODE = "ALL BRANCHES"
                            End If

                            Dim MONTH_13 As Decimal = If(is13MonthPaydate, empSum.MONTH13_RECORDED, 0D)

                            dt_NetPay.Rows.Add(EMP_NO, namee, BASIC.ToString("n"), OVERTIME.ToString("n"), HOLIDAY.ToString("n"), N_DIFF.ToString("n"),
                                               PI_ECOLA_SIL.ToString("n"), TARDINESS.ToString("n"), SSS.ToString("n"), PHIC.ToString("n"), PAGIBIG.ToString("n"),
                                               CHARGES_SBU.ToString("n"), NET_PAY.ToString("n"), BRANCH_CODE, payrollStr, period, COMPANY,
                                               HO_CATEGORY, tempPlus, MONTH_13.ToString("n"), ACCOUNTNO, CHARGES_MP2, CHARGES_CA, CHARGES_ECS, CHARGES_OTHERS,
                                               LOAN_SSS, LOAN_PAGIBIG)
                        End With

                        rowIdx += 1
                        If (rowIdx Mod stepInt) = 0 Then StepProgress(25 + CInt((rowIdx * 50.0) / totalRows))
                    Next

                    StepProgress(80)

                    ' 1-pass summary query imbes na 18 hiwalay na GetOVERALL_SUM queries
                    Dim TOTAL_EMP As Integer = 0
                    Dim TOTAL_BASIC As Decimal = 0D, TOTAL_OT As Decimal = 0D, TOTAL_HOLIDAY As Decimal = 0D
                    Dim TOTAL_NDIFF As Double = 0, TOTAL_TARDINESS As Double = 0, TOTAL_SSS As Double = 0
                    Dim TOTAL_PHIC As Double = 0, TOTAL_PAGIBIG As Double = 0, TOTAL_NET_PAY As Double = 0, TOTAL_CHARGES As Double = 0

                    Dim sqlTotals As String = $"SELECT COUNT(ID) AS C_EMP,
                                                COALESCE(SUM(TOTAL_BASIC), 0) AS S_BASIC,
                                                COALESCE(SUM(TOTAL_OVERTIME), 0) AS S_OT,
                                                COALESCE(SUM(TOTAL_REGHOLIDAY), 0) + COALESCE(SUM(TOTAL_SPECHOLIDAY), 0) AS S_HOL,
                                                COALESCE(SUM(TOTAL_NIGHT_RATE), 0) AS S_NDIFF,
                                                COALESCE(SUM(TOTAL_LATE_UT), 0) AS S_LATE,
                                                COALESCE(SUM(SSS_COMP), 0) AS S_SSS,
                                                COALESCE(SUM(PHILHEALTH_COMP), 0) AS S_PHIC,
                                                COALESCE(SUM(PAGIBIG_COMP), 0) AS S_PAG,
                                                COALESCE(SUM(NET_PAY), 0) AS S_NET,
                                                COALESCE(SUM(TOTAL_DEDUCTION), 0) AS S_DEDUC
                                                FROM PAYROLL_PAYOUT WHERE PAYDATE = '{payDateIso}'"
                    Using dsTot As DataSet = LoadSQL(sqlTotals, "PAYROLL_PAYOUT")
                        If dsTot IsNot Nothing AndAlso dsTot.Tables.Count > 0 AndAlso dsTot.Tables(0).Rows.Count > 0 Then
                            Dim tr As DataRow = dsTot.Tables(0).Rows(0)
                            TOTAL_EMP = CInt(tr("C_EMP"))
                            TOTAL_BASIC = CDec(tr("S_BASIC"))
                            TOTAL_OT = CDec(tr("S_OT"))
                            TOTAL_HOLIDAY = CDec(tr("S_HOL"))
                            TOTAL_NDIFF = CDbl(tr("S_NDIFF"))
                            TOTAL_TARDINESS = CDbl(tr("S_LATE"))
                            TOTAL_SSS = CDbl(tr("S_SSS"))
                            TOTAL_PHIC = CDbl(tr("S_PHIC"))
                            TOTAL_PAGIBIG = CDbl(tr("S_PAG"))
                            TOTAL_NET_PAY = CDbl(tr("S_NET"))
                            TOTAL_CHARGES = CDbl(tr("S_DEDUC"))
                        End If
                    End Using

                    Dim TOTAL_PI_ECOLA_SIL As Double = Get_PI_ECOLA_SIL_TOTAL(paydatee)
                    Dim TOTAL_13MONTH As Double = Get13MONTH_TOTAL(paydatee)

                    Dim TOTAL_CHARGES_SBU As Decimal = 0D, TOTAL_CHARGES_MP2 As Decimal = 0D, TOTAL_CHARGES_CA As Decimal = 0D
                    Dim TOTAL_CHARGES_ECS As Decimal = 0D, TOTAL_LOAN_SSS As Decimal = 0D, TOTAL_LOAN_PAGIBIG As Decimal = 0D
                    For Each s As EmpPaydateSummary In deducLookup.Values
                        TOTAL_CHARGES_SBU += s.SBU
                        TOTAL_CHARGES_MP2 += s.MP2
                        TOTAL_CHARGES_CA += s.CA
                        TOTAL_CHARGES_ECS += s.ECS
                        TOTAL_LOAN_SSS += s.SSSLOAN
                        TOTAL_LOAN_PAGIBIG += s.PAGIBIGLOAN
                    Next

                    Dim TOTAL_COMBINE_CHARGES As Decimal = TOTAL_CHARGES_SBU + TOTAL_CHARGES_MP2 + TOTAL_CHARGES_CA + TOTAL_CHARGES_ECS + TOTAL_LOAN_SSS + TOTAL_LOAN_PAGIBIG
                    Dim TOTAL_CHARGES_OTHERS As Decimal = If(CDec(TOTAL_CHARGES) >= TOTAL_COMBINE_CHARGES, CDec(TOTAL_CHARGES) - TOTAL_COMBINE_CHARGES, 0D)

                    Dim paramList As New List(Of Microsoft.Reporting.WinForms.ReportParameter) From {
                        New Microsoft.Reporting.WinForms.ReportParameter("paramEmployees", TOTAL_EMP.ToString()),
                        New Microsoft.Reporting.WinForms.ReportParameter("paramBasic", TOTAL_BASIC.ToString("N")),
                        New Microsoft.Reporting.WinForms.ReportParameter("paramOvertime", TOTAL_OT.ToString("N")),
                        New Microsoft.Reporting.WinForms.ReportParameter("paramHoliday", TOTAL_HOLIDAY.ToString("N")),
                        New Microsoft.Reporting.WinForms.ReportParameter("paramNDiff", TOTAL_NDIFF.ToString("N")),
                        New Microsoft.Reporting.WinForms.ReportParameter("paramPI_Ecola_SIL", TOTAL_PI_ECOLA_SIL.ToString("N")),
                        New Microsoft.Reporting.WinForms.ReportParameter("paramTardiness", TOTAL_TARDINESS.ToString("N")),
                        New Microsoft.Reporting.WinForms.ReportParameter("paramSSS", TOTAL_SSS.ToString("N")),
                        New Microsoft.Reporting.WinForms.ReportParameter("paramPHIC", TOTAL_PHIC.ToString("N")),
                        New Microsoft.Reporting.WinForms.ReportParameter("paramPagibig", TOTAL_PAGIBIG.ToString("N")),
                        New Microsoft.Reporting.WinForms.ReportParameter("paramNetPay", TOTAL_NET_PAY.ToString("N")),
                        New Microsoft.Reporting.WinForms.ReportParameter("param13Month", TOTAL_13MONTH.ToString("N")),
                        New Microsoft.Reporting.WinForms.ReportParameter("paramCharges_SBU", TOTAL_CHARGES_SBU.ToString("N")),
                        New Microsoft.Reporting.WinForms.ReportParameter("paramCharges_MP2", TOTAL_CHARGES_MP2.ToString("N")),
                        New Microsoft.Reporting.WinForms.ReportParameter("paramCharges_CA", TOTAL_CHARGES_CA.ToString("N")),
                        New Microsoft.Reporting.WinForms.ReportParameter("paramCharges_ECS", TOTAL_CHARGES_ECS.ToString("N")),
                        New Microsoft.Reporting.WinForms.ReportParameter("paramLoans_SSS", TOTAL_LOAN_SSS.ToString("N")),
                        New Microsoft.Reporting.WinForms.ReportParameter("paramLoans_PAGIBIG", TOTAL_LOAN_PAGIBIG.ToString("N")),
                        New Microsoft.Reporting.WinForms.ReportParameter("paramCharges_OTHERS", TOTAL_CHARGES_OTHERS.ToString("N"))
                    }

                    StepProgress(90)
                    Dim rds_DTR As New Microsoft.Reporting.WinForms.ReportDataSource("DataSet2", dt_NetPay)
                    ReportV_NetPay.LocalReport.DataSources.Add(rds_DTR)
                    ReportV_NetPay.LocalReport.SetParameters(paramList)
                    ReportV_NetPay.RefreshReport()

                    PlusS = Nothing
                Else
                    MsgBox("No Records Found!", MsgBoxStyle.Exclamation, "Information")
                End If
            End Using

        Catch ex As Exception
            Console.WriteLine($"{ex.ToString}{vbCrLf}{linee}{vbCrLf}{fullname}")
            MsgBox($"{ex.ToString}{vbCrLf}{linee}{vbCrLf}{fullname}")
        Finally
            EndProgress()
        End Try
    End Sub

    Public Sub LoadCommon_Print()

        RptViewer_Count.LocalReport.DataSources.Clear()

        Dim mysqll As String = ""

        Try
            Dim all_in As New reports.CommonDataTable

            Dim dt_Common As New DataTable()
            With dt_Common
                .Columns.Add("DALTON_BB")
                .Columns.Add("DALTON_HO")
                .Columns.Add("GENSANPERFECT_BB")
                .Columns.Add("GENSANPERFECT_HO")
                .Columns.Add("JRPHOTO_BB")
                .Columns.Add("JRPHOTO_HO")
                .Columns.Add("DAVAOP_BB")
                .Columns.Add("DAVAOP_HO")
                .Columns.Add("PERFECOM_BB")
                .Columns.Add("PERFECOM_HO")
                .Columns.Add("G3_BB")
                .Columns.Add("G3_HO")
                .Columns.Add("Seven11_ROX_BB")
                .Columns.Add("Seven11_ROX_HO")
                .Columns.Add("Seven11_POL_BB")
                .Columns.Add("Seven11_POL_HO")
                .Columns.Add("COMI_BB")
                .Columns.Add("COMI_HO")
                .Columns.Add("PBA_BB")
                .Columns.Add("PBA_HO")
                .Columns.Add("KTV_BB")
                .Columns.Add("KTV_HO")
                .Columns.Add("WAVE_BB")
                .Columns.Add("WAVE_HO")
                .Columns.Add("PGC")
                .Columns.Add("LEASING")
                .Columns.Add("DALTON_BR")
                .Columns.Add("GENSANPERFECT_BR")
                .Columns.Add("DAVAOP_BR")
                .Columns.Add("PERFECOM_BR")
                .Columns.Add("G3_BR")
                .Columns.Add("Seven11_BR")
                .Columns.Add("COMI_TO_FUJI_BR")
                .Columns.Add("M_DALTONP")
                .Columns.Add("M_PHOTO")
                .Columns.Add("M_DAVAOP")
                .Columns.Add("M_PERFECOM")
                .Columns.Add("D_DALTONP")
                .Columns.Add("D_PHOTO")
                .Columns.Add("D_DAVAOP")
                .Columns.Add("D_PERFECOM")
                .Columns.Add("DR_Dalton")
                .Columns.Add("DR_Photo")
                .Columns.Add("DR_House")
                .Columns.Add("ConDalton")
                .Columns.Add("ConPhoto")
                .Columns.Add("ConHouse")
                .Columns.Add("LEASINGBR")
            End With

            Dim DALTON_BB, DALTON_HO, GENSANPERFECT_BB, GENSANPERFECT_HO, JRPHOTO_BB, JRPHOTO_HO, DAVAOP_BB, DAVAOP_HO, PERFECOM_BB,
                PERFECOM_HO, G3_BB, G3_HO, Seven11_ROX_BB, Seven11_ROX_HO, Seven11_POL_BB, Seven11_POL_HO, COMI_BB, COMI_HO, PBA_BB,
                PBA_HO, KTV_BB, KTV_HO, WAVE_BB, WAVE_HO, PGC, LEASING, LEASING_BR, DALTON_BR, GENSANPERFECT_BR, DAVAOP_BR, PERFECOM_BR, G3_BR,
                Seven11_BR, COMI_TO_FUJI_BR, M_DALTONP, M_PHOTO, M_DAVAOP, M_PERFECOM, D_DALTONP, D_PHOTO, D_DAVAOP, D_PERFECOM,
                DR_Dalton, DR_Photo, DR_House, ConDalton, ConPhoto, ConHouse As Integer

            DALTON_BB = GetCount_Common("where company = 'DALTON'")
            DALTON_HO = GetCount_Common("where UPPER(HO_CATEGORY) LIKE UPPER('%Dalton%')")
            GENSANPERFECT_BB = GetCount_Common("where branch_code IN ('PRG','PRX','FINEPIX','GMA','DIG','PSP','SMD')")
            GENSANPERFECT_HO = GetCount_Common("where UPPER(HO_CATEGORY) LIKE UPPER('%Photo%')")
            JRPHOTO_BB = Nothing
            JRPHOTO_HO = Nothing
            DAVAOP_BB = GetCount_Common("where branch_code IN ('PSG','KCG','ACM','TAC')")
            DAVAOP_HO = Nothing
            PERFECOM_BB = GetCount_Common("where company = 'PERFECOM'")
            PERFECOM_HO = GetCount_Common("where company = 'HEAD OFFICE' AND UPPER(HO_CATEGORY) LIKE UPPER('%Perfecom%')")
            G3_BB = GetCount_Common("where branch_code = '3G'")
            G3_HO = Nothing
            Seven11_ROX_BB = GetCount_Common("where branch_code = '711-ROX'")
            Seven11_ROX_HO = Nothing
            Seven11_POL_BB = GetCount_Common("where branch_code = '711-POL'")
            Seven11_POL_HO = Nothing
            COMI_BB = GetCount_Common("where branch_code = 'COMI'")
            COMI_HO = Nothing
            PBA_BB = GetCount_Common("where branch_code = 'PBA'")
            PBA_HO = GetCount_Common("where UPPER(HO_CATEGORY) LIKE UPPER('%GHS%')")
            KTV_BB = GetCount_Common("where branch_code = 'KTV'")
            KTV_HO = Nothing
            WAVE_BB = GetCount_Common("where branch_code = 'WAVE'")
            WAVE_HO = Nothing
            PGC = GetCount_Common("where ho_category = 'PGC Head Office'")
            LEASING = GetCount_Common("where ho_category IN ('Leasing Admin Office', 'Construction')")
            DALTON_BR = GetDistinctCount("branch_code", "where company = 'DALTON'")
            GENSANPERFECT_BR = GetDistinctCount("branch_code", "where company = 'PHOTO'")
            DAVAOP_BR = GetDistinctCount("branch_code", "where branch_code IN ('PSG','KCG','ACM','TAC')")
            PERFECOM_BR = GetDistinctCount("branch_code", "where company = 'PERFECOM'")
            G3_BR = GetDistinctCount("branch_code", "where branch_code = '3G'")
            Seven11_BR = GetDistinctCount("branch_code", "where branch_code IN ('711-ROX','711-POL')")
            COMI_TO_FUJI_BR = GetDistinctCount("branch_code", "where branch_code IN ('COMI','PBA','KTV','WAVE')")
            M_DALTONP = GetModify_Reports("M_DALTONP")
            M_PHOTO = GetModify_Reports("M_PHOTO")
            M_DAVAOP = GetModify_Reports("M_DAVAOP")
            M_PERFECOM = GetModify_Reports("M_PERFECOM")
            D_DALTONP = GetModify_Reports("D_DALTONP")
            D_PHOTO = GetModify_Reports("D_PHOTO")
            D_DAVAOP = GetModify_Reports("D_DAVAOP")
            D_PERFECOM = GetModify_Reports("D_PERFECOM")
            DR_Dalton = GetModify_Reports("DR_Dalton")
            DR_Photo = GetModify_Reports("DR_Photo")
            DR_House = GetCount_Common("where ho_category = 'Construction'")
            ConDalton = GetModify_Reports("ConDalton")
            ConPhoto = GetModify_Reports("ConPhoto")
            ConHouse = GetModify_Reports("ConHouse")
            LEASING_BR = GetCount_Common("where ho_category = 'Leasing Admin Office'")

            dt_Common.Rows.Add(DALTON_BB, DALTON_HO, GENSANPERFECT_BB, GENSANPERFECT_HO, JRPHOTO_BB, JRPHOTO_HO, DAVAOP_BB, DAVAOP_HO, PERFECOM_BB,
                               PERFECOM_HO, G3_BB, G3_HO, Seven11_ROX_BB, Seven11_ROX_HO, Seven11_POL_BB, Seven11_POL_HO, COMI_BB, COMI_HO, PBA_BB,
                               PBA_HO, KTV_BB, KTV_HO, WAVE_BB, WAVE_HO, PGC, LEASING, DALTON_BR, GENSANPERFECT_BR, DAVAOP_BR, PERFECOM_BR,
                               G3_BR, Seven11_BR, COMI_TO_FUJI_BR, M_DALTONP, M_PHOTO, M_DAVAOP, M_PERFECOM, D_DALTONP, D_PHOTO, D_DAVAOP, D_PERFECOM,
                               DR_Dalton, DR_Photo, DR_House, ConDalton, ConPhoto, ConHouse, LEASING_BR)

            Dim rds_DTR As New Microsoft.Reporting.WinForms.ReportDataSource("DataSet1", dt_Common)
            RptViewer_Count.LocalReport.DataSources.Add(rds_DTR)
            RptViewer_Count.RefreshReport()

        Catch ex As Exception
            MessageBox.Show(ex.Message, Application.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try

    End Sub

    Public Sub SavePercentage_Common()

        Dim DALTON_BB, DALTON_HO, GENSANPERFECT_BB, GENSANPERFECT_HO, JRPHOTO_BB, JRPHOTO_HO, DAVAOP_BB, DAVAOP_HO, PERFECOM_BB,
            PERFECOM_HO, G3_BB, G3_HO, Seven11_ROX_BB, Seven11_ROX_HO, Seven11_POL_BB, Seven11_POL_HO, COMI_BB, COMI_HO, PBA_BB,
            PBA_HO, KTV_BB, KTV_HO, WAVE_BB, WAVE_HO, PGC, LEASING, LEASING_BR, DALTON_BR, GENSANPERFECT_BR, DAVAOP_BR, PERFECOM_BR, G3_BR,
            Seven11_BR, COMI_TO_FUJI_BR, L_DALTON, L_PG711, DR_Dalton, DR_Photo, DR_House, ConDalton, ConPhoto, LEASING_P As Integer

        Dim M_DALTONP, M_PHOTO, M_DAVAOP, M_PERFECOM, D_DALTONP, D_PHOTO, D_DAVAOP, D_PERFECOM As Double

        DALTON_BB = GetCount_Common("where company = 'DALTON'")
        DALTON_HO = GetCount_Common("where UPPER(HO_CATEGORY) LIKE UPPER('%Dalton%')")
        GENSANPERFECT_BB = GetCount_Common("where branch_code IN ('PRG','PRX','FINEPIX','GMA','DIG','PSP','SMD')")
        GENSANPERFECT_HO = GetCount_Common("where UPPER(HO_CATEGORY) LIKE UPPER('%Photo%')")
        JRPHOTO_BB = Nothing
        JRPHOTO_HO = Nothing
        DAVAOP_BB = GetCount_Common("where branch_code IN ('PSG','KCG','ACM','TAC')")
        DAVAOP_HO = Nothing
        PERFECOM_BB = GetCount_Common("where company = 'PERFECOM'")
        PERFECOM_HO = GetCount_Common("where company = 'HEAD OFFICE' AND UPPER(HO_CATEGORY) LIKE UPPER('%Perfecom%')")
        G3_BB = GetCount_Common("where branch_code = '3G'")
        G3_HO = Nothing
        Seven11_ROX_BB = GetCount_Common("where branch_code = '711-ROX'")
        Seven11_ROX_HO = Nothing
        Seven11_POL_BB = GetCount_Common("where branch_code = '711-POL'")
        Seven11_POL_HO = Nothing
        COMI_BB = GetCount_Common("where branch_code = 'COMI'")
        COMI_HO = Nothing
        PBA_BB = GetCount_Common("where branch_code = 'PBA'")
        PBA_HO = GetCount_Common("where UPPER(HO_CATEGORY) LIKE UPPER('%GHS%')")
        KTV_BB = GetCount_Common("where branch_code = 'KTV'")
        KTV_HO = Nothing
        WAVE_BB = GetCount_Common("where branch_code = 'WAVE'")
        WAVE_HO = Nothing
        PGC = GetCount_Common("where ho_category = 'PGC Head Office'")
        LEASING = GetCount_Common("where ho_category IN ('Leasing Admin Office','Construction')")
        DALTON_BR = GetDistinctCount("branch_code", "where company = 'DALTON'")
        GENSANPERFECT_BR = GetDistinctCount("branch_code", "where company = 'PHOTO'")
        DAVAOP_BR = GetDistinctCount("branch_code", "where branch_code IN ('PSG','KCG','ACM','TAC')")
        PERFECOM_BR = GetDistinctCount("branch_code", "where company = 'PERFECOM'")
        G3_BR = GetDistinctCount("branch_code", "where branch_code = '3G'")
        Seven11_BR = GetDistinctCount("branch_code", "where branch_code IN ('711-ROX','711-POL')")
        COMI_TO_FUJI_BR = GetDistinctCount("branch_code", "where branch_code IN ('COMI','PBA','KTV','WAVE')")

        LEASING_BR = GetCount_Common("where ho_category = 'Leasing Admin Office'")
        LEASING_P = GetModify_Reports("LEASINGP") / 100

        Dim DALTON_EMP = DALTON_BB + DALTON_HO
        Dim GENSANP_EMP = GENSANPERFECT_BB + GENSANPERFECT_HO
        Dim PHOTO_EMP = JRPHOTO_BB + JRPHOTO_HO
        Dim DAVAOP_EMP = DAVAOP_BB + DAVAOP_HO
        Dim PERFECOM_EMP = PERFECOM_BB + PERFECOM_HO
        Dim G3_EMP = G3_BB + G3_HO
        Dim SEVENROX_EMP = Seven11_ROX_BB + Seven11_ROX_HO
        Dim SEVENPOL_EMP = Seven11_POL_BB + Seven11_POL_HO
        Dim COMI_EMP = COMI_BB + COMI_HO
        Dim PBA_EMP = PBA_BB + PBA_HO
        Dim KTV_EMP = KTV_BB + KTV_HO
        Dim WAVE_EMP = WAVE_BB + WAVE_HO

        Dim TOTAL_EE = DALTON_EMP + GENSANP_EMP + PHOTO_EMP + DAVAOP_EMP + PERFECOM_EMP + G3_EMP +
                    SEVENROX_EMP + SEVENPOL_EMP + COMI_EMP + PBA_EMP + KTV_EMP + WAVE_EMP

        Dim TOTAL_BB = DALTON_BR + GENSANPERFECT_BR + DAVAOP_BR + PERFECOM_BR + G3_BR + Seven11_BR +
                    COMI_TO_FUJI_BR + LEASING_BR

        '============================ EMPLOYEE PERCENTAGE ==========================
        Dim DALTON_EMP_P As String = DALTON_EMP / TOTAL_EE
        Dim GENSAN_PHOTO_EMP_P As String = (GENSANP_EMP + PHOTO_EMP) / TOTAL_EE
        Dim DAVAOP_EMP_P As String = DAVAOP_EMP / TOTAL_EE
        Dim PERFECOM_EMP_P As String = PERFECOM_EMP / TOTAL_EE
        Dim G3_EMP_P As String = G3_EMP / TOTAL_EE
        Dim SEVEN11_EMP_P As String = (SEVENROX_EMP + SEVENPOL_EMP) / TOTAL_EE
        Dim COMI_TO_FUJI_EMP_P As String = (COMI_EMP + PBA_EMP + KTV_EMP + WAVE_EMP) / TOTAL_EE

        '============================ BRANCH PERCENTAGE ==========================
        Dim DALTON_BR_P As String = DALTON_BR / TOTAL_BB
        Dim GENSAN_BR_P As String = GENSANPERFECT_BR / TOTAL_BB
        Dim DAVAOP_BR_P As String = DAVAOP_BR / TOTAL_BB
        Dim PERFECOM_BR_P As String = PERFECOM_BR / TOTAL_BB
        Dim G3_BR_P As String = G3_BR / TOTAL_BB
        Dim Seven11_BR_P As String = Seven11_BR / TOTAL_BB
        Dim COMI_TO_FUJI_BR_P As String = COMI_TO_FUJI_BR / TOTAL_BB
        Dim LEASING_BR_P As String = LEASING_BR / TOTAL_BB

        '============================ MARKETING PERCENTAGE ==========================
        M_DALTONP = GetModify_Reports("M_DALTONP") / 100
        M_PHOTO = GetModify_Reports("M_PHOTO") / 100
        M_DAVAOP = GetModify_Reports("M_DAVAOP") / 100
        M_PERFECOM = GetModify_Reports("M_PERFECOM") / 100

        '============================ DYU PERCENTAGE ==========================
        D_DALTONP = GetModify_Reports("D_DALTONP") / 100
        D_PHOTO = GetModify_Reports("D_PHOTO") / 100
        D_DAVAOP = GetModify_Reports("D_DAVAOP") / 100
        D_PERFECOM = GetModify_Reports("D_PERFECOM") / 100

        '============================ LYU PERCENTAGE ==========================
        L_DALTON = GetModify_Reports("L_DALTON") / 100
        L_PG711 = GetModify_Reports("L_PG711") / 100

        '============================ PHOTO_PERFECT PERCENTAGE ==========================
        Dim sum_3 As Integer = GENSANPERFECT_BR + DAVAOP_BR + PERFECOM_BR

        Dim GENSAN_PHOTO_PERFECT_P As String = GENSANPERFECT_BR / sum_3
        Dim DAVAOP_PHOTO_PERFECT_P As String = DAVAOP_BR / sum_3
        Dim PERFECOM_PHOTO_PERFECT_P As String = PERFECOM_BR / sum_3

        '============================ PHOTO_GHS_3G PERCENTAGE ==========================
        Dim sum_4 As Integer = GENSANPERFECT_BR + DAVAOP_BR + G3_BR + COMI_TO_FUJI_BR

        Dim GENSAN_PHOTO_GHS_3G_P As String = GENSANPERFECT_BR / sum_4
        Dim DAVAOP_PHOTO_GHS_3GT_P As String = DAVAOP_BR / sum_4
        Dim G3_PHOTO_GHS_3G_P As String = G3_BR / sum_4
        Dim COMI_TO_FUJI_PHOTO_GHS_3G_P As String = COMI_TO_FUJI_BR / sum_4

        '============================ PERFECOM_LEASING_711 PERCENTAGE ==========================
        Dim sum_5 As Integer = PERFECOM_BR + Seven11_BR + LEASING_BR

        Dim PERFECOM_PL7_P As String = PERFECOM_BR / sum_5
        Dim SEVEN11_PL7_P As String = Seven11_BR / sum_5
        Dim LEASING_PL7_P As String = LEASING_BR / sum_5

        '============================ DRIVER PERCENTAGE ========================== 
        DR_Dalton = GetModify_Reports("DR_Dalton")
        DR_Photo = GetModify_Reports("DR_Photo")
        DR_House = GetModify_Reports("DR_House")

        Dim sum_driver As Integer = DR_Dalton + DR_Photo + DR_House

        Dim DR_Dalton_P As String = DR_Dalton / sum_driver
        Dim DR_Photo_P As String = DR_Photo / sum_driver
        Dim DR_House_P As String = DR_House / sum_driver

        '============================ CONSTRUCTION PERCENTAGE ==========================  
        ConDalton = GetModify_Reports("ConDalton")
        ConPhoto = GetModify_Reports("ConPhoto")

        Dim ConDalton_P As String = ConDalton / sum_driver
        Dim ConPhoto_P As String = ConPhoto / sum_driver

        Dim DTR_DATON_P As String = GetModify_Reports("DTR_Dalton") / 100
        Dim DTR_PHOTO_P As String = GetModify_Reports("DTR_Photo") / 100

        Replacing("PAYROLL_PERCENTAGEE")

        Save_PERCENTAGE(DALTON_EMP_P, GENSAN_PHOTO_EMP_P, DAVAOP_EMP_P, PERFECOM_EMP_P, G3_EMP_P, SEVEN11_EMP_P, COMI_TO_FUJI_EMP_P, 0, 0, "EMPLOYEE")
        Save_PERCENTAGE(DALTON_BR_P, GENSAN_BR_P, DAVAOP_BR_P, PERFECOM_BR_P, G3_BR_P, Seven11_BR_P, COMI_TO_FUJI_BR_P, 0, LEASING_BR_P, "BRANCH")
        Save_PERCENTAGE(M_DALTONP, M_PHOTO, M_DAVAOP, M_PERFECOM, 0, 0, 0, 0, 0, "MARKETING")
        Save_PERCENTAGE(0, GENSAN_PHOTO_PERFECT_P, DAVAOP_PHOTO_PERFECT_P, PERFECOM_PHOTO_PERFECT_P, 0, 0, 0, 0, 0, "PHOTO/PERFECOM")
        Save_PERCENTAGE(0, GENSAN_PHOTO_GHS_3G_P, DAVAOP_PHOTO_GHS_3GT_P, 0, G3_PHOTO_GHS_3G_P, 0, COMI_TO_FUJI_PHOTO_GHS_3G_P, 0, 0, "PHOTO/GHS/3G")
        Save_PERCENTAGE(0, 0, 0, PERFECOM_PL7_P, 0, SEVEN11_PL7_P, 0, 0, LEASING_PL7_P, "PERFECOM/LEASING/7ELEVEN")
        Save_PERCENTAGE(D_DALTONP, D_PHOTO, D_DAVAOP, D_PERFECOM, 0, 0, 0, 0, 0, "DYU")
        Save_PERCENTAGE(L_DALTON, 0, 0, 0, 0, L_PG711, 0, 0, 0, "LYU")
        Save_PERCENTAGE(DR_Dalton_P, DR_Photo_P, 0, 0, 0, 0, 0, DR_House_P, 0, "DRIVER")
        Save_PERCENTAGE(ConDalton_P, ConPhoto_P, 0, 0, 0, 0, 0, 0, 0, "CONSTRUCTION")
        Save_PERCENTAGE(DTR_DATON_P, DTR_PHOTO_P, 0, 0, 0, 0, 0, 0, 0, "DTR")
        Save_PERCENTAGE(0, 0, 0, 0, 0, 0, 0, 0, LEASING_P, "LEASING")

    End Sub

    Public Sub LoadCommonNETPAY_Print()
        RptViewer_Common.LocalReport.DataSources.Clear()

        Try

            Dim dt_CommonDis As New DataTable()
            With dt_CommonDis
                .Columns.Add("FULLNAME")
                .Columns.Add("COMMON_CATEGORY")
                .Columns.Add("NETPAY")
                .Columns.Add("DALTON")
                .Columns.Add("PHOTO")
                .Columns.Add("DAVAOP")
                .Columns.Add("PERFECOM")
                .Columns.Add("G3")
                .Columns.Add("Seven11")
                .Columns.Add("COMI_TO_FUJI")
                .Columns.Add("HOUSEHOLD")
                .Columns.Add("LEASING")
                .Columns.Add("PAYDATE")
                .Columns.Add("REPORT_CATEGORY")
            End With

            Dim mysqll As String = $"Select A.*, B.*, C.*, 
                                        LASTNAME || ', ' || FIRSTNAME || 
                                        CASE
                                            WHEN MIDDLENAME IS NOT NULL AND MIDDLENAME <> '' THEN ' ' || LEFT(MIDDLENAME, 1) || '.' 
                                            ELSE ''
                                        END || 
                                        CASE 
                                            WHEN SUFFIX IS NOT NULL AND SUFFIX <> '' THEN ' ' || SUFFIX
                                            ELSE ''
                                        END AS FULLNAME
                                        From TBL_EMPLOYEE A 
                                        INNER JOIN PAYROLL_PERCENTAGEE B ON B.CATEGORY = A.COMMON_CATEGORY
                                        INNER JOIN PAYROLL_PAYOUT C ON A.BIOMETRICID = C.BIOMETRIC_ID
                                        where HO_CATEGORY = 'PGC Head Office' AND PAYDATE = '{PaydateCom_Combo.Text}' ORDER BY FULLNAME ASC"

            Using ds As DataSet = LoadSQL(mysqll, "TBL_EMPLOYEE")
                If ds.Tables(0).Rows.Count > 0 Then
                    For Each dr In ds.Tables(0).Rows
                        With dr

                            Dim PAYROLL As DateTime = PaydateCom_Combo.Text

                            '============================= NAME AND ATTENDANCE ============================  
                            Dim namee As String = .Item("FULLNAME")
                            Dim CATEGORY As String = .Item("CATEGORY")
                            Dim TOTALS As Decimal = 0
                            Dim DALTON As String = .Item("DALTON")
                            Dim PHOTO As String = .Item("PHOTO")
                            Dim DAVAOP As String = .Item("DAVAOP")
                            Dim PERFECOM As String = .Item("PERFECOM")
                            Dim G3 As String = .Item("G3")
                            Dim Seven11 As String = .Item("Seven11")
                            Dim COMI_TO_FUJI As String = .Item("COMI_TO_FUJI")
                            Dim HOUSEHOLD As String = .Item("HOUSEHOLD")
                            Dim LEASING As String = .Item("LEASING")

                            If .ITEM("BIOMETRICID") = "2788" Then ' MADERA
                                HOUSEHOLD = 50 / 100
                                DALTON = (50 * DALTON) / 100
                                PHOTO = (50 * PHOTO) / 100
                                DAVAOP = (50 * DAVAOP) / 100
                                PERFECOM = (50 * PERFECOM) / 100
                                G3 = (50 * G3) / 100
                                Seven11 = (50 * Seven11) / 100
                                COMI_TO_FUJI = (50 * COMI_TO_FUJI) / 100
                                LEASING = (50 * LEASING) / 100
                            End If

                            If CommonCat_Combo.SelectedIndex = 0 Then
                                TOTALS = .Item("GROSS_AMOUNT")
                            ElseIf CommonCat_Combo.SelectedIndex = 1 Then
                                TOTALS = .Item("NET_PAY")
                            ElseIf CommonCat_Combo.SelectedIndex = 2 Then
                                TOTALS = .Item("TOTAL_DEDUCTION")
                            ElseIf CommonCat_Combo.SelectedIndex = 3 Then
                                TOTALS = GetData_Decimal("AMOUNT", $"RECORDED_ALLOW_DEDUC WHERE BIO_NO ='{ .ITEM("BIO_NO")}' AND CATEGORY='13th Month Pay' AND PAYDATE='{PAYROLL.ToShortDateString}'")
                            End If

                            dt_CommonDis.Rows.Add(namee, CATEGORY, TOTALS.ToString("n"), DALTON, PHOTO, DAVAOP,
                                           PERFECOM, G3, Seven11, COMI_TO_FUJI, HOUSEHOLD, LEASING, Format(PAYROLL, "MMMM dd, yyyy").ToUpper(), CommonCat_Combo.Text)

                        End With
                    Next
                End If
            End Using

            Dim rds_common As New Microsoft.Reporting.WinForms.ReportDataSource("DataSet1", dt_CommonDis)

            Dim dt_ComLeasingDis As New DataTable()
            With dt_ComLeasingDis
                .Columns.Add("FULLNAME_L")
                .Columns.Add("COMMON_CATEGORY_L")
                .Columns.Add("NETPAY_L")
                .Columns.Add("DALTON_L")
                .Columns.Add("PHOTO_L")
                .Columns.Add("DAVAOP_L")
                .Columns.Add("PERFECOM_L")
                .Columns.Add("G3_L")
                .Columns.Add("Seven11_L")
                .Columns.Add("COMI_TO_FUJI_L")
                .Columns.Add("HOUSEHOLD_L")
                .Columns.Add("LEASING_L")
            End With

            Dim mysql As String = $"Select A.*, B.*, C.*, 
                                        LASTNAME || ', ' || FIRSTNAME || 
                                        CASE
                                            WHEN MIDDLENAME IS NOT NULL AND MIDDLENAME <> '' THEN ' ' || LEFT(MIDDLENAME, 1) || '.' 
                                            ELSE ''
                                        END || 
                                        CASE 
                                            WHEN SUFFIX IS NOT NULL AND SUFFIX <> '' THEN ' ' || SUFFIX
                                            ELSE ''
                                        END AS FULLNAME
                                        From TBL_EMPLOYEE A 
                                        LEFT JOIN PAYROLL_PERCENTAGEE B ON B.CATEGORY = A.COMMON_CATEGORY
                                        INNER JOIN PAYROLL_PAYOUT C ON A.BIOMETRICID = C.BIOMETRIC_ID
                                        where HO_CATEGORY IN ('Construction', 'Leasing Admin Office') AND PAYDATE = '{PaydateCom_Combo.Text}' ORDER BY FULLNAME ASC"

            Using dss As DataSet = LoadSQL(mysql, "TBL_EMPLOYEE")
                If dss.Tables(0).Rows.Count > 0 Then
                    For Each drR In dss.Tables(0).Rows
                        With drR
                            Try

                                Dim dateStarted As DateTime = PaydateCom_Combo.Text

                                '============================= NAME AND ATTENDANCE ============================  
                                Dim namee As String = .Item("FULLNAME")
                                Dim CATEGORY As String = IIf(IsDBNull(.Item("CATEGORY")), Nothing, .Item("CATEGORY"))
                                Dim TOTALS As Decimal = 0
                                Dim DALTON As Double = IIf(IsDBNull(.Item("DALTON")), 0, .Item("DALTON"))
                                Dim PHOTO As Double = IIf(IsDBNull(.Item("PHOTO")), 0, .Item("PHOTO"))
                                Dim DAVAOP As Double = IIf(IsDBNull(.Item("DAVAOP")), 0, .Item("DAVAOP"))
                                Dim PERFECOM As Double = IIf(IsDBNull(.Item("PERFECOM")), 0, .Item("PERFECOM"))
                                Dim G3 As Double = IIf(IsDBNull(.Item("G3")), 0, .Item("G3"))
                                Dim Seven11 As Double = IIf(IsDBNull(.Item("Seven11")), 0, .Item("Seven11"))
                                Dim COMI_TO_FUJI As Double = IIf(IsDBNull(.Item("COMI_TO_FUJI")), 0, .Item("COMI_TO_FUJI"))
                                Dim HOUSEHOLD As Double = IIf(IsDBNull(.Item("HOUSEHOLD")), 0, .Item("HOUSEHOLD"))
                                Dim LEASING As Double = IIf(IsDBNull(.Item("LEASING")), 0, .Item("LEASING"))

                                If CommonCat_Combo.SelectedIndex = 0 Then
                                    TOTALS = .Item("GROSS_AMOUNT")
                                ElseIf CommonCat_Combo.SelectedIndex = 1 Then
                                    TOTALS = .Item("NET_PAY")
                                ElseIf CommonCat_Combo.SelectedIndex = 2 Then
                                    TOTALS = .Item("TOTAL_DEDUCTION")
                                ElseIf CommonCat_Combo.SelectedIndex = 3 Then
                                    TOTALS = GetData_Decimal("AMOUNT", $"RECORDED_ALLOW_DEDUC WHERE BIO_NO ='{ .ITEM("BIO_NO")}' AND CATEGORY='13th Month Pay' AND PAYDATE='{dateStarted.ToShortDateString}'")
                                End If

                                dt_ComLeasingDis.Rows.Add(namee, CATEGORY, TOTALS.ToString("n"), DALTON, PHOTO, DAVAOP,
                                                   PERFECOM, G3, Seven11, COMI_TO_FUJI, HOUSEHOLD, LEASING)
                            Catch ex As Exception
                                Console.WriteLine(ex.ToString)
                            End Try

                        End With
                    Next
                End If
            End Using

            Dim rds_leasing As New Microsoft.Reporting.WinForms.ReportDataSource("DataSet2", dt_ComLeasingDis)
            RptViewer_Common.LocalReport.DataSources.Add(rds_common)
            RptViewer_Common.LocalReport.DataSources.Add(rds_leasing)
            RptViewer_Common.RefreshReport()

        Catch ex As Exception
            MessageBox.Show(ex.Message, Application.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try

    End Sub

    Public Sub LoadSummary_Print()
        If SumPaydate_Combo.SelectedIndex < 0 OrElse String.IsNullOrWhiteSpace(SumPaydate_Combo.Text) Then Exit Sub

        RptViewer_Summary.LocalReport.DataSources.Clear()
        StartProgress(100, 10)

        Try
            Dim PAYDATEE As String = SumPaydate_Combo.Text

            BeginSummaryBatch(PAYDATEE)
            StepProgress(45)

            Dim Photo_GensanJR As New Microsoft.Reporting.WinForms.ReportDataSource("Photo_GensanJR", LoadDataTable_GensanJR(PAYDATEE))
            Dim Photo_Davao As New Microsoft.Reporting.WinForms.ReportDataSource("Photo_Davao", LoadDataTable_DavaoPerfect(PAYDATEE))
            Dim Dalton As New Microsoft.Reporting.WinForms.ReportDataSource("Dalton", LoadDataTable_Dalton(PAYDATEE))
            Dim Perfecom As New Microsoft.Reporting.WinForms.ReportDataSource("Perfecom", LoadDataTable_Perfecom(PAYDATEE))
            Dim PG_UY As New Microsoft.Reporting.WinForms.ReportDataSource("PG_UY", LoadDataTable_PG_UY(PAYDATEE))
            Dim Household As New Microsoft.Reporting.WinForms.ReportDataSource("Household", LoadDataTable_Household(PAYDATEE))
            Dim PG_Realty As New Microsoft.Reporting.WinForms.ReportDataSource("PG_Realty", LoadDataTable_Realty(PAYDATEE))
            StepProgress(75)

            Dim paramList As New List(Of Microsoft.Reporting.WinForms.ReportParameter) From {
                New Microsoft.Reporting.WinForms.ReportParameter("paramPhotoG", Get_PGC("PHOTO", PAYDATEE).ToString("N")),
                New Microsoft.Reporting.WinForms.ReportParameter("paramPhotoD", Get_PGC("DAVAOP", PAYDATEE).ToString("N")),
                New Microsoft.Reporting.WinForms.ReportParameter("paramDalton", Get_PGC("DALTON", PAYDATEE).ToString("N")),
                New Microsoft.Reporting.WinForms.ReportParameter("paramPerfecom", Get_PGC("PERFECOM", PAYDATEE).ToString("N")),
                New Microsoft.Reporting.WinForms.ReportParameter("paramPGUY", Get_PGC("COMI_TO_FUJI", PAYDATEE).ToString("N"))
            }
            StepProgress(90)

            RptViewer_Summary.LocalReport.DataSources.Add(Photo_GensanJR)
            RptViewer_Summary.LocalReport.DataSources.Add(Photo_Davao)
            RptViewer_Summary.LocalReport.DataSources.Add(Dalton)
            RptViewer_Summary.LocalReport.DataSources.Add(Perfecom)
            RptViewer_Summary.LocalReport.DataSources.Add(PG_UY)
            RptViewer_Summary.LocalReport.DataSources.Add(Household)
            RptViewer_Summary.LocalReport.DataSources.Add(PG_Realty)
            RptViewer_Summary.LocalReport.SetParameters(paramList)
            RptViewer_Summary.RefreshReport()

        Catch ex As Exception
            MessageBox.Show(ex.Message, Application.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Error)
        Finally
            EndSummaryBatch()
            EndProgress()
        End Try
    End Sub

    Public Sub LoadRemittance()

        Rpt_Distribution.LocalReport.DataSources.Clear()
        Dim PAYDATE As DateTime = Rem_Paydate_Combo.Text

        Try

            Dim FORMNAME As String = ""
            Dim str As String = ""
            Dim report As String = "WindowsApp1.rpt_Remittance.rdlc"
            Dim DATASOURCE As Microsoft.Reporting.WinForms.ReportDataSource = Nothing

            If RemCompany_Combo.SelectedIndex = 0 Then
                str = $"AND HO_CATEGORY LIKE '%Photo%'"
            ElseIf RemCompany_Combo.SelectedIndex = 1 Then
                str = $"AND PHOTO_CATEGORY = 'GENSAN PERFECT'"
            ElseIf RemCompany_Combo.SelectedIndex = 2 Then
                str = $"AND PHOTO_CATEGORY = 'DAVAO PERFECT'"
            ElseIf RemCompany_Combo.SelectedIndex = 3 Then
                str = $"AND PHOTO_CATEGORY = 'JR PHOTO' "
            ElseIf RemCompany_Combo.SelectedIndex = 4 Then
                str = $"AND (COMPANY = 'DALTON' OR HO_CATEGORY LIKE '%Dalton%')"
            ElseIf RemCompany_Combo.SelectedIndex = 5 Then
                str = $"AND (COMPANY = 'PERFECOM' OR HO_CATEGORY LIKE '%Perfecom%')"
            ElseIf RemCompany_Combo.SelectedIndex = 6 Then
                str = $"AND (COMPANY = 'P&G UY' OR HO_CATEGORY LIKE '%GHS%')"
            ElseIf RemCompany_Combo.SelectedIndex = 7 Then
                str = $"AND HO_CATEGORY IN ('Leasing Admin Office','Construction')"
            ElseIf RemCompany_Combo.SelectedIndex = 8 Then
                str = $"AND HO_CATEGORY = 'PGC Head Office'"
            ElseIf RemCompany_Combo.SelectedIndex = 9 Then
                str = ""
                report = "WindowsApp1.rpt_RemittanceALL.rdlc"
            End If

            If RemCat_Combo.SelectedIndex = 0 Then

                DATASOURCE = New Microsoft.Reporting.WinForms.ReportDataSource("DataSet1", Load_Remittance_SSS(Rem_Paydate_Combo.Text, str))
                FORMNAME = $"SSS Remittance for {RemCompany_Combo.Text} - {PAYDATE.ToString("MMMM dd, yyyy")}"

            ElseIf RemCat_Combo.SelectedIndex = 1 Then

                DATASOURCE = New Microsoft.Reporting.WinForms.ReportDataSource("DataSet1", Load_Remittance_Pagibig(Rem_Paydate_Combo.Text, str))
                FORMNAME = $"Pagibig Remittance {RemCompany_Combo.Text} - {PAYDATE.ToString("MMMM dd, yyyy")}"

            ElseIf RemCat_Combo.SelectedIndex = 2 Then

                DATASOURCE = New Microsoft.Reporting.WinForms.ReportDataSource("DataSet1", Load_Remittance_PhilHealth(Rem_Paydate_Combo.Text, str))
                FORMNAME = $"PhilHealth Remittance {RemCompany_Combo.Text} - {PAYDATE.ToString("MMMM dd, yyyy")}"

            End If

            Dim paramList As New List(Of Microsoft.Reporting.WinForms.ReportParameter) From {
                        New Microsoft.Reporting.WinForms.ReportParameter("paramFormName", FORMNAME)
                        }

            Rpt_Distribution.LocalReport.ReportEmbeddedResource = report
            Rpt_Distribution.LocalReport.DataSources.Add(DATASOURCE)
            Rpt_Distribution.LocalReport.SetParameters(paramList)
            Rpt_Distribution.RefreshReport()

        Catch ex As Exception
            MessageBox.Show(ex.Message, Application.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try

    End Sub

    Public Sub LoadLoans()

        Rpt_Loans.LocalReport.DataSources.Clear()
        Dim PAYDATE As DateTime = LoanPaydate_Combo.Text

        Try

            Dim FORMNAME As String = ""
            Dim str As String = ""
            Dim report As String = "WindowsApp1.rpt_Loans.rdlc"
            Dim DATASOURCE As Microsoft.Reporting.WinForms.ReportDataSource = Nothing

            If LoanCompany_Combo.SelectedIndex = 0 Then
                str = $"AND HO_CATEGORY LIKE '%Photo%'"
            ElseIf LoanCompany_Combo.SelectedIndex = 1 Then
                str = $"AND PHOTO_CATEGORY = 'GENSAN PERFECT'"
            ElseIf LoanCompany_Combo.SelectedIndex = 2 Then
                str = $"AND PHOTO_CATEGORY = 'DAVAO PERFECT'"
            ElseIf LoanCompany_Combo.SelectedIndex = 3 Then
                str = $"AND PHOTO_CATEGORY = 'JR PHOTO' "
            ElseIf LoanCompany_Combo.SelectedIndex = 4 Then
                str = $"AND (COMPANY = 'DALTON' OR HO_CATEGORY LIKE '%Dalton%')"
            ElseIf LoanCompany_Combo.SelectedIndex = 5 Then
                str = $"AND (COMPANY = 'PERFECOM' OR HO_CATEGORY LIKE '%Perfecom%')"
            ElseIf LoanCompany_Combo.SelectedIndex = 6 Then
                str = $"AND (COMPANY = 'P&G UY' OR HO_CATEGORY LIKE '%GHS%')"
            ElseIf LoanCompany_Combo.SelectedIndex = 7 Then
                str = $"AND HO_CATEGORY IN ('Leasing Admin Office','Construction')"
            ElseIf LoanCompany_Combo.SelectedIndex = 8 Then
                str = $"AND HO_CATEGORY = 'PGC Head Office'"
            Else
                str = ""
                report = "WindowsApp1.rpt_LoansALL.rdlc"
            End If

            If LoanCat_Combo.SelectedIndex = 0 Then

                DATASOURCE = New Microsoft.Reporting.WinForms.ReportDataSource("DataSet1", Load_Loan_Report(LoanPaydate_Combo.Text, str, LoanCat_Combo.Text))
                FORMNAME = $"SSS Loan for {LoanCompany_Combo.Text} - {PAYDATE.ToString("MMMM dd, yyyy")}"

            ElseIf LoanCat_Combo.SelectedIndex = 1 Then

                DATASOURCE = New Microsoft.Reporting.WinForms.ReportDataSource("DataSet1", Load_Loan_Report(LoanPaydate_Combo.Text, str, LoanCat_Combo.Text))
                FORMNAME = $"Pagibig Loan {LoanCompany_Combo.Text} - {PAYDATE.ToString("MMMM dd, yyyy")}"

            End If

            Dim paramList As New List(Of Microsoft.Reporting.WinForms.ReportParameter) From {
                        New Microsoft.Reporting.WinForms.ReportParameter("paramFormName", FORMNAME)
                        }

            Rpt_Loans.LocalReport.ReportEmbeddedResource = report
            Rpt_Loans.LocalReport.DataSources.Add(DATASOURCE)
            Rpt_Loans.LocalReport.SetParameters(paramList)
            Rpt_Loans.RefreshReport()

        Catch ex As Exception
            MessageBox.Show(ex.Message, Application.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try

    End Sub

    Public Sub LoadCostDistribution()
        Rpt_CostContrib.LocalReport.DataSources.Clear()
        Dim linee As String = Nothing
        StartProgress(100, 10)

        Try
            Dim PAYROLL As DateTime = CDate(CostPaydate_Combo.Text)
            Dim payDateIso As String = PAYROLL.ToString("yyyy-MM-dd")
            Dim FORMNAME As String = If(PAYROLL.Day = 15, "1ST PERIOD", "2nd PERIOD")
            FORMNAME = $"{(PAYROLL.ToString("MMMM dd, yyyy")).ToUpper} - {FORMNAME}"

            Dim dt_Cost As New DataTable()
            With dt_Cost
                .Columns.Add("COMPANY")
                .Columns.Add("BRANCH")
                .Columns.Add("NAME")
                .Columns.Add("AMOUNT")
                .Columns.Add("CATEGORY")
            End With

            Dim branchLookup As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)
            Using dsBranch As DataSet = LoadSQL("SELECT BRANCHCODE, BRANCHNAME FROM PAYROLL_CITY_BRANCH", "PAYROLL_CITY_BRANCH")
                If dsBranch IsNot Nothing AndAlso dsBranch.Tables.Count > 0 Then
                    For Each bRow As DataRow In dsBranch.Tables(0).Rows
                        Dim bCode As String = If(IsDBNull(bRow("BRANCHCODE")), "", bRow("BRANCHCODE").ToString().Trim())
                        Dim bName As String = If(IsDBNull(bRow("BRANCHNAME")), "", bRow("BRANCHNAME").ToString().Trim())
                        If bCode <> "" AndAlso Not branchLookup.ContainsKey(bCode) Then
                            branchLookup.Add(bCode, bName)
                        End If
                    Next
                End If
            End Using

            StepProgress(25)

            '=== 1. RECORDED_ALLOW_DEDUC: Direktang INNER JOIN sa PAYDATE (iwas full scan ng TBL_EMPLOYEE) ===
            Dim mysql As String = $"SELECT 
                        CASE WHEN A.BRANCHCODE IS NULL OR A.BRANCHCODE = '' THEN '' ELSE A.BRANCHCODE END AS BRANCH_CODE,
                        CASE WHEN A.HO_CATEGORY IS NULL OR A.HO_CATEGORY = '' THEN '' ELSE A.HO_CATEGORY END AS HO_CATEGORY,  
                        CASE WHEN C.CATEGORY LIKE 'MP2%' THEN 'MP2' ELSE C.CATEGORY END AS CATEGORY, 
                        C.TRANSAC_NAME,  
                        A.COMPANY, 
                        SUM(C.AMOUNT) AS TOTS 
                    FROM RECORDED_ALLOW_DEDUC C
                    INNER JOIN TBL_EMPLOYEE A ON A.BIOMETRICID = C.BIO_NO
                    WHERE C.PAYDATE = '{payDateIso}'
                      AND COALESCE(C.AMOUNT, 0) <> 0
                    GROUP BY 
                        BRANCH_CODE, 
                        A.COMPANY, 
                        CASE WHEN C.CATEGORY LIKE 'MP2%' THEN 'MP2' ELSE C.CATEGORY END, 
                        C.TRANSAC_NAME, 
                        HO_CATEGORY"

            TestingScript_String(mysql)
            Using ds As DataSet = LoadSQL(mysql, "RECORDED_ALLOW_DEDUC")
                If ds IsNot Nothing AndAlso ds.Tables.Count > 0 Then
                    For Each dr As DataRow In ds.Tables(0).Rows
                        linee = "COMPANY - 1"
                        Dim COMPANY As String = If(IsDBNull(dr("COMPANY")), "", dr("COMPANY").ToString())
                        linee = "BRANCHCODE - 1"
                        Dim BRANCHCODE As String = If(IsDBNull(dr("BRANCH_CODE")), "", dr("BRANCH_CODE").ToString())
                        linee = "BRANCHNAME - 1"
                        Dim BRANCHNAME As String = ""
                        If Not branchLookup.TryGetValue(BRANCHCODE.Trim(), BRANCHNAME) Then BRANCHNAME = ""
                        linee = "CATEGORY - 1"
                        Dim CATEGORY As String = If(IsDBNull(dr("CATEGORY")), "", dr("CATEGORY").ToString())
                        linee = "DC_Amount - 1"
                        Dim DC_Amount As Decimal = If(IsDBNull(dr("TOTS")), 0D, CDec(dr("TOTS")))
                        linee = $"Debit_Credit - 1 {COMPANY} - {BRANCHCODE} - {CATEGORY}"
                        Dim Debit_Credit As String = If(IsDBNull(dr("TRANSAC_NAME")), "", dr("TRANSAC_NAME").ToString())

                        If BRANCHCODE = "" Then
                            linee = "BRANCHNAME = HO_CATEGORY - 1"
                            BRANCHNAME = If(IsDBNull(dr("HO_CATEGORY")), "", dr("HO_CATEGORY").ToString().TrimEnd())
                        End If

                        If CATEGORY.ToUpper() = "BASIC PAY" OrElse CATEGORY.ToUpper() = "BASIC REFUND" Then
                            CATEGORY = "Basic Refund"
                        End If

                        If DC_Amount <> 0D Then
                            If COMPANY <> "" Then BRANCHNAME = $"{COMPANY} - {BRANCHNAME}"
                            dt_Cost.Rows.Add(COMPANY, BRANCHNAME, CATEGORY, DC_Amount, Debit_Credit)
                        End If
                    Next
                End If
            End Using

            StepProgress(55)

            '=== 2. PAYROLL_PAYOUT: Direktang INNER JOIN nang walang derived-table subquery ===
            mysql = $"SELECT
                        CASE WHEN A.BRANCHCODE IS NULL OR A.BRANCHCODE = '' THEN '' ELSE A.BRANCHCODE END AS BRANCH_CODE,
                        CASE WHEN A.HO_CATEGORY IS NULL OR A.HO_CATEGORY = '' THEN '' ELSE A.HO_CATEGORY END AS HO_CATEGORY,
                        A.COMPANY,
                        COALESCE(SUM(COALESCE(P.TOTAL_BASIC, 0)), 0) AS BASIC,
                        COALESCE(SUM(COALESCE(P.TOTAL_OVERTIME, 0)), 0) AS OT,
                        COALESCE(SUM(COALESCE(P.SSS_ER, 0)), 0) AS SSS_ER,
                        COALESCE(SUM(COALESCE(P.SSS_EC, 0)), 0) AS SSS_EC,
                        COALESCE(SUM(COALESCE(P.PAGIBIG_COMP, 0)), 0) AS HDMF,
                        COALESCE(SUM(COALESCE(P.PHILHEALTH_COMP, 0)), 0) AS PHILH,
                        COALESCE(SUM(COALESCE(P.TOTAL_REGHOLIDAY, 0)), 0) AS REGHOLIDAY,
                        COALESCE(SUM(COALESCE(P.TOTAL_SPECHOLIDAY, 0)), 0) AS SPECHOLIDAY,
                        COALESCE(SUM(COALESCE(P.TOTAL_NIGHT_RATE, 0)), 0) AS NIGHT_RATE,
                        COALESCE(SUM(COALESCE(P.TOTAL_LATE_UT, 0)), 0) AS LATE_UT,
                        COALESCE(SUM(COALESCE(P.SSS_ER, 0) + COALESCE(P.SSS_COMP, 0)), 0) AS SSS_PAYABLE,
                        COALESCE(SUM(COALESCE(P.PAGIBIG_COMP, 0)) * 2, 0) AS HDMF_PAYABLE,
                        COALESCE(SUM(COALESCE(P.PHILHEALTH_COMP, 0)) * 2, 0) AS PHILH_PAYABLE,
                        COALESCE(SUM(COALESCE(P.NET_PAY, 0)), 0) AS NETPAY
                    FROM PAYROLL_PAYOUT P
                    INNER JOIN TBL_EMPLOYEE A ON A.BIOMETRICID = P.BIOMETRIC_ID
                    WHERE P.PAYDATE = '{payDateIso}'
                    GROUP BY
                        A.COMPANY, BRANCH_CODE, HO_CATEGORY;"

            TestingScript_String(mysql)
            Using dss As DataSet = LoadSQL(mysql, "PAYROLL_PAYOUT")
                If dss IsNot Nothing AndAlso dss.Tables.Count > 0 Then
                    For Each dr As DataRow In dss.Tables(0).Rows
                        linee = "COMPANY - 2"
                        Dim COMPANY As String = If(IsDBNull(dr("COMPANY")), "", dr("COMPANY").ToString())
                        linee = "BRANCHCODE - 2"
                        Dim BRANCHCODE As String = If(IsDBNull(dr("BRANCH_CODE")), "", dr("BRANCH_CODE").ToString())
                        linee = "BRANCHNAME - 2"
                        Dim BRANCHNAME As String = ""
                        If Not branchLookup.TryGetValue(BRANCHCODE.Trim(), BRANCHNAME) Then BRANCHNAME = ""
                        If BRANCHCODE = "" Then
                            linee = "BRANCHNAME = HO_CATEGORY - 2"
                            BRANCHNAME = If(IsDBNull(dr("HO_CATEGORY")), "", dr("HO_CATEGORY").ToString().TrimEnd())
                        End If

                        If COMPANY <> "" Then BRANCHNAME = $"{COMPANY} - {BRANCHNAME}"

                        Dim TOTAL_BASIC As Decimal = CDec(dr("BASIC"))
                        If TOTAL_BASIC <> 0D Then
                            dt_Cost.Rows.Add(COMPANY, BRANCHNAME, "Basic Pay", dr("BASIC"), "DEBIT")
                            dt_Cost.Rows.Add(COMPANY, BRANCHNAME, "Regular Overtime", dr("OT"), "DEBIT")
                            dt_Cost.Rows.Add(COMPANY, BRANCHNAME, "SSS Employer Share", dr("SSS_ER"), "DEBIT")
                            dt_Cost.Rows.Add(COMPANY, BRANCHNAME, "ECC", dr("SSS_EC"), "DEBIT")
                            dt_Cost.Rows.Add(COMPANY, BRANCHNAME, "HDMF Employer Share", dr("HDMF"), "DEBIT")
                            dt_Cost.Rows.Add(COMPANY, BRANCHNAME, "Phil Health Employer Share", dr("PHILH"), "DEBIT")
                            dt_Cost.Rows.Add(COMPANY, BRANCHNAME, "Regular Holiday", dr("REGHOLIDAY"), "DEBIT")
                            dt_Cost.Rows.Add(COMPANY, BRANCHNAME, "Special Holiday", dr("SPECHOLIDAY"), "DEBIT")
                            dt_Cost.Rows.Add(COMPANY, BRANCHNAME, "Night Premium", dr("NIGHT_RATE"), "DEBIT")
                            dt_Cost.Rows.Add(COMPANY, BRANCHNAME, "EC PAYABLE", dr("SSS_EC"), "CREDIT")
                            dt_Cost.Rows.Add(COMPANY, BRANCHNAME, "LATE", dr("LATE_UT"), "CREDIT")
                            dt_Cost.Rows.Add(COMPANY, BRANCHNAME, "SSS PAYABLE", dr("SSS_PAYABLE"), "CREDIT")
                            dt_Cost.Rows.Add(COMPANY, BRANCHNAME, "HDMF PAYABLE", dr("HDMF_PAYABLE"), "CREDIT")
                            dt_Cost.Rows.Add(COMPANY, BRANCHNAME, "PHIL HEALTH PAYABLE", dr("PHILH_PAYABLE"), "CREDIT")
                            dt_Cost.Rows.Add(COMPANY, BRANCHNAME, "CASH IN BANK", dr("NETPAY"), "CREDIT")
                        End If
                    Next
                End If
            End Using

            StepProgress(90)
            Dim paramList As New List(Of Microsoft.Reporting.WinForms.ReportParameter) From {
                New Microsoft.Reporting.WinForms.ReportParameter("paramPaydate", FORMNAME)
            }

            Dim DATASOURCE As New Microsoft.Reporting.WinForms.ReportDataSource("DataSet1", dt_Cost)
            Rpt_CostContrib.LocalReport.DataSources.Add(DATASOURCE)
            Rpt_CostContrib.LocalReport.SetParameters(paramList)
            Rpt_CostContrib.RefreshReport()

        Catch ex As Exception
            MessageBox.Show($"{ex.Message} {vbCrLf} {linee}", Application.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Error)
        Finally
            EndProgress()
        End Try
    End Sub

    Private Sub SumPaydate_Combo_SelectedIndexChanged(sender As Object, e As EventArgs) Handles SumPaydate_Combo.SelectedIndexChanged
        LoadSummary_Print()
    End Sub

    Private Sub ComPrev_BTN_Click(sender As Object, e As EventArgs) Handles ComPrev_BTN.Click
        SavePercentage_Common()
        LoadCommon_Print()
    End Sub

    Private Sub DaltonP_TXT_KeyPress(sender As Object, e As KeyPressEventArgs) Handles M_Photo_TXT.KeyPress, M_Perfecom_TXT.KeyPress, M_DavaoP_TXT.KeyPress, M_DaltonP_TXT.KeyPress
        If e.KeyChar <> ChrW(Keys.Back) Then
            If Not Char.IsNumber(e.KeyChar) AndAlso Not Char.IsControl(e.KeyChar) Then
                e.Handled = True
            End If
        End If
    End Sub

    Private Sub Modify_BTN_Click(sender As Object, e As EventArgs) Handles Modify_BTN.Click
        GetModify_Report(M_DaltonP_TXT, M_Photo_TXT, M_DavaoP_TXT, M_Perfecom_TXT, D_DaltonP_TXT, D_Photo_TXT, D_DavaoP_TXT, D_Perfecom_TXT, L_Dalton_TXT, L_PG711_TXT,
                                DR_Dalton_TXT, DR_Photo_TXT, DR_House_TXT, ConDalton_TXT, ConPhoto_TXT, ConHouse_TXT, LeasingBR_TXT, DTR_Dalton_TXT, DTR_Photo_TXT, LeasingP_TXT)
        Modify_Panel.Visible = True
    End Sub

    Private Sub Label14_Click(sender As Object, e As EventArgs) Handles Label14.Click
        Modify_Panel.Visible = False
    End Sub

    Private Sub Save_BTN_Click(sender As Object, e As EventArgs) Handles Save_BTN.Click

        Save_Marketing_DYU(M_DaltonP_TXT.Text, M_Photo_TXT.Text, M_DavaoP_TXT.Text, M_Perfecom_TXT.Text,
                           D_DaltonP_TXT.Text, D_Photo_TXT.Text, D_DavaoP_TXT.Text, D_Perfecom_TXT.Text, L_Dalton_TXT.Text, L_PG711_TXT.Text,
                           DR_Dalton_TXT.Text, DR_Photo_TXT.Text, DR_House_TXT.Text, ConDalton_TXT.Text,
                           ConPhoto_TXT.Text, ConHouse_TXT.Text, LeasingBR_TXT.Text, DTR_Dalton_TXT.Text,
                           DTR_Photo_TXT.Text, LeasingP_TXT.Text)

        Modify_Panel.Visible = False

    End Sub

    Private Sub Clear_BTN_Click(sender As Object, e As EventArgs) Handles Clear_BTN.Click

        M_DaltonP_TXT.Clear()
        M_Photo_TXT.Clear()
        M_DavaoP_TXT.Clear()
        M_Perfecom_TXT.Clear()
        D_DaltonP_TXT.Clear()
        D_Photo_TXT.Clear()
        D_DavaoP_TXT.Clear()
        D_Perfecom_TXT.Clear()
        DR_Dalton_TXT.Clear()
        DR_Photo_TXT.Clear()
        DR_House_TXT.Clear()
        ConDalton_TXT.Clear()
        ConPhoto_TXT.Clear()
        ConHouse_TXT.Clear()
        LeasingBR_TXT.Clear()
        LeasingP_TXT.Clear()

    End Sub

    Private Sub Modify_Panel_MouseDown(sender As Object, e As MouseEventArgs) Handles Modify_Panel.MouseDown
        allowCoolMove = True
        myCoolPoint = New Point(e.X, e.Y)
        Cursor = Cursors.SizeAll
    End Sub

    Private Sub Modify_Panel_MouseMove(sender As Object, e As MouseEventArgs) Handles Modify_Panel.MouseMove
        If allowCoolMove = True Then
            Modify_Panel.Location = New Point(Modify_Panel.Location.X + e.X - myCoolPoint.X, Modify_Panel.Location.Y + e.Y - myCoolPoint.Y)
        End If
    End Sub

    Private Sub Modify_Panel_MouseUp(sender As Object, e As MouseEventArgs) Handles Modify_Panel.MouseUp
        allowCoolMove = False
        Cursor = Cursors.Default
    End Sub

    Private Sub Company_Combo_SelectedValueChanged(sender As Object, e As EventArgs) Handles Company_Combo.SelectedValueChanged

        If Company_Combo.SelectedIndex = 0 Then '=== ALL COMPANY
            NetBranch_Combo.Items.Clear()
            Dim mysql = $"Select A.*, B.*, C.*, B.BRANCHCODE as BRANCH_CODE,
                                 LASTNAME || ', ' || FIRSTNAME || 
                                        CASE
                                            WHEN MIDDLENAME IS NOT NULL AND MIDDLENAME <> '' THEN ' ' || LEFT(MIDDLENAME, 1) || '.' 
                                            ELSE ''
                                        END || 
                                        CASE 
                                            WHEN SUFFIX IS NOT NULL AND SUFFIX <> '' THEN ' ' || SUFFIX
                                            ELSE ''
                                        END AS FULLNAME 
                         From PAYROLL_PAYOUT A 
                         inner JOIN TBL_EMPLOYEE B ON B.BIOMETRICID = A.BIOMETRIC_ID 
                         left JOIN PAYROLL_CITY_BRANCH C ON C.BRANCHCODE = B.BRANCHCODE
                         where A.PAYDATE  = '{PaydateNet_ComboB.Text}' ORDER BY BRANCHNAME"
            PlusS = "ALL"

            LoadNet_Print(mysql)
        ElseIf Company_Combo.SelectedIndex = 1 Then '=== PHOTO
            NetBranch_Combo.Items.Clear()
            NetBranch_Combo.Items.Insert(0, "Davao Perfect")
            NetBranch_Combo.Items.Insert(1, "JR Photo")
            NetBranch_Combo.Items.Insert(2, "Gensan Perfect")
            NetBranch_Combo.Items.Insert(3, "Photo Head Office")

        ElseIf Company_Combo.SelectedIndex = 2 Then '=== P&G UY
            NetBranch_Combo.Items.Clear()
            NetBranch_Combo.Items.Insert(0, "3G")
            NetBranch_Combo.Items.Insert(1, "7Eleven")
            NetBranch_Combo.Items.Insert(2, "COMI-WAVE")
            NetBranch_Combo.Items.Insert(3, "P&G UY Head Office")

        ElseIf Company_Combo.SelectedIndex = 3 Then '=== DALTON
            NetBranch_Combo.Items.Clear()
            NetBranch_Combo.Items.Insert(0, "Dalton Head Office")
            NetBranch_Combo.Items.Insert(1, "Dalton Branch")

        ElseIf Company_Combo.SelectedIndex = 4 Then '=== PERFECOM 

            NetBranch_Combo.Items.Clear()
            Dim mysql = $"Select A.*, B.*, C.*, B.BRANCHCODE as BRANCH_CODE,
                                 LASTNAME || ', ' || FIRSTNAME || 
                                        CASE
                                            WHEN MIDDLENAME IS NOT NULL AND MIDDLENAME <> '' THEN ' ' || LEFT(MIDDLENAME, 1) || '.' 
                                            ELSE ''
                                        END || 
                                        CASE 
                                            WHEN SUFFIX IS NOT NULL AND SUFFIX <> '' THEN ' ' || SUFFIX
                                            ELSE ''
                                        END AS FULLNAME 
                        From PAYROLL_PAYOUT A 
                        inner JOIN TBL_EMPLOYEE B ON B.BIOMETRICID = A.BIOMETRIC_ID 
                        left JOIN PAYROLL_CITY_BRANCH C ON C.BRANCHCODE = B.BRANCHCODE
                        where A.PAYDATE  = '{PaydateNet_ComboB.Text}' 
                             and  (B.COMPANY  = 'PERFECOM' OR B.HO_CATEGORY In ('Perfecom Admin Office','Perfecom Admin Operation'))
                        ORDER BY B.BRANCHCODE asc"
            PlusS = "PERFECOM"

            LoadNet_Print(mysql)
        ElseIf Company_Combo.SelectedIndex = 5 Then '=== PTU REALTY

            NetBranch_Combo.Items.Clear()

            Dim mysql = $"Select A.*, B.*, C.*, B.BRANCHCODE as BRANCH_CODE,
                                 LASTNAME || ', ' || FIRSTNAME || 
                                        CASE
                                            WHEN MIDDLENAME IS NOT NULL AND MIDDLENAME <> '' THEN ' ' || LEFT(MIDDLENAME, 1) || '.' 
                                            ELSE ''
                                        END || 
                                        CASE 
                                            WHEN SUFFIX IS NOT NULL AND SUFFIX <> '' THEN ' ' || SUFFIX
                                            ELSE ''
                                        END AS FULLNAME 
                        From PAYROLL_PAYOUT A 
                        inner JOIN TBL_EMPLOYEE B ON B.BIOMETRICID = A.BIOMETRIC_ID 
                        left JOIN PAYROLL_CITY_BRANCH C ON C.BRANCHCODE = B.BRANCHCODE
                        where A.PAYDATE  = '{PaydateNet_ComboB.Text}' AND B.HO_CATEGORY IN ('Construction' , 'Leasing Admin Office') "

            PlusS = "PTU"
            LoadNet_Print(mysql)
        ElseIf Company_Combo.SelectedIndex = 6 Then '=== PGC HEAD OFFICE

            NetBranch_Combo.Items.Clear()

            Dim mysql = $"Select A.*, B.*, C.*, B.BRANCHCODE as BRANCH_CODE,
                                 LASTNAME || ', ' || FIRSTNAME || 
                                        CASE
                                            WHEN MIDDLENAME IS NOT NULL AND MIDDLENAME <> '' THEN ' ' || LEFT(MIDDLENAME, 1) || '.' 
                                            ELSE ''
                                        END || 
                                        CASE 
                                            WHEN SUFFIX IS NOT NULL AND SUFFIX <> '' THEN ' ' || SUFFIX
                                            ELSE ''
                                        END AS FULLNAME 
                        From PAYROLL_PAYOUT A 
                        inner JOIN TBL_EMPLOYEE B ON B.BIOMETRICID = A.BIOMETRIC_ID 
                        left JOIN PAYROLL_CITY_BRANCH C ON C.BRANCHCODE = B.BRANCHCODE
                        where A.PAYDATE  = '{PaydateNet_ComboB.Text}' AND B.HO_CATEGORY = 'PGC Head Office'"

            PlusS = "PGC"
            LoadNet_Print(mysql)
        End If
    End Sub

    Private Sub NetBranch_Combo_SelectedValueChanged(sender As Object, e As EventArgs) Handles NetBranch_Combo.SelectedValueChanged
        If PaydateNet_ComboB.SelectedIndex >= 0 Then

            Dim paydatee As String = PaydateNet_ComboB.Text
            Dim mysql As String = ""

            If Company_Combo.SelectedIndex = 1 Then '=== PHOTO

                If PaydateNet_ComboB.SelectedIndex >= 0 Then
                    If NetBranch_Combo.SelectedIndex = 0 Then '=== Davao Perfect 

                        mysql = $"Select * From PAYROLL_PAYOUT A 
                                        inner JOIN TBL_EMPLOYEE B ON B.BIOMETRICID = A.BIOMETRIC_ID 
                                        left JOIN PAYROLL_CITY_BRANCH C ON C.BRANCHCODE = B.BRANCHCODE
                                        where A.PAYDATE  = '{paydatee}' and B.COMPANY  = 'PHOTO' and B.PHOTO_CATEGORY = 'DAVAO PERFECT'
                                        Order by B.BRANCHCODE"

                        PlusS = "DAVAO PERFECT"

                    ElseIf NetBranch_Combo.SelectedIndex = 1 Then '=== JR Photo 

                        mysql = $"Select * From PAYROLL_PAYOUT A 
                                        inner JOIN TBL_EMPLOYEE B ON B.BIOMETRICID = A.BIOMETRIC_ID 
                                        left JOIN PAYROLL_CITY_BRANCH C ON C.BRANCHCODE = B.BRANCHCODE
                                        where A.PAYDATE  = '{paydatee}' and B.COMPANY  = 'PHOTO' and B.PHOTO_CATEGORY = 'JR PHOTO'
                                        Order by B.BRANCHCODE "

                        PlusS = "JR PHOTO"
                    ElseIf NetBranch_Combo.SelectedIndex = 2 Then '=== Gensan Perfect 

                        mysql = $"Select * From PAYROLL_PAYOUT A 
                                        inner JOIN TBL_EMPLOYEE B ON B.BIOMETRICID = A.BIOMETRIC_ID 
                                        left JOIN PAYROLL_CITY_BRANCH C ON C.BRANCHCODE = B.BRANCHCODE
                                        where A.PAYDATE = '{paydatee}' 
                                          and ((B.COMPANY = 'PHOTO' and B.PHOTO_CATEGORY = 'GENSAN PERFECT')
                                               or B.HO_CATEGORY IN ('Photo Admin Office', 'Photo Admin Operation'))
                                        Order by B.BRANCHCODE"

                        PlusS = "GENSAN PERFECT"
                    ElseIf NetBranch_Combo.SelectedIndex = 3 Then '=== Photo Head Office

                        mysql = $"Select * From PAYROLL_PAYOUT A 
                                        inner JOIN TBL_EMPLOYEE B ON B.BIOMETRICID = A.BIOMETRIC_ID 
                                        left JOIN PAYROLL_CITY_BRANCH C ON C.BRANCHCODE = B.BRANCHCODE
                                        where PAYDATE  = '{paydatee}' and B.HO_CATEGORY like 'Photo%' order by HO_CATEGORY"

                    End If
                Else
                    MsgBox("Please select date of payroll.", MsgBoxStyle.Exclamation, "Error")
                End If

            ElseIf Company_Combo.SelectedIndex = 2 Then '=== P&G UY 

                If PaydateNet_ComboB.SelectedIndex >= 0 Then
                    If NetBranch_Combo.SelectedIndex = 0 Then '=== 3G

                        mysql = $"Select * From PAYROLL_PAYOUT A 
                                        inner JOIN TBL_EMPLOYEE B ON B.BIOMETRICID = A.BIOMETRIC_ID 
                                        left JOIN PAYROLL_CITY_BRANCH C ON C.BRANCHCODE = B.BRANCHCODE
                                        where A.PAYDATE  = '{paydatee}' and B.COMPANY  = 'P&G UY' and B.BRANCHCODE = '3G'"

                    ElseIf NetBranch_Combo.SelectedIndex = 1 Then '=== 7Eleven

                        mysql = $"Select * From PAYROLL_PAYOUT A 
                                        inner JOIN TBL_EMPLOYEE B ON B.BIOMETRICID = A.BIOMETRIC_ID   
                                        left JOIN PAYROLL_CITY_BRANCH C ON C.BRANCHCODE = B.BRANCHCODE  
                                        where A.PAYDATE  = '{paydatee}' and B.COMPANY  = 'P&G UY' and B.BRANCHCODE IN ('711-POL','711-ROX')"

                    ElseIf NetBranch_Combo.SelectedIndex = 2 Then '=== COMI-WAVE

                        mysql = $"Select * From PAYROLL_PAYOUT A 
                                        inner Join TBL_EMPLOYEE B ON B.BIOMETRICID = A.BIOMETRIC_ID
                                        left JOIN PAYROLL_CITY_BRANCH C ON C.BRANCHCODE = B.BRANCHCODE  
                                        where A.PAYDATE = '{paydatee}' and B.COMPANY  = 'P&G UY' 
                                        And B.BRANCHCODE IN ('COMI','KTV','PBA','WAVE', 'GHS MAINTENANCE') 
                                        Order by B.BRANCHCODE asc"

                    ElseIf NetBranch_Combo.SelectedIndex = 3 Then '=== P&G UY HEAD OFFICE

                        mysql = $"Select * From PAYROLL_PAYOUT A 
                                        inner Join TBL_EMPLOYEE B ON B.BIOMETRICID = A.BIOMETRIC_ID
                                        left JOIN PAYROLL_CITY_BRANCH C ON C.BRANCHCODE = B.BRANCHCODE  
                                        where A.PAYDATE = '{paydatee}' and B.HO_CATEGORY LIKE '%GHS%'
                                        Order by case when B.HO_CATEGORY LIKE UPPER('%GHS%') then 1 else 0  end, B.HO_CATEGORY asc"

                    End If
                Else
                    MsgBox("Please select date of payroll.", MsgBoxStyle.Exclamation, "Error")
                End If

            ElseIf Company_Combo.SelectedIndex = 3 Then '=== DALTON

                If PaydateNet_ComboB.SelectedIndex >= 0 Then
                    If NetBranch_Combo.SelectedIndex = 0 Then '=== Dalton Office-Operation

                        mysql = $"Select * From PAYROLL_PAYOUT A 
                                        inner JOIN TBL_EMPLOYEE B ON B.BIOMETRICID = A.BIOMETRIC_ID   
                                        left JOIN PAYROLL_CITY_BRANCH C ON C.BRANCHCODE = B.BRANCHCODE  
                                        where A.PAYDATE  = '{paydatee}' and B.HO_CATEGORY IN ('Dalton Admin Office','Dalton Retail','Dalton Admin Operation') 
                                        Order by case when B.HO_CATEGORY LIKE '%Operation%' then 1 else 0  end, B.HO_CATEGORY asc"

                    ElseIf NetBranch_Combo.SelectedIndex = 1 Then '=== All Dalton Branches Maually Order 

                        mysql = $"Select * From PAYROLL_PAYOUT A 
                                        inner JOIN TBL_EMPLOYEE B ON B.BIOMETRICID = A.BIOMETRIC_ID 
                                        left JOIN PAYROLL_CITY_BRANCH C ON C.BRANCHCODE = B.BRANCHCODE
                                        where A.PAYDATE  = '{paydatee}' AND B.COMPANY  = 'DALTON'
                                         Order by B.BRANCHCODE asc"

                    End If

                Else
                    MsgBox("Please select date of payroll.", MsgBoxStyle.Exclamation, "Error")
                End If

            End If

            LoadNet_Print(mysql)
        End If
    End Sub

    Private Sub Close_LBL_Click(sender As Object, e As EventArgs) Handles Close_LBL.Click
        Close()
    End Sub

    Private Sub PaydateCom_Combo_SelectedIndexChanged(sender As Object, e As EventArgs) Handles PaydateCom_Combo.SelectedIndexChanged
        If PaydateCom_Combo.SelectedIndex >= 0 Then
            SavePercentage_Common()
        End If
    End Sub

    Private Sub CostPaydate_Combo_SelectedIndexChanged(sender As Object, e As EventArgs) Handles CostPaydate_Combo.SelectedIndexChanged
        If CostPaydate_Combo.SelectedIndex >= 0 Then
            LoadCostDistribution()
        End If
    End Sub

    Private Sub CommonCat_Combo_SelectedIndexChanged(sender As Object, e As EventArgs) Handles CommonCat_Combo.SelectedIndexChanged
        If PaydateCom_Combo.SelectedIndex >= 0 Then
            LoadCommonNETPAY_Print()
        Else
            MsgBox("Please select payroll date!", MsgBoxStyle.Exclamation, "Invalid")
        End If
    End Sub

    Private Sub RemCompany_Combo_SelectedIndexChanged(sender As Object, e As EventArgs) Handles RemCompany_Combo.SelectedIndexChanged
        If Not Rem_Paydate_Combo.SelectedIndex >= 0 Then
            MsgBox("Please select payroll date!", MsgBoxStyle.Exclamation, "Invalid")
        ElseIf Not RemCat_Combo.SelectedIndex >= 0 Then
            MsgBox("Please select category!", MsgBoxStyle.Exclamation, "Invalid")
        ElseIf Not RemCompany_Combo.SelectedIndex >= 0 Then
            MsgBox("Please select company!", MsgBoxStyle.Exclamation, "Invalid")
        Else
            LoadRemittance()
        End If
    End Sub

    Private Sub DeducHistory_btn_Click(sender As Object, e As EventArgs) Handles DeducHistory_btn.Click
        Lists_Deduction_History(DeducHistory_List, DeducHistory_txt.Text)
    End Sub

    Private Sub DeducHistory_txt_KeyPress(sender As Object, e As KeyPressEventArgs) Handles DeducHistory_txt.KeyPress
        If e.KeyChar = ChrW(Keys.Enter) Then
            DeducHistory_btn.PerformClick()
        End If
    End Sub

    Private Sub LoanCompany_Combo_SelectedIndexChanged(sender As Object, e As EventArgs) Handles LoanCompany_Combo.SelectedIndexChanged
        If Not LoanPaydate_Combo.SelectedIndex >= 0 Then
            MsgBox("Please select payroll date!", MsgBoxStyle.Exclamation, "Invalid")
        ElseIf Not LoanCat_Combo.SelectedIndex >= 0 Then
            MsgBox("Please select category!", MsgBoxStyle.Exclamation, "Invalid")
        ElseIf Not LoanCompany_Combo.SelectedIndex >= 0 Then
            MsgBox("Please select company!", MsgBoxStyle.Exclamation, "Invalid")
        Else
            LoadLoans()
        End If
    End Sub

    Private Sub Month_Search_btn_Click(sender As Object, e As EventArgs) Handles Month_Search_btn.Click
        StartProgress(100, 25)
        Try
            Dim selRange As DateTime = Nothing
            If Range_Combo.SelectedIndex >= 0 Then DateTime.TryParse(Range_Combo.Text, selRange)
            Lists_13Month(Month_LV, Month_Search_txt.Text, selRange)
        Finally
            EndProgress()
        End Try
    End Sub

    Private Sub Month_Search_txt_KeyPress(sender As Object, e As KeyPressEventArgs) Handles Month_Search_txt.KeyPress
        If e.KeyChar = ChrW(Keys.Enter) Then
            Month_Search_btn.PerformClick()
        End If
    End Sub


    Private Sub Allow_Company_CB_SelectedIndexChanged(sender As Object, e As EventArgs) Handles Allow_Company_CB.SelectedIndexChanged
        If Allow_Paydate_Combo.SelectedIndex >= 0 And Allow_Category_CB.SelectedIndex >= 0 And Allow_Company_CB.SelectedIndex >= 0 Then
            LoadPI(Allow_Category_CB.Text)
        Else
            MsgBox("Paydate and Company must not be empty.", MsgBoxStyle.Exclamation)
        End If
    End Sub

    Public Sub LoadPI(category As String)

        Rpt_PI.LocalReport.DataSources.Clear()
        Dim PAYDATE_start As DateTime = Allow_Paydate_Combo.Text
        Dim PAYDATE_end As New DateTime(PAYDATE_start.Year, PAYDATE_start.Month, System.DateTime.DaysInMonth(PAYDATE_start.Year, PAYDATE_start.Month))
        Dim FULLNAME As String = Nothing

        Try

            Dim str As String = ""
            Dim report As String = "WindowsApp1.rpt_PI.rdlc"

            Dim dt_PI As New DataTable()
            With dt_PI
                .Columns.Add("NAME")
                .Columns.Add("AMOUNT")
                .Columns.Add("BRANCH")
            End With

            If Allow_Company_CB.SelectedIndex = 0 Then
                str = $" AND HO_CATEGORY LIKE '%Photo%'"
            ElseIf Allow_Company_CB.SelectedIndex = 1 Then
                str = $" AND PHOTO_CATEGORY = 'GENSAN PERFECT'"
            ElseIf Allow_Company_CB.SelectedIndex = 2 Then
                str = $" AND PHOTO_CATEGORY = 'DAVAO PERFECT'"
            ElseIf Allow_Company_CB.SelectedIndex = 3 Then
                str = $" AND PHOTO_CATEGORY = 'JR PHOTO' "
            ElseIf Allow_Company_CB.SelectedIndex = 4 Then
                str = $" AND (COMPANY = 'DALTON' OR HO_CATEGORY LIKE '%Dalton%')"
            ElseIf Allow_Company_CB.SelectedIndex = 5 Then
                str = $" AND  (COMPANY = 'PERFECOM' OR HO_CATEGORY LIKE '%Perfecom%')"
            ElseIf Allow_Company_CB.SelectedIndex = 6 Then
                str = $" AND  (COMPANY = 'P&G UY' OR HO_CATEGORY LIKE '%GHS%')"
            ElseIf Allow_Company_CB.SelectedIndex = 7 Then
                str = $" AND  HO_CATEGORY IN ('Leasing Admin Office','Construction')"
            ElseIf Allow_Company_CB.SelectedIndex = 8 Then
                str = $" AND  HO_CATEGORY = 'PGC Head Office'"
            Else
                str = ""
                report = "WindowsApp1.rpt_PI_All.rdlc"
            End If

            Dim mysql As String = $"SELECT 
                                      A.BIO_NO,
                                      SUM(A.AMOUNT) AS TOTAL_AMOUNT,
                                      C.BRANCHNAME,
                                      B.PHOTO_CATEGORY,
                                      B.BRANCHCODE AS BRANCH_CODE,
                                      B.HO_CATEGORY,
                                      B.COMPANY,
                                      LASTNAME || ', ' || FIRSTNAME || 
                                        CASE 
                                          WHEN MIDDLENAME IS NOT NULL AND MIDDLENAME <> '' THEN ' ' || LEFT(MIDDLENAME, 1) || '.' 
                                          ELSE '' 
                                        END || 
                                        CASE 
                                          WHEN SUFFIX IS NOT NULL AND SUFFIX <> '' THEN ' ' || SUFFIX 
                                          ELSE '' 
                                        END AS FULLNAME
                                    FROM 
                                      RECORDED_ALLOW_DEDUC A
                                    INNER JOIN 
                                      TBL_EMPLOYEE B ON B.BIOMETRICID = A.BIO_NO {str} 
                                    LEFT JOIN 
                                      PAYROLL_CITY_BRANCH C ON C.BRANCHCODE = B.BRANCHCODE
                                    WHERE 
                                      UPPER(A.CATEGORY) LIKE UPPER('%{category}%') 
                                      AND A.PAYDATE BETWEEN '{PAYDATE_start.ToShortDateString}' AND '{PAYDATE_end.ToShortDateString}' 
                                    GROUP BY 
                                      A.BIO_NO, C.BRANCHNAME, B.PHOTO_CATEGORY, B.BRANCHCODE, B.HO_CATEGORY, B.COMPANY,
                                      LASTNAME, FIRSTNAME, MIDDLENAME, SUFFIX
                                    ORDER BY 
                                      FULLNAME; "

            TestingScript_String(mysql)
            Using ds As DataSet = LoadSQL(mysql, "RECORDED_ALLOW_DEDUC")
                If ds.Tables(0).Rows.Count > 0 Then

                    progressBarStart(ds.Tables(0).Rows.Count)
                    For Each dr In ds.Tables(0).Rows
                        With dr

                            '============================= NAME AND ATTENDANCE ============================  
                            FULLNAME = IIf(IsDBNull(.Item("FULLNAME")), "", .Item("FULLNAME"))
                            'Dim bioNo As Integer = CInt(.Item("BIO_NO"))
                            Dim AMOUNT As String = FormatNumber(.Item("TOTAL_AMOUNT"))

                            '===================================== BRANCHES ===============================
                            Dim BRANCH_CODE As String = ""

                            If IsDBNull(.Item("BRANCH_CODE")) Then
                                BRANCH_CODE = .Item("HO_CATEGORY")
                            ElseIf .Item("BRANCH_CODE") = "" Then
                                BRANCH_CODE = .Item("HO_CATEGORY")
                            Else
                                BRANCH_CODE = .Item("BRANCHNAME")
                            End If

                            Dim COMPANY As String = .Item("COMPANY")
                            Dim HO_CATEGORY As String = IIf(IsDBNull(.Item("HO_CATEGORY")), "", .Item("HO_CATEGORY"))
                            Dim COMPANY_CATEGORY As String = IIf(IsDBNull(.Item("PHOTO_CATEGORY")), "", .Item("PHOTO_CATEGORY"))

                            If COMPANY = "DALTON" Then
                                BRANCH_CODE = IIf(.Item("BRANCH_CODE") = "" Or IsDBNull(.Item("BRANCH_CODE")), .Item("HO_CATEGORY"), TitleCase(.Item("COMPANY")) & "-" & .Item("BRANCHNAME"))
                            End If

                            If HO_CATEGORY = "GHS/P&G UY Admin Office" Or HO_CATEGORY = "GHS/P&G UY Admin Operation" Then
                                BRANCH_CODE = HO_CATEGORY

                            ElseIf HO_CATEGORY.Contains("Dalton") Then
                                BRANCH_CODE = HO_CATEGORY

                            ElseIf HO_CATEGORY.Contains("Photo") Or HO_CATEGORY.Contains("PGC") Then
                                BRANCH_CODE = HO_CATEGORY
                            End If

                            If COMPANY_CATEGORY <> "" Then
                                BRANCH_CODE = COMPANY_CATEGORY
                            End If

                            dt_PI.Rows.Add(FULLNAME, AMOUNT, BRANCH_CODE)

                            frmMainForm.AppProgressBar.Value += 1
                        End With

                    Next
                    progressBarEnd()
                End If
            End Using

            Dim DATASOURCE As New Microsoft.Reporting.WinForms.ReportDataSource("DataSet1", dt_PI)
            Dim FORMNAME As String = $"LIST OF {category} - {Allow_Paydate_Combo.Text}"

            Dim paramList As New List(Of Microsoft.Reporting.WinForms.ReportParameter) From {
                    New Microsoft.Reporting.WinForms.ReportParameter("paramFormName", FORMNAME)
                    }

            Rpt_PI.LocalReport.ReportEmbeddedResource = report
            Rpt_PI.LocalReport.DataSources.Add(DATASOURCE)
            Rpt_PI.LocalReport.SetParameters(paramList)
            Rpt_PI.RefreshReport()

        Catch ex As Exception
            MessageBox.Show($"{ex.Message}{vbCrLf}{FULLNAME}", Application.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try

    End Sub

    Public Sub LoadListOfAllowance()

        Rpt_PI.LocalReport.DataSources.Clear()
        Dim FULLNAME As String = Nothing
        Dim category As String = Nothing

        Try

            Dim report As String = "WindowsApp1.rpt_ListOfAllowance.rdlc"

            Dim dt_PI As New DataTable()
            With dt_PI
                .Columns.Add("NAME")
                .Columns.Add("AMOUNT")
                .Columns.Add("BRANCH")
                .Columns.Add("POSITION")
                .Columns.Add("CATEGORY")
            End With

            If Allow_Category_CB.SelectedIndex = -1 Then
                category = ""
            Else
                category = $" AND UPPER(A.CATEGORY) Like UPPER('%{Allow_Category_CB.Text}%') "
            End If

            Dim mysql As String = $"SELECT 
                                    A.BIOMETRIC_NO, 

                                    SUM(
                                        CASE 
                                            WHEN TRIM(UPPER(A.SCHEDULE)) = 'EVERY PAYROLL' 
                                                THEN COALESCE(A.AMOUNT, 0) * 2

                                            WHEN TRIM(UPPER(A.SCHEDULE)) IN ('OPEN PAYROLL', 'CLOSE PAYROLL') 
                                                THEN COALESCE(A.AMOUNT, 0)

                                            ELSE COALESCE(A.AMOUNT, 0)
                                        END
                                    ) AS TOTAL_AMOUNT,

                                    A.CATEGORY, 
                                    C.BRANCHNAME, 
                                    B.PHOTO_CATEGORY, 
                                    B.BRANCHCODE AS BRANCH_CODE, 
                                    B.HO_CATEGORY, 
                                    B.COMPANY, 
                                    B.EMP_POSITION,

                                    B.LASTNAME || ', ' || B.FIRSTNAME || 
                                    CASE 
                                        WHEN B.MIDDLENAME IS NOT NULL AND B.MIDDLENAME <> '' 
                                        THEN ' ' || LEFT(B.MIDDLENAME, 1) || '.' 
                                        ELSE '' 
                                    END ||
                                    CASE 
                                        WHEN B.SUFFIX IS NOT NULL AND B.SUFFIX <> '' 
                                        THEN ' ' || B.SUFFIX 
                                        ELSE '' 
                                    END AS FULLNAME 
                                FROM PAYROLL_ALLOWANCES A 
                                INNER JOIN TBL_EMPLOYEE B ON B.BIOMETRICID = A.BIOMETRIC_NO
                                LEFT JOIN PAYROLL_CITY_BRANCH C 
                                    ON C.BRANCHCODE = B.BRANCHCODE 
                                WHERE B.EMP_STATUS = 'ACTIVE' {category} 
                                GROUP BY 
                                    A.BIOMETRIC_NO, A.CATEGORY, C.BRANCHNAME, B.PHOTO_CATEGORY, B.BRANCHCODE,
                                    B.HO_CATEGORY, B.COMPANY, B.EMP_POSITION, LASTNAME, FIRSTNAME, MIDDLENAME, SUFFIX
                                ORDER BY FULLNAME;"

            TestingScript_String(mysql)
            Using ds As DataSet = LoadSQL(mysql, "PAYROLL_ALLOWANCES")
                If ds.Tables(0).Rows.Count > 0 Then

                    progressBarStart(ds.Tables(0).Rows.Count)
                    For Each dr In ds.Tables(0).Rows
                        With dr

                            '============================= NAME AND ATTENDANCE ============================  
                            FULLNAME = IIf(IsDBNull(.Item("FULLNAME")), "", .Item("FULLNAME"))
                            'Dim bioNo As Integer = CInt(.Item("BIO_NO"))
                            Dim AMOUNT As String = FormatNumber(.Item("TOTAL_AMOUNT"))
                            Dim TYPE As String = .Item("CATEGORY")
                            Dim POSITION As String = .Item("EMP_POSITION")

                            If FULLNAME.Contains("ZULIETA") Then
                                Console.WriteLine("ASD")
                            End If

                            '===================================== BRANCHES ===============================
                            Dim BRANCH_CODE As String = ""

                            If IsDBNull(.Item("BRANCH_CODE")) Then
                                BRANCH_CODE = .Item("HO_CATEGORY")
                            ElseIf .Item("BRANCH_CODE") = "" Then
                                BRANCH_CODE = .Item("HO_CATEGORY")
                            Else
                                BRANCH_CODE = .Item("BRANCHNAME")
                            End If

                            Dim COMPANY As String = .Item("COMPANY")
                            Dim HO_CATEGORY As String = IIf(IsDBNull(.Item("HO_CATEGORY")), "", .Item("HO_CATEGORY"))
                            Dim COMPANY_CATEGORY As String = IIf(IsDBNull(.Item("PHOTO_CATEGORY")), "", .Item("PHOTO_CATEGORY"))

                            If COMPANY = "DALTON" Then
                                BRANCH_CODE = IIf(.Item("BRANCH_CODE") = "" Or IsDBNull(.Item("BRANCH_CODE")), .Item("HO_CATEGORY"), TitleCase(.Item("COMPANY")) & "-" & .Item("BRANCHNAME"))
                            End If

                            If HO_CATEGORY = "GHS/P&G UY Admin Office" Or HO_CATEGORY = "GHS/P&G UY Admin Operation" Then
                                BRANCH_CODE = HO_CATEGORY

                            ElseIf HO_CATEGORY.Contains("Dalton") Then
                                BRANCH_CODE = HO_CATEGORY

                            ElseIf HO_CATEGORY.Contains("Photo") Or HO_CATEGORY.Contains("PGC") Then
                                BRANCH_CODE = HO_CATEGORY
                            End If

                            If COMPANY_CATEGORY <> "" Then
                                BRANCH_CODE = COMPANY_CATEGORY
                            End If

                            dt_PI.Rows.Add(FULLNAME, AMOUNT, BRANCH_CODE, POSITION, TYPE)

                            frmMainForm.AppProgressBar.Value += 1
                        End With

                    Next
                    progressBarEnd()
                End If
            End Using

            Dim DATASOURCE As New Microsoft.Reporting.WinForms.ReportDataSource("DataSet1", dt_PI)
            Dim FORMNAME As String = $"LIST OF ALLOWANCE - {Allow_Paydate_Combo.Text}"

            Dim paramList As New List(Of Microsoft.Reporting.WinForms.ReportParameter) From {
                    New Microsoft.Reporting.WinForms.ReportParameter("paramFormName", FORMNAME)
                    }

            Rpt_PI.LocalReport.ReportEmbeddedResource = report
            Rpt_PI.LocalReport.DataSources.Add(DATASOURCE)
            Rpt_PI.LocalReport.SetParameters(paramList)
            Rpt_PI.RefreshReport()

        Catch ex As Exception
            MessageBox.Show($"{ex.Message}{vbCrLf}{FULLNAME}", Application.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try

    End Sub

    Public Sub LoadEmployeeRate(Optional search As String = Nothing)
        Rpt_Rate.LocalReport.DataSources.Clear()
        Dim linee As String = Nothing
        Try

            Dim dt_Rate As New DataTable()
            With dt_Rate
                .Columns.Add("NAME")
                .Columns.Add("RATE")
                .Columns.Add("MONTHLY")
                .Columns.Add("BRANCH")
            End With

            Dim str As String = ""
            If RateCompany_CB.SelectedIndex = 0 Then
                str = $"WHERE HO_CATEGORY LIKE '%Photo%'"
            ElseIf RateCompany_CB.SelectedIndex = 1 Then
                str = $"WHERE PHOTO_CATEGORY = 'GENSAN PERFECT'"
            ElseIf RateCompany_CB.SelectedIndex = 2 Then
                str = $"WHERE PHOTO_CATEGORY = 'DAVAO PERFECT'"
            ElseIf RateCompany_CB.SelectedIndex = 3 Then
                str = $"WHERE PHOTO_CATEGORY = 'JR PHOTO' "
            ElseIf RateCompany_CB.SelectedIndex = 4 Then
                str = $"WHERE (COMPANY = 'DALTON' OR HO_CATEGORY LIKE '%Dalton%')"
            ElseIf RateCompany_CB.SelectedIndex = 5 Then
                str = $"WHERE  (COMPANY = 'PERFECOM' OR HO_CATEGORY LIKE '%Perfecom%')"
            ElseIf RateCompany_CB.SelectedIndex = 6 Then
                str = $"WHERE  (COMPANY = 'P&G UY' OR HO_CATEGORY LIKE '%GHS%')"
            ElseIf RateCompany_CB.SelectedIndex = 7 Then
                str = $"WHERE  HO_CATEGORY IN ('Leasing Admin Office','Construction')"
            ElseIf RateCompany_CB.SelectedIndex = 8 Then
                str = $"WHERE  HO_CATEGORY = 'PGC Head Office'"
            End If

            Dim mysql As String = $"Select A.*, B.*, 
                                        LASTNAME || ', ' || FIRSTNAME || 
                                        CASE
                                            WHEN MIDDLENAME IS NOT NULL AND MIDDLENAME <> '' THEN ' ' || LEFT(MIDDLENAME, 1) || '.' 
                                            ELSE ''
                                        END || 
                                        CASE 
                                            WHEN SUFFIX IS NOT NULL AND SUFFIX <> '' THEN ' ' || SUFFIX
                                            ELSE ''
                                        END AS FULLNAME
                                        From TBL_EMPLOYEE A 
                                        LEFT JOIN PAYROLL_CITY_BRANCH B ON B.BRANCHCODE = A.BRANCHCODE {str} ORDER BY FULLNAME"

            If search <> Nothing Then
                If IsNumeric(search) Then
                    mysql = $"Select A.*, B.*, 
                                        LASTNAME || ', ' || FIRSTNAME || 
                                        CASE
                                            WHEN MIDDLENAME IS NOT NULL AND MIDDLENAME <> '' THEN ' ' || LEFT(MIDDLENAME, 1) || '.' 
                                            ELSE ''
                                        END || 
                                        CASE 
                                            WHEN SUFFIX IS NOT NULL AND SUFFIX <> '' THEN ' ' || SUFFIX
                                            ELSE ''
                                        END AS FULLNAME
                                        From TBL_EMPLOYEE A 
                                        LEFT JOIN PAYROLL_CITY_BRANCH B ON B.BRANCHCODE = A.BRANCHCODE 
                                        where BIOMETRICID ='{search}' or EMP_NO ='{search}' or RATE_DAILY ='{search}' or RATE_MONTHLY ='{search}'  
                                        ORDER BY FULLNAME"
                Else
                    mysql = $"Select A.*, B.*, 
                                        LASTNAME || ', ' || FIRSTNAME || 
                                        CASE
                                            WHEN MIDDLENAME IS NOT NULL AND MIDDLENAME <> '' THEN ' ' || LEFT(MIDDLENAME, 1) || '.' 
                                            ELSE ''
                                        END || 
                                        CASE 
                                            WHEN SUFFIX IS NOT NULL AND SUFFIX <> '' THEN ' ' || SUFFIX
                                            ELSE ''
                                        END AS FULLNAME
                                        From TBL_EMPLOYEE A 
                                        LEFT JOIN PAYROLL_CITY_BRANCH B ON B.BRANCHCODE = A.BRANCHCODE 
                                        where UPPER(A.LASTNAME || ', ' || A.FIRSTNAME ||
                                              CASE WHEN A.MIDDLENAME IS NOT NULL AND A.MIDDLENAME <> '' THEN ' ' || LEFT(A.MIDDLENAME, 1) || '.' ELSE '' END ||
                                              CASE WHEN A.SUFFIX IS NOT NULL AND A.SUFFIX <> '' THEN ' ' || A.SUFFIX ELSE '' END) LIKE UPPER('%{DreadKnight(search)}%')
                                            or UPPER(A.COMPANY) LIKE UPPER('%{DreadKnight(search)}%')
                                            or UPPER(A.BRANCHCODE) LIKE UPPER('%{DreadKnight(search)}%')
                                        ORDER BY FULLNAME"
                End If
            End If


            Using ds As DataSet = LoadSQL(mysql, "TBL_EMPLOYEE")
                If ds.Tables(0).Rows.Count > 0 Then
                    progressBarStart(ds.Tables(0).Rows.Count)
                    For Each dr In ds.Tables(0).Rows
                        With dr

                            '============================= NAME AND ATTENDANCE ============================  
                            Dim FULLNAME As String = IIf(IsDBNull(.Item("FULLNAME")), "", .Item("FULLNAME"))
                            Dim RATE As Decimal = IIf(IsDBNull(.Item("RATE_DAILY")), 0, .Item("RATE_DAILY"))
                            Dim MONTHLY As Decimal = IIf(IsDBNull(.Item("RATE_MONTHLY")), 0, .Item("RATE_MONTHLY"))

                            '===================================== BRANCHES ===============================
                            linee = "HO_CATEGORY"
                            Dim HO_CATEGORY As String = IIf(IsDBNull(.Item("HO_CATEGORY")), "", .Item("HO_CATEGORY"))
                            linee = "BRANCHNAME"
                            Dim BRANCHNAME As String = IIf(IsDBNull(.Item("BRANCHNAME")) Or .Item("BRANCHNAME").Equals(""), "", .Item("BRANCHNAME"))
                            linee = "BRANCHCODE"
                            Dim BRANCH_CODE As String = IIf(IsDBNull(.Item("BRANCHCODE")) Or .Item("BRANCHCODE").Equals(""), "", BRANCHNAME)

                            If IsDBNull(.Item("BRANCHCODE")) Then
                                BRANCH_CODE = ""
                            ElseIf .Item("BRANCHCODE") = "" Then
                                BRANCH_CODE = ""
                            Else
                                BRANCH_CODE = BRANCHNAME
                            End If

                            linee = "COMPANY"
                            Dim COMPANY As String = IIf(IsDBNull(.Item("COMPANY")), "", .Item("COMPANY"))
                            linee = "COMPANY_CATEGORY"
                            Dim COMPANY_CATEGORY As String = IIf(IsDBNull(.Item("PHOTO_CATEGORY")), "", .Item("PHOTO_CATEGORY"))

                            If COMPANY = "DALTON" Then
                                linee = "DALTON =BRANCH_CODE"
                                BRANCH_CODE = IIf(IsDBNull(.Item("BRANCHCODE")) Or .Item("BRANCHCODE").Equals(""), HO_CATEGORY, TitleCase(COMPANY) & "-" & .Item("BRANCHNAME"))
                            End If

                            If HO_CATEGORY = "GHS/P&G UY Admin Office" Or HO_CATEGORY = "GHS/P&G UY Admin Operation" Then
                                BRANCH_CODE = HO_CATEGORY

                            ElseIf HO_CATEGORY.Contains("Dalton") Then
                                BRANCH_CODE = HO_CATEGORY

                            ElseIf HO_CATEGORY.Contains("Photo") Or HO_CATEGORY.Contains("PGC") Then
                                BRANCH_CODE = HO_CATEGORY
                            End If

                            If COMPANY_CATEGORY <> "" Then
                                BRANCH_CODE = COMPANY_CATEGORY
                            End If

                            dt_Rate.Rows.Add(FULLNAME, FormatNumber(RATE), FormatNumber(MONTHLY), BRANCH_CODE)

                            frmMainForm.AppProgressBar.Value += 1
                        End With

                    Next
                    progressBarEnd()
                End If
            End Using

            Dim DATASOURCE As New Microsoft.Reporting.WinForms.ReportDataSource("DataSet1", dt_Rate)
            Dim FORMNAME As String = "List of Employee's Rate"

            Dim paramList As New List(Of Microsoft.Reporting.WinForms.ReportParameter) From {
                    New Microsoft.Reporting.WinForms.ReportParameter("paramFormName", FORMNAME)
                    }

            Rpt_Rate.LocalReport.DataSources.Add(DATASOURCE)
            Rpt_Rate.LocalReport.SetParameters(paramList)
            Rpt_Rate.RefreshReport()

        Catch ex As Exception
            MessageBox.Show($"{ex.Message} {vbCrLf} {linee}", Application.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try

    End Sub

    Private Sub SILYear_Combo_SelectedIndexChanged(sender As Object, e As EventArgs) Handles SILYear_Combo.SelectedIndexChanged
        If SILYear_Combo.SelectedIndex >= 0 Then
            Lists_SIL(SIL_list, SILYear_Combo.Text)
        End If
    End Sub

    Private Sub SILSeacrh_btn_Click(sender As Object, e As EventArgs) Handles SILSeacrh_btn.Click
        Lists_SIL(SIL_list, SILYear_Combo.Text, SILSearch_txt.Text)
    End Sub

    Private Sub SILSearch_txt_KeyPress(sender As Object, e As KeyPressEventArgs) Handles SILSearch_txt.KeyPress
        If e.KeyChar = ChrW(Keys.Enter) Then
            SILSeacrh_btn.PerformClick()
        End If
    End Sub

    Private Sub Month_LV_MouseDoubleClick(sender As Object, e As MouseEventArgs) Handles Month_LV.MouseDoubleClick
        If Month_LV.FocusedItem Is Nothing Then Exit Sub

        StartProgress(100, 25)
        Try
            Dim bioId As String = Month_LV.FocusedItem.SubItems(1).Tag.ToString()
            Dim selRange As DateTime = Nothing
            If Range_Combo.SelectedIndex >= 0 AndAlso DateTime.TryParse(Range_Combo.Text, selRange) Then
                Laod_13Month(bioId, rpt_13Month, selRange)
            Else
                Laod_13Month(bioId, rpt_13Month)
            End If
        Finally
            EndProgress()
        End Try
    End Sub

    Private Sub SBU_LV_MouseDoubleClick(sender As Object, e As MouseEventArgs) Handles SBU_LV.MouseDoubleClick
        If SBU_LV.FocusedItem Is Nothing Then Exit Sub
        LoadSBU(SBU_LV.FocusedItem.SubItems(4).Tag)
    End Sub

    Private Sub DeducHistory_List_MouseDoubleClick(sender As Object, e As MouseEventArgs) Handles DeducHistory_List.MouseDoubleClick
        If DeducHistory_List.FocusedItem Is Nothing Then Exit Sub
        Dim deduct_id As Integer = DeducHistory_List.FocusedItem.SubItems(1).Tag
        Dim category As String = DeducHistory_List.FocusedItem.SubItems(1).Text
        Dim fullname As String = DeducHistory_List.FocusedItem.SubItems(0).Text
        LoadDeduction(deduct_id, category, fullname)
    End Sub

    Private Sub PaydateNet_ComboB_SelectedIndexChanged(sender As Object, e As EventArgs) Handles PaydateNet_ComboB.SelectedIndexChanged
        LoadNet_AllCompanyBranches()
    End Sub

    Private Sub LoadNet_AllCompanyBranches()
        If PaydateNet_ComboB.SelectedIndex < 0 Then Exit Sub

        ReportV_NetPay.LocalReport.DataSources.Clear()
        StartProgress(100, 10)

        Dim paydatee As String = PaydateNet_ComboB.SelectedItem
        Dim payDateIso As String = CDate(paydatee).ToString("yyyy-MM-dd")

        Try
            Dim dt_NetPay As New DataTable()
            With dt_NetPay
                .Columns.Add("EMP_NO")
                .Columns.Add("FULLNAME")
                .Columns.Add("BASIC")
                .Columns.Add("OVERTIME")
                .Columns.Add("HOLIDAY")
                .Columns.Add("N_DIFF")
                .Columns.Add("TARDINESS")
                .Columns.Add("SSS")
                .Columns.Add("PHIC")
                .Columns.Add("PAGIBIG")
                .Columns.Add("CHARGES_SBU")
                .Columns.Add("NET_PAY")
                .Columns.Add("BRANCH_CODE")
                .Columns.Add("PAYDATE")
                .Columns.Add("PERIOD")
                .Columns.Add("COMPANY")
                .Columns.Add("HO_CATEGORY")
                .Columns.Add("PLUS")
                .Columns.Add("MONTH_13")
                .Columns.Add("ACCOUNT_NO")
                .Columns.Add("CHARGES_MP2")
                .Columns.Add("CHARGES_CA")
                .Columns.Add("CHARGES_ECS")
                .Columns.Add("CHARGES_OTHERS")
                .Columns.Add("LOAN_SSS")
                .Columns.Add("LOAN_PAGIBIG")
                .Columns.Add("WH_TAX")
                .Columns.Add("SIL")
                .Columns.Add("PERF_IN")
                .Columns.Add("SALES_IN")
                .Columns.Add("OTHER_ADDITIONAL")
            End With

            Dim mysqll As String = $"SELECT A.*, B.*, C.*, B.BRANCHCODE AS BRANCH_CODE,
                                        LASTNAME || ', ' || FIRSTNAME || 
                                        CASE WHEN MIDDLENAME IS NOT NULL AND MIDDLENAME <> '' THEN ' ' || LEFT(MIDDLENAME, 1) || '.' ELSE '' END || 
                                        CASE WHEN SUFFIX IS NOT NULL AND SUFFIX <> '' THEN ' ' || SUFFIX ELSE '' END AS FULLNAME 
                                    FROM PAYROLL_PAYOUT A 
                                    INNER JOIN TBL_EMPLOYEE B ON B.BIOMETRICID = A.BIOMETRIC_ID 
                                    LEFT JOIN PAYROLL_CITY_BRANCH C ON C.BRANCHCODE = B.BRANCHCODE
                                    WHERE A.PAYDATE = '{payDateIso}'
                                    ORDER BY B.COMPANY, C.BRANCHNAME, B.HO_CATEGORY, FULLNAME"

            LoadRows_NetPay(mysqll, paydatee, dt_NetPay)

            StepProgress(92)
            Dim rds_DTR As New Microsoft.Reporting.WinForms.ReportDataSource("DataSet2", dt_NetPay)
            ReportV_NetPay.LocalReport.DataSources.Add(rds_DTR)
            ReportV_NetPay.RefreshReport()

            PlusS = Nothing

        Catch ex As Exception
            MessageBox.Show(ex.Message, Application.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Error)
        Finally
            EndProgress()
        End Try
    End Sub

    Private Function Get13MonthLookup_Report(Optional paydatee As DateTime = Nothing) As Dictionary(Of String, Decimal)
        Dim allowMap As New Dictionary(Of String, Decimal)(StringComparer.OrdinalIgnoreCase)
        Dim basicMap As New Dictionary(Of String, Decimal)(StringComparer.OrdinalIgnoreCase)
        Dim lateMap As New Dictionary(Of String, Decimal)(StringComparer.OrdinalIgnoreCase)
        Dim rematicMap As New Dictionary(Of String, Decimal)(StringComparer.OrdinalIgnoreCase)
        Dim allBios As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)

        Dim datee As DateTime = If(paydatee = Nothing, Date.Today, paydatee.Date)
        Dim startDate As DateTime
        Dim endDate As DateTime

        If datee >= New DateTime(datee.Year, 5, 16) AndAlso datee <= New DateTime(datee.Year, 12, 31) Then
            startDate = New DateTime(datee.Year, 5, 1)
            endDate = New DateTime(datee.Year, 11, 30)
        Else
            startDate = New DateTime(datee.Year - 1, 12, 1)
            endDate = New DateTime(datee.Year, 4, 30)
        End If

        Dim starting_date As String = startDate.ToString("yyyy-MM-dd")
        Dim ending_date As String = endDate.ToString("yyyy-MM-dd")

        ' 1. Flat single-table aggregation sa RECORDED_ALLOW_DEDUC (walang mabagal na LEFT JOIN)
        Dim sqlAllow As String = $"SELECT 
                BIO_NO,
                COALESCE(SUM(CASE WHEN CATEGORY = 'ECOLA' THEN AMOUNT ELSE 0 END), 0) +
                COALESCE(SUM(CASE WHEN CATEGORY LIKE '%SIL' THEN AMOUNT ELSE 0 END), 0) +
                COALESCE(SUM(CASE WHEN CATEGORY = 'PERFORMANCE INCENTIVES' THEN AMOUNT ELSE 0 END), 0) AS ALLOW_TOTAL
            FROM RECORDED_ALLOW_DEDUC
            WHERE PAYDATE BETWEEN '{starting_date}' AND '{ending_date}'
              AND (CATEGORY IN ('ECOLA', 'PERFORMANCE INCENTIVES') OR CATEGORY LIKE '%SIL')
            GROUP BY BIO_NO"

        Using ds1 As DataSet = LoadSQL(sqlAllow, "RECORDED_ALLOW_DEDUC")
            If ds1 IsNot Nothing AndAlso ds1.Tables.Count > 0 Then
                For Each dr As DataRow In ds1.Tables(0).Rows
                    If Not IsDBNull(dr("BIO_NO")) Then
                        Dim k As String = dr("BIO_NO").ToString().Trim()
                        allowMap(k) = CDec(dr("ALLOW_TOTAL"))
                        allBios.Add(k)
                    End If
                Next
            End If
        End Using

        ' 2. Flat single-table aggregation sa PAYROLL_PAYOUT
        Dim sqlPayout As String = $"SELECT 
                BIOMETRIC_ID,
                COALESCE(SUM(TOTAL_BASIC), 0) AS BASIC_TOTAL,
                COALESCE(SUM(TOTAL_LATE_UT), 0) AS LATE_TOTAL
            FROM PAYROLL_PAYOUT
            WHERE PAYDATE BETWEEN '{starting_date}' AND '{ending_date}'
            GROUP BY BIOMETRIC_ID"

        Using ds2 As DataSet = LoadSQL(sqlPayout, "PAYROLL_PAYOUT")
            If ds2 IsNot Nothing AndAlso ds2.Tables.Count > 0 Then
                For Each dr As DataRow In ds2.Tables(0).Rows
                    If Not IsDBNull(dr("BIOMETRIC_ID")) Then
                        Dim k As String = dr("BIOMETRIC_ID").ToString().Trim()
                        basicMap(k) = CDec(dr("BASIC_TOTAL"))
                        lateMap(k) = CDec(dr("LATE_TOTAL"))
                        allBios.Add(k)
                    End If
                Next
            End If
        End Using

        If datee = New DateTime(2024, 5, 15) Then
            Using ds3 As DataSet = LoadSQL("SELECT BIO_NO, MAX(COALESCE(AMOUNT, 0)) AS REMATIC_AMT FROM PAYROLL_13MONTH WHERE PAYDATE = '2024-05-15' GROUP BY BIO_NO", "PAYROLL_13MONTH")
                If ds3 IsNot Nothing AndAlso ds3.Tables.Count > 0 Then
                    For Each dr As DataRow In ds3.Tables(0).Rows
                        If Not IsDBNull(dr("BIO_NO")) Then
                            Dim k As String = dr("BIO_NO").ToString().Trim()
                            rematicMap(k) = CDec(dr("REMATIC_AMT"))
                            allBios.Add(k)
                        End If
                    Next
                End If
            End Using
        End If

        Dim lookup As New Dictionary(Of String, Decimal)(StringComparer.OrdinalIgnoreCase)
        For Each k As String In allBios
            Dim aVal As Decimal = 0D : allowMap.TryGetValue(k, aVal)
            Dim bVal As Decimal = 0D : basicMap.TryGetValue(k, bVal)
            Dim lVal As Decimal = 0D : lateMap.TryGetValue(k, lVal)
            Dim rVal As Decimal = 0D : rematicMap.TryGetValue(k, rVal)
            lookup(k) = ((aVal + bVal + rVal) - lVal) / 12D
        Next

        Return lookup
    End Function

    Private Function LoadRows_NetPay(mysql As String, paydatee As String, dataTable As DataTable, Optional plus_ As String = Nothing) As DataTable
        TestingScript_String(mysql)

        Dim linee As String = Nothing
        Dim fullname As String = Nothing

        Dim date_pay As DateTime = Convert.ToDateTime(PaydateNet_ComboB.Text).Date
        Dim period As String = If(IsLastDay(date_pay), "2nd Period", "1st Period")

        Try
            Dim deducLookup As Dictionary(Of String, EmpPaydateSummary) = LoadPaydateAllowDeducLookup(paydatee)
            StepProgress(22)

            Dim is13MonthPaydate As Boolean = (date_pay = New DateTime(Today.Year, 5, 15) OrElse date_pay = New DateTime(Today.Year, 12, 15))
            Dim month13Lookup As Dictionary(Of String, Decimal) = Nothing
            If is13MonthPaydate Then
                month13Lookup = Get13MonthLookup_Report(date_pay)
            End If
            StepProgress(32)

            Using ds As DataSet = LoadSQL(mysql, "PAYROLL_PAYOUT")
                StepProgress(42)
                If ds IsNot Nothing AndAlso ds.Tables.Count > 0 AndAlso ds.Tables(0).Rows.Count > 0 Then
                    Dim rows As DataRowCollection = ds.Tables(0).Rows
                    Dim totalRows As Integer = Math.Max(1, rows.Count)
                    Dim stepInt As Integer = Math.Max(1, totalRows \ 25)
                    Dim rowIdx As Integer = 0
                    Dim payrollStr As String = date_pay.ToString("MMMM dd, yyyy")

                    For Each dr As DataRow In rows
                        With dr
                            linee = "EMP_NO"
                            Dim EMP_NO As String = If(IsDBNull(.Item("EMP_NO")), "", .Item("EMP_NO").ToString())
                            linee = "BIO_NO"
                            Dim BIO_NO As Integer = CInt(.Item("BIOMETRICID"))
                            Dim bioKey As String = BIO_NO.ToString()
                            linee = "ACCOUNTNO"
                            Dim ACCOUNTNO As String = If(IsDBNull(.Item("ACCOUNTNO")), "", .Item("ACCOUNTNO").ToString())

                            linee = "namee"
                            Dim namee As String = .Item("FULLNAME").ToString()
                            fullname = namee
                            linee = "BASIC"
                            Dim BASIC As Double = .Item("TOTAL_BASIC")
                            linee = "OVERTIME"
                            Dim OVERTIME As Decimal = .Item("TOTAL_OVERTIME")
                            linee = "HOLIDAY"
                            Dim HOLIDAY As Decimal = .Item("TOTAL_REGHOLIDAY") + .Item("TOTAL_SPECHOLIDAY")
                            linee = "N_DIFF"
                            Dim N_DIFF As Decimal = .Item("TOTAL_NIGHT_RATE")

                            linee = "CHARGES_LOOKUP"
                            Dim empSum As EmpPaydateSummary = Nothing
                            If Not deducLookup.TryGetValue(bioKey, empSum) Then empSum = New EmpPaydateSummary()

                            linee = "SIL"
                            Dim SIL As Double = CDbl(empSum.SIL)
                            linee = "PERF_IN"
                            Dim PERF_IN As Double = CDbl(empSum.PERF_IN)
                            linee = "SALES_IN"
                            Dim SALES_IN As Double = CDbl(empSum.SALES_IN)
                            linee = "OTHER_ADDTL"
                            Dim OTHER_ADDTL As Double = CDbl(empSum.OTHER_ADDTL)

                            linee = "TARDINESS"
                            Dim TARDINESS As Double = .Item("TOTAL_LATE_UT")
                            linee = "SSS"
                            Dim SSS As Double = .Item("SSS_COMP")
                            linee = "PHIC"
                            Dim PHIC As Double = .Item("PHILHEALTH_COMP")
                            linee = "PAGIBIG"
                            Dim PAGIBIG As Double = .Item("PAGIBIG_COMP")

                            Dim CHARGES_SBU As Decimal = empSum.SBU
                            Dim CHARGES_MP2 As Decimal = empSum.MP2
                            Dim CHARGES_CA As Decimal = empSum.CA
                            Dim CHARGES_ECS As Decimal = empSum.ECS
                            Dim CHARGES_WHTAX As Decimal = empSum.WHTAX
                            Dim LOAN_SSS As Decimal = empSum.SSSLOAN
                            Dim LOAN_PAGIBIG As Decimal = empSum.PAGIBIGLOAN

                            linee = "CHARGES_OTHERS"
                            Dim OVERALL_CHARGES As Decimal = .Item("TOTAL_DEDUCTION")
                            Dim COMBINE_CHARGES As Decimal = CHARGES_SBU + CHARGES_MP2 + CHARGES_CA + CHARGES_ECS + LOAN_SSS + LOAN_PAGIBIG
                            Dim CHARGES_OTHERS As Decimal = If(OVERALL_CHARGES >= COMBINE_CHARGES, OVERALL_CHARGES - COMBINE_CHARGES, 0D)
                            linee = "NET_PAY"
                            Dim NET_PAY As Double = .Item("NET_PAY")

                            linee = "COMPANY"
                            Dim COMPANY As String = If(IsDBNull(.Item("COMPANY")), "", .Item("COMPANY").ToString())
                            linee = "HO_CATEGORY"
                            Dim HO_CATEGORY As String = If(IsDBNull(.Item("HO_CATEGORY")), "", .Item("HO_CATEGORY").ToString())

                            linee = "BRANCH_CODE"
                            Dim BRANCH_CODE As String = Nothing
                            Dim BRANCHNAME As String = Nothing
                            If IsDBNull(.Item("BRANCH_CODE")) OrElse .Item("BRANCH_CODE").Equals("") Then
                                BRANCHNAME = HO_CATEGORY
                            Else
                                BRANCH_CODE = .Item("BRANCH_CODE").ToString()
                                BRANCHNAME = If(IsDBNull(.Item("BRANCHNAME")), "", .Item("BRANCHNAME").ToString())
                            End If

                            If fix_monthly_rate = True Then
                                OVERTIME = 0
                                HOLIDAY = 0
                                TARDINESS = 0
                            End If

                            'Dim isFixMonthly As Boolean = If(IsDBNull(.Item("FIX_MONTHLY_RATE")), False, CBool(.Item("FIX_MONTHLY_RATE")))
                            'If isFixMonthly Then
                            '    OVERTIME = 0
                            '    HOLIDAY = 0
                            '    TARDINESS = 0
                            'End If

                            If BRANCH_CODE = Nothing Then
                                BRANCHNAME = HO_CATEGORY.TrimEnd()
                            End If

                            If COMPANY <> "" Then
                                BRANCHNAME = $"{COMPANY} - {BRANCHNAME}"
                            End If

                            Dim MONTH_13 As Decimal = 0D
                            If is13MonthPaydate AndAlso month13Lookup IsNot Nothing Then
                                month13Lookup.TryGetValue(bioKey, MONTH_13)
                            End If

                            COMPANY = "ALL COMPANY"

                            dataTable.Rows.Add(EMP_NO, namee, BASIC.ToString("n"), OVERTIME.ToString("n"), HOLIDAY.ToString("n"), N_DIFF.ToString("n"),
                                               TARDINESS.ToString("n"), SSS.ToString("n"), PHIC.ToString("n"), PAGIBIG.ToString("n"),
                                               CHARGES_SBU.ToString("n"), NET_PAY.ToString("n"), BRANCHNAME, payrollStr, period, COMPANY,
                                               HO_CATEGORY, plus_, MONTH_13.ToString("n"), ACCOUNTNO, CHARGES_MP2, CHARGES_CA, CHARGES_ECS, CHARGES_OTHERS,
                                               LOAN_SSS, LOAN_PAGIBIG, CHARGES_WHTAX, SIL.ToString("n"), PERF_IN.ToString("n"), SALES_IN.ToString("n"), OTHER_ADDTL.ToString("n"))
                        End With

                        rowIdx += 1
                        If (rowIdx Mod stepInt) = 0 Then StepProgress(42 + CInt((rowIdx * 46.0) / totalRows))
                    Next
                End If
            End Using

            Return dataTable
        Catch ex As Exception
            Console.WriteLine($"{ex.ToString}{vbCrLf}{linee}{vbCrLf}{fullname}")
            MsgBox($"{ex.ToString}{vbCrLf}{linee}{vbCrLf}{fullname}")
        End Try
        Return dataTable
    End Function


    Private Sub Range_Combo_SelectedIndexChanged(sender As Object, e As EventArgs) Handles Range_Combo.SelectedIndexChanged
        If Range_Combo.SelectedIndex < 0 OrElse String.IsNullOrWhiteSpace(Range_Combo.Text) Then Exit Sub

        StartProgress(100, 20)
        Try
            rpt_13Month.Clear()
            Dim selRange As DateTime
            If DateTime.TryParse(Range_Combo.Text, selRange) Then
                Lists_13Month(Month_LV, Month_Search_txt.Text, selRange)
            End If
        Finally
            EndProgress()
        End Try
    End Sub

    Private Sub PopulateDateRange13Month()
        Range_Combo.Items.Clear()
        Dim mysql As String = "SELECT PAYDATE
                                FROM (
                                    SELECT DISTINCT PAYDATE
                                    FROM PAYROLL_PAYOUT
                                    WHERE 
                                        (EXTRACT(MONTH FROM PAYDATE) = 5  AND EXTRACT(DAY FROM PAYDATE) = 15)
                                     OR (EXTRACT(MONTH FROM PAYDATE) = 12 AND EXTRACT(DAY FROM PAYDATE) = 15)

                                    UNION

                                    SELECT
                                        CAST(
                                            (EXTRACT(YEAR FROM CURRENT_DATE) + 1) || '-05-15'
                                            AS DATE
                                        )
                                    FROM RDB$DATABASE
                                    WHERE EXISTS (
                                        SELECT 1
                                        FROM PAYROLL_PAYOUT
                                        WHERE 
                                            EXTRACT(MONTH FROM PAYDATE) = 12
                                            AND EXTRACT(DAY FROM PAYDATE) = 15
                                            AND EXTRACT(YEAR FROM PAYDATE) = EXTRACT(YEAR FROM CURRENT_DATE)
                                    )
                                )
                                ORDER BY 1;"

        Using ds As DataSet = LoadSQL(mysql, "PAYROLL_PAYOUT")
            If ds.Tables(0).Rows.Count > 0 Then
                For Each dr In ds.Tables(0).Rows
                    Range_Combo.Items.Add(CDate(dr.Item("PAYDATE")).ToShortDateString)
                Next
            End If
        End Using

        Dim midYear As Date = New Date(Today.Year, 5, 15)
        Dim thirteenth As Date = New Date(Today.Year, 12, 15)

        If Not Range_Combo.Items.Contains(midYear.ToShortDateString) Then
            If Date.Now <= midYear Then
                Range_Combo.Items.Add(midYear)
            End If
        End If

        If Not Range_Combo.Items.Contains(thirteenth.ToShortDateString) Then
            If Date.Now > midYear Then
                Range_Combo.Items.Add(thirteenth)
            End If
        End If
    End Sub

    Private Sub PrintList_btn_Click(sender As Object, e As EventArgs) Handles PrintList_btn.Click
        If Month_LV.Items.Count > 0 Then
            Dim selRange As DateTime = Nothing
            DateTime.TryParse(Range_Combo.Text, selRange)
            Print_13Month_LIST(selRange)
        End If
    End Sub

    Friend Sub Print_13Month_LIST(Optional range As DateTime = Nothing)
        rpt_13Month.LocalReport.DataSources.Clear()
        Try

            Dim dt As New DataTable()
            With dt
                .Columns.Add("NAME")
                .Columns.Add("AMOUNT")
            End With

            For row = 0 To Month_LV.Items.Count - 1
                dt.Rows.Add(Month_LV.Items(row).SubItems(0).Text, Month_LV.Items(row).SubItems(1).Text)
            Next

            Dim dataSource As New Microsoft.Reporting.WinForms.ReportDataSource("DataSet1", dt)
            rpt_13Month.LocalReport.ReportEmbeddedResource = "WindowsApp1.rpt_PI.rdlc"
            rpt_13Month.LocalReport.DataSources.Add(dataSource)
            rpt_13Month.RefreshReport()

        Catch ex As Exception
            MsgBox(ex.ToString)
        End Try
    End Sub

    Private Sub RateSearch_btn_Click(sender As Object, e As EventArgs) Handles RateSearch_btn.Click
        LoadEmployeeRate(RateSearch_txt.Text)
    End Sub

    Private Sub RateSearch_txt_KeyPress(sender As Object, e As KeyPressEventArgs) Handles RateSearch_txt.KeyPress
        If e.KeyChar = ChrW(Keys.Enter) Then
            RateSearch_btn.PerformClick()
        End If
    End Sub

    Private Sub ComboBox1_SelectedIndexChanged(sender As Object, e As EventArgs) Handles RateCompany_CB.SelectedIndexChanged
        LoadEmployeeRate()
    End Sub

    Private Sub CompanySBU_CB_SelectedIndexChanged(sender As Object, e As EventArgs) Handles CompanySBU_CB.SelectedIndexChanged
        'LoadSBU_Company(CompanySBU_CB.Text)
    End Sub

    Private Sub CompanyDeduct_CB_SelectedIndexChanged(sender As Object, e As EventArgs) Handles CompanyDeduct_CB.SelectedIndexChanged
        Dim conditional As String = $"AND COMPANY = '{CompanyDeduct_CB.Text}'"
        If CompanyDeduct_CB.Text = "PTU REALTY" Then
            conditional = "AND HO_CATEGORY IN ('Construction' , 'Leasing Admin Office')"
        ElseIf CompanyDeduct_CB.Text = "PGC HEAD OFFICE" Then
            conditional = "AND HO_CATEGORY = 'PGC Head Office'"
        ElseIf CompanyDeduct_CB.Text = "ALL" Then
            conditional = "AND COMPANY IS NOT NULL"
        End If

        LoadDeduction_Company(conditional)
    End Sub

    Private Sub btnViewList_Click(sender As Object, e As EventArgs) Handles btnViewList.Click
        LoadSBU_ViewList()
    End Sub

    Private Sub btnDeductionList_Click(sender As Object, e As EventArgs) Handles btnDeductionList.Click
        LoadDEDUCTION_ViewList()
    End Sub

    Friend Sub LoadDEDUCTION_ViewList()
        Rpt_Deduction.LocalReport.DataSources.Clear()
        Dim conditions As String = IIf(cbDeductionStatus.SelectedIndex = 0, "", "WHERE B.EMP_STATUS = 'ACTIVE'")

        Try
            Dim dt As New DataTable()
            With dt
                .Columns.Add("BRANCH")
                .Columns.Add("NAME")
                .Columns.Add("CATEGORY")
                .Columns.Add("DATE_ADDED")
                .Columns.Add("PRINCIPAL")
                .Columns.Add("AMORT")
                .Columns.Add("CREDIT")
                .Columns.Add("PARTIAL")
                .Columns.Add("BALANCE")
                .Columns.Add("FORM_NAME")
            End With

            Dim mysqll As String = $"SELECT
                                        A.BIO_NO,
                                        LASTNAME || ', ' || FIRSTNAME || 
                                        CASE
                                            WHEN MIDDLENAME IS NOT NULL AND MIDDLENAME <> '' THEN ' ' || LEFT(MIDDLENAME, 1) || '.' 
                                            ELSE ''
                                        END || 
                                        CASE 
                                            WHEN SUFFIX IS NOT NULL AND SUFFIX <> '' THEN ' ' || SUFFIX
                                            ELSE ''
                                        END AS FULLNAME,
                                        BRANCHNAME,
                                        COMPANY,
    
                                        A.ID,
                                        A.CATEGORY,
                                        A.DATEE,
                                        PRINCIPAL,
                                        A.AMORT, 
    
                                        CASE 
                                            WHEN CREDIT IS NULL AND BALANCE IS NULL THEN COALESCE(C_SUM, 0)
                                            ELSE COALESCE(C_SUM, 0) + CREDIT 
                                        END AS TOTAL_CREDIT,
     
                                        COALESCE(P_TOTAL, 0) AS TOTAL_PARTIAL,
    
                                        PRINCIPAL - CASE 
                                                        WHEN CREDIT IS NULL AND BALANCE IS NULL THEN COALESCE(C_SUM, 0)
                                                        ELSE COALESCE(C_SUM, 0) + CREDIT + COALESCE(P_TOTAL, 0)
                                                    END AS TOTAL_BALANCE,
                                        A.STATUS
                                    FROM
                                        PAYROLL_DEDUCTION A
                                    INNER JOIN
                                        TBL_EMPLOYEE B ON B.BIOMETRICID = A.BIO_NO
                                    LEFT JOIN
                                        (SELECT BIO_NO, R_DEDUC_ID, COALESCE(SUM(AMOUNT), 0) AS C_SUM
                                         FROM RECORDED_ALLOW_DEDUC
                                         WHERE PAYDATE <> '12/15/2021'
                                         GROUP BY BIO_NO, R_DEDUC_ID) C ON C.BIO_NO = A.BIO_NO AND C.R_DEDUC_ID = A.ID
                                    LEFT JOIN
                                        (SELECT DEDUCT_ID, COALESCE(SUM(AMOUNT), 0) AS P_TOTAL
                                         FROM PARTIAL_PAYMENT
                                         GROUP BY DEDUCT_ID) D ON D.DEDUCT_ID = A.ID
                                    LEFT JOIN 
	                                    PAYROLL_CITY_BRANCH E ON E.BRANCHCODE = B.BRANCHCODE 
                                    {conditions}
                                    GROUP BY 
                                        A.BIO_NO, FULLNAME, BRANCHNAME, COMPANY, A.ID, A.CATEGORY, A.DATEE, CREDIT,
                                        PRINCIPAL, A.AMORT, BALANCE, A.STATUS, C.C_SUM, D.P_TOTAL
                                    ORDER BY FULLNAME ASC;"

            TestingScript_String(mysqll)
            Using dss As DataSet = LoadSQL(mysqll, "TBL_EMPLOYEE")
                If dss.Tables(0).Rows.Count > 0 Then
                    progressBarStart(dss.Tables(0).Rows.Count)
                    For Each dr In dss.Tables(0).Rows
                        With dr

                            Dim company As String = Nothing
                            Dim branch As String = Nothing
                            Dim fullname As String = .Item("FULLNAME")
                            Dim category As String = .Item("CATEGORY")
                            Dim dateAdded As String = CDate(.Item("DATEE")).ToShortDateString
                            Dim principal As Decimal = .Item("PRINCIPAL")
                            Dim amort As Decimal = .Item("AMORT")
                            Dim credit As Decimal = .Item("TOTAL_CREDIT")
                            Dim partialPayment As Decimal = .Item("TOTAL_PARTIAL")
                            Dim balance As Decimal = .Item("TOTAL_BALANCE")

                            If IsDBNull(.Item("BRANCHNAME")) Then
                                branch = "No branch"
                            ElseIf String.IsNullOrEmpty(.Item("BRANCHNAME")) Then
                                branch = "No branch"
                            Else
                                branch = .Item("BRANCHNAME")
                            End If

                            If IsDBNull(.Item("COMPANY")) Then
                                company = "No company"
                            ElseIf String.IsNullOrEmpty(.Item("COMPANY")) Then
                                company = "No company"
                            Else
                                company = .Item("COMPANY")
                            End If

                            If company <> "HEAD OFFICE" Then branch = $"{company} - {branch}"

                            frmMainForm.AppProgressBar.Value += 1

                            dt.Rows.Add(branch, fullname, category, dateAdded, FormatNumber(principal), FormatNumber(amort), FormatNumber(credit), FormatNumber(partialPayment), FormatNumber(balance), $"LIST OF DEDUCTION - {Now}")

                        End With
                    Next
                    progressBarEnd()
                End If
            End Using

            Dim DATASET As New Microsoft.Reporting.WinForms.ReportDataSource("DataSet1", dt)
            Rpt_Deduction.LocalReport.ReportEmbeddedResource = "WindowsApp1.rpt_Deduction_All.rdlc"
            Rpt_Deduction.LocalReport.DataSources.Add(DATASET)
            Rpt_Deduction.RefreshReport()

        Catch ex As Exception
            MsgBox(ex.ToString)
        End Try
    End Sub

    Private Sub PaydateSBU_Combo_SelectedIndexChanged(sender As Object, e As EventArgs) Handles PaydateSBU_Combo.SelectedIndexChanged
        If CompanySBU_CB.Text = Nothing Then
            MsgBox("Please select a Company.", MsgBoxStyle.Exclamation)
        ElseIf PaydateSBU_Combo.Text = Nothing Then
            MsgBox("Please select a Payroll Date.", MsgBoxStyle.Exclamation)
        Else
            LoadSBU_ViewList()
        End If
    End Sub

    Private Sub cbDateEffectivity_SelectedIndexChanged(sender As Object, e As EventArgs) Handles cbDateEffectivity.SelectedIndexChanged
        ReassignmentAppointment_Filter()
    End Sub

    Private Sub cbAction_SelectedIndexChanged(sender As Object, e As EventArgs) Handles cbAction.SelectedIndexChanged
        ReassignmentAppointment_Filter()
    End Sub

    Private Sub ReassignmentAppointment_Filter()
        Dim addCondition As String = ""
        If cbAction.Text <> Nothing Then addCondition = $" AND ACTION_NAME = '{DreadKnight(cbAction.Text)}'"
        If cbDateEffectivity.SelectedItem <> Nothing Then
            Dim DATE_start As DateTime = cbDateEffectivity.Text
            Dim DATE_end As New DateTime(DATE_start.Year, DATE_start.Month, System.DateTime.DaysInMonth(DATE_start.Year, DATE_start.Month))
            addCondition &= $" AND EFFECTIVE_DATE BETWEEN '{DATE_start:yyyy-MM-dd}' AND '{DATE_end:yyyy-MM-dd}'"
        End If
        LoadReassigment(addCondition)
    End Sub

    Private Sub btnSearchReassign_Click(sender As Object, e As EventArgs) Handles btnSearchReassign.Click
        If String.IsNullOrWhiteSpace(txtReassignment.Text) Then
            LoadReassigment()
        Else
            Dim q As String = DreadKnight(txtReassignment.Text.Trim())
            LoadReassigment($" AND UPPER(LASTNAME || ', ' || FIRSTNAME || 
                                    CASE WHEN MIDDLENAME IS NOT NULL AND MIDDLENAME <> '' THEN ' ' || LEFT(MIDDLENAME, 1) || '.' ELSE ''
                                    END || 
                                    CASE WHEN SUFFIX IS NOT NULL AND SUFFIX <> '' THEN ' ' || SUFFIX ELSE ''
                                    END) LIKE UPPER('%{q}%')")
        End If
    End Sub

    Public Sub LoadReassigment(Optional addCondition As String = Nothing)
        rptReassignment.LocalReport.DataSources.Clear()
        StartProgress(100, 15)
        Try
            Dim dt_Reassignment As New DataTable()
            With dt_Reassignment
                .Columns.Add("FULLNAME")
                .Columns.Add("EFFECTIVE_DATE")
                .Columns.Add("EMP_POSITION")
                .Columns.Add("FROM_BRANCH")
                .Columns.Add("TO_BRANCH")
                .Columns.Add("REMARKS")
                .Columns.Add("DATE_CREATED")
                .Columns.Add("ACTION_NAME")
                .Columns.Add("ACTION_STATUS")
            End With

            Dim sql As String = $"Select A.*, lastName || ', ' || FIRSTNAME || 
                                        Case
                                            WHEN MIDDLENAME Is Not NULL And MIDDLENAME <> '' THEN ' ' || LEFT(MIDDLENAME, 1) || '.' 
                                            Else ''
                                        End || 
                                        Case 
                                            WHEN SUFFIX Is Not NULL And SUFFIX <> '' THEN ' ' || SUFFIX
                                            Else ''
                                        End As FULLNAME
                                FROM HR_LETTER A 
                                INNER JOIN TBL_EMPLOYEE B ON B.ID = A.EMP_ID
                                WHERE ACTION_NAME IS NOT NULL {addCondition}
                                ORDER BY A.EFFECTIVE_DATE DESC, FULLNAME ASC"

            TestingScript_String(sql)
            StepProgress(35)

            Using ds As DataSet = LoadSQL(sql, "HR_LETTER")
                If ds IsNot Nothing AndAlso ds.Tables.Count > 0 AndAlso ds.Tables(0).Rows.Count > 0 Then
                    Dim rows As DataRowCollection = ds.Tables(0).Rows
                    Dim totalRows As Integer = Math.Max(1, rows.Count)
                    Dim stepInt As Integer = Math.Max(1, totalRows \ 20)
                    Dim idx As Integer = 0

                    For Each dr As DataRow In rows
                        With dr
                            Dim FULLNAME As String = If(IsDBNull(.Item("FULLNAME")), "", .Item("FULLNAME").ToString())
                            'Dim EFFECTIVE_DATE As String = If(IsDBNull(.Item("EFFECTIVE_DATE")), "", .Item("EFFECTIVE_DATE").ToString())
                            Dim EMP_POSITION As String = If(IsDBNull(.Item("EMP_POSITION")), "", .Item("EMP_POSITION").ToString())
                            Dim FROM_BRANCH As String = If(IsDBNull(.Item("FROM_BRANCH")), "", .Item("FROM_BRANCH").ToString())
                            Dim TO_BRANCH As String = If(IsDBNull(.Item("TO_BRANCH")), "", .Item("TO_BRANCH").ToString())
                            Dim REMARKS As String = If(IsDBNull(.Item("REMARKS")), "", .Item("REMARKS").ToString())
                            'Dim DATE_CREATED As String = If(IsDBNull(.Item("DATE_CREATED")), Nothing, .Item("DATE_CREATED").ToString())
                            Dim ACTION_NAME As String = If(IsDBNull(.Item("ACTION_NAME")), "", .Item("ACTION_NAME").ToString())
                            Dim ACTION_STATUS As String = If(IsDBNull(.Item("ACTION_STATUS")), "", .Item("ACTION_STATUS").ToString())

                            Dim EFFECTIVE_DATE As String = If(IsDBNull(.Item("EFFECTIVE_DATE")), "", CDate(.Item("EFFECTIVE_DATE")).ToString("MM/dd/yyyy"))
                            Dim DATE_CREATED As String = If(IsDBNull(.Item("DATE_CREATED")), "", CDate(.Item("DATE_CREATED")).ToString("MM/dd/yyyy"))

                            dt_Reassignment.Rows.Add(FULLNAME, EFFECTIVE_DATE, EMP_POSITION, FROM_BRANCH, TO_BRANCH, REMARKS, DATE_CREATED, ACTION_NAME, ACTION_STATUS)
                        End With

                        idx += 1
                        If (idx Mod stepInt) = 0 Then StepProgress(35 + CInt((idx * 55.0) / totalRows))
                    Next
                End If
            End Using

            StepProgress(95)
            Dim DATASOURCE As New Microsoft.Reporting.WinForms.ReportDataSource("DataSet1", dt_Reassignment)
            rptReassignment.LocalReport.DataSources.Add(DATASOURCE)
            rptReassignment.RefreshReport()

        Catch ex As Exception
            MessageBox.Show(ex.Message, Application.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Error)
        Finally
            EndProgress()
        End Try
    End Sub

    Private Sub Reports_Tab_SelectedIndexChanged(sender As Object, e As EventArgs) Handles Reports_Tab.SelectedIndexChanged
        LoadActiveReportTab()
    End Sub

    Private Sub txtReassignment_KeyPress(sender As Object, e As KeyPressEventArgs) Handles txtReassignment.KeyPress
        If e.KeyChar = ChrW(Keys.Enter) Then
            btnSearchReassign.PerformClick()
        End If
    End Sub

    Private Sub btnListOfAllowance_Click(sender As Object, e As EventArgs) Handles btnListOfAllowance.Click
        LoadListOfAllowance()
    End Sub

    Private Sub LoadPayoutAdditionalCategories(Optional selectedPaydate As String = "")
        isUpdatingPayoutAddCombo = True
        Try
            Dim previousChoice As String = If(cbPayoutAdd_Category.SelectedItem IsNot Nothing, cbPayoutAdd_Category.SelectedItem.ToString(), "-- ALL --")

            PopulateComboBox(cbPayoutAdd_Category, "CATEGORIES WHERE NAME = 'PAYOUT ADDITIONAL'", "CATEGORY")

            Dim payDate As DateTime
            If DateTime.TryParse(selectedPaydate, payDate) Then
                If payDate.Month = 12 AndAlso payDate.Day = 15 Then
                    Dim bonusCat As String = $"Loyalty & Performance Bonus {payDate.Year}"
                    If Not cbPayoutAdd_Category.Items.Contains(bonusCat) Then cbPayoutAdd_Category.Items.Add(bonusCat)
                End If
                If payDate.Month = 1 AndAlso payDate.Day = 15 Then
                    Dim silCat As String = $"SIL Refund ({payDate.Year - 1})"
                    If Not cbPayoutAdd_Category.Items.Contains(silCat) Then cbPayoutAdd_Category.Items.Add(silCat)
                End If
            End If

            cbPayoutAdd_Category.Items.Insert(0, "-- ALL --")

            Dim idx As Integer = cbPayoutAdd_Category.Items.IndexOf(previousChoice)
            cbPayoutAdd_Category.SelectedIndex = If(idx >= 0, idx, 0)
        Finally
            isUpdatingPayoutAddCombo = False
        End Try
    End Sub

    Private Sub cbPayoutAdd_Paydate_SelectedIndexChanged(sender As Object, e As EventArgs) Handles cbPayoutAdd_Paydate.SelectedIndexChanged
        If cbPayoutAdd_Paydate.SelectedIndex < 0 Then Exit Sub

        LoadPayoutAdditionalCategories(cbPayoutAdd_Paydate.Text)
        isPayoutAddLoaded = True
        LoadPayoutAdditional()
    End Sub

    Private Sub cbPayoutAdd_Category_SelectedIndexChanged(sender As Object, e As EventArgs) Handles cbPayoutAdd_Category.SelectedIndexChanged
        If isUpdatingPayoutAddCombo Then Exit Sub
        If cbPayoutAdd_Paydate.SelectedIndex < 0 Then Exit Sub

        LoadPayoutAdditional()
    End Sub

    Public Sub LoadPayoutAdditional()
        If cbPayoutAdd_Paydate.SelectedIndex < 0 OrElse cbPayoutAdd_Category.SelectedIndex < 0 Then Exit Sub

        Dim payDate As DateTime
        If Not DateTime.TryParse(cbPayoutAdd_Paydate.Text, payDate) Then Exit Sub
        Dim payDateIso As String = payDate.ToString("yyyy-MM-dd")
        Dim selectedCategory As String = cbPayoutAdd_Category.Text.Trim()

        rptPayoutAdditional.LocalReport.DataSources.Clear()
        StartProgress(100, 15)

        Try
            Dim categoryFilter As String = ""
            If selectedCategory = "-- ALL --" Then
                Dim catList As New List(Of String)
                For i As Integer = 1 To cbPayoutAdd_Category.Items.Count - 1
                    Dim itemText As String = cbPayoutAdd_Category.Items(i).ToString().Trim()
                    If itemText <> "" Then catList.Add($"UPPER('{DreadKnight(itemText)}')")
                Next

                If catList.Count > 0 Then
                    categoryFilter = $" AND UPPER(TRIM(A.CATEGORY)) IN ({String.Join(", ", catList)})"
                End If
            Else
                categoryFilter = $" AND UPPER(TRIM(A.CATEGORY)) = UPPER('{DreadKnight(selectedCategory)}')"
            End If

            Dim dt As New DataTable()
            With dt
                .Columns.Add("NAME")
                .Columns.Add("AMOUNT")
                .Columns.Add("BRANCH")
                .Columns.Add("POSITION")
                .Columns.Add("CATEGORY")
            End With

            Dim mysql As String = $"SELECT
                                        A.ID,
                                        A.BIO_NO,
                                        A.AMOUNT,
                                        A.CATEGORY,
                                        C.BRANCHNAME,
                                        B.PHOTO_CATEGORY,
                                        B.BRANCHCODE AS BRANCH_CODE,
                                        B.HO_CATEGORY,
                                        B.COMPANY,
                                        B.EMP_POSITION,
                                        B.LASTNAME || ', ' || B.FIRSTNAME ||
                                        CASE
                                            WHEN B.MIDDLENAME IS NOT NULL AND B.MIDDLENAME <> '' THEN ' ' || LEFT(B.MIDDLENAME, 1) || '.'
                                            ELSE ''
                                        END ||
                                        CASE
                                            WHEN B.SUFFIX IS NOT NULL AND B.SUFFIX <> '' THEN ' ' || B.SUFFIX
                                            ELSE ''
                                        END AS FULLNAME
                                    FROM RECORDED_ALLOW_DEDUC A
                                    INNER JOIN TBL_EMPLOYEE B ON B.BIOMETRICID = A.BIO_NO
                                    LEFT JOIN PAYROLL_CITY_BRANCH C ON C.BRANCHCODE = B.BRANCHCODE
                                    WHERE A.PAYDATE = '{payDateIso}'
                                      AND A.TRANSAC_NAME = 'ALLOWANCE'
                                      AND COALESCE(A.AMOUNT, 0) <> 0
                                      {categoryFilter}
                                      AND NOT EXISTS (
                                          SELECT 1
                                          FROM USER_ACCESSIBILITY UA
                                          WHERE UA.COMPANY = B.COMPANY
                                            AND UA.USERID = {userID}
                                      )
                                    ORDER BY A.CATEGORY, FULLNAME, A.ID;"

            StepProgress(40)
            TestingScript_String(mysql)

            Using ds As DataSet = LoadSQL(mysql, "RECORDED_ALLOW_DEDUC")
                If ds IsNot Nothing AndAlso ds.Tables.Count > 0 AndAlso ds.Tables(0).Rows.Count > 0 Then
                    Dim rows As DataRowCollection = ds.Tables(0).Rows
                    Dim totalRows As Integer = Math.Max(1, rows.Count)
                    Dim stepInt As Integer = Math.Max(1, totalRows \ 20)
                    Dim idx As Integer = 0

                    For Each dr As DataRow In rows
                        Dim fullName As String = If(IsDBNull(dr("FULLNAME")), "", dr("FULLNAME").ToString())
                        Dim amountStr As String = FormatNumber(If(IsDBNull(dr("AMOUNT")), 0D, CDec(dr("AMOUNT"))))
                        Dim categoryName As String = If(IsDBNull(dr("CATEGORY")), "", dr("CATEGORY").ToString())
                        Dim positionName As String = If(IsDBNull(dr("EMP_POSITION")), "", dr("EMP_POSITION").ToString())

                        Dim rawBranchCode As String = If(IsDBNull(dr("BRANCH_CODE")), "", dr("BRANCH_CODE").ToString().Trim())
                        Dim branchName As String = If(IsDBNull(dr("BRANCHNAME")), "", dr("BRANCHNAME").ToString().Trim())
                        Dim company As String = If(IsDBNull(dr("COMPANY")), "", dr("COMPANY").ToString().Trim())
                        Dim hoCategory As String = If(IsDBNull(dr("HO_CATEGORY")), "", dr("HO_CATEGORY").ToString().Trim())
                        Dim photoCategory As String = If(IsDBNull(dr("PHOTO_CATEGORY")), "", dr("PHOTO_CATEGORY").ToString().Trim())

                        Dim displayBranch As String = If(rawBranchCode = "", hoCategory, branchName)

                        If company = "DALTON" Then
                            displayBranch = If(rawBranchCode = "", hoCategory, TitleCase(company) & "-" & branchName)
                        End If

                        If hoCategory = "GHS/P&G UY Admin Office" OrElse hoCategory = "GHS/P&G UY Admin Operation" _
                           OrElse hoCategory.Contains("Dalton") OrElse hoCategory.Contains("Photo") OrElse hoCategory.Contains("PGC") Then
                            displayBranch = hoCategory
                        End If

                        If photoCategory <> "" Then
                            displayBranch = photoCategory
                        End If

                        dt.Rows.Add(fullName, amountStr, displayBranch, positionName, categoryName)

                        idx += 1
                        If (idx Mod stepInt) = 0 Then StepProgress(40 + CInt((idx * 45.0) / totalRows))
                    Next
                Else
                    MsgBox("No records found for the selected paydate and category.", MsgBoxStyle.Information, "Information")
                End If
            End Using

            StepProgress(90)

            Dim titleLabel As String = If(selectedCategory = "-- ALL --", "ALL PAYOUT ADDITIONAL", selectedCategory.ToUpper())
            Dim formName As String = $"LIST OF {titleLabel} - {payDate:MMMM dd, yyyy}"

            Dim paramList As New List(Of Microsoft.Reporting.WinForms.ReportParameter) From {
                New Microsoft.Reporting.WinForms.ReportParameter("paramFormName", formName)
            }

            Dim rds As New Microsoft.Reporting.WinForms.ReportDataSource("DataSet1", dt)
            rptPayoutAdditional.LocalReport.ReportEmbeddedResource = "WindowsApp1.rpt_ListOfAllowance.rdlc"
            rptPayoutAdditional.LocalReport.DataSources.Add(rds)
            rptPayoutAdditional.LocalReport.SetParameters(paramList)
            rptPayoutAdditional.RefreshReport()

        Catch ex As Exception
            MessageBox.Show(ex.Message, Application.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Error)
        Finally
            EndProgress()
        End Try
    End Sub
End Class