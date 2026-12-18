Imports System.Collections.Generic
Imports System.Globalization
Imports System.Linq

Module Report_function

    Private Class SummaryPayoutRow
        Public PayoutOrder As Integer
        Public BioId As String = ""
        Public NetPay As Decimal = 0D
        Public Company As String = ""
        Public CompanyTrim As String = ""
        Public PhotoCategory As String = ""
        Public PhotoCategoryTrim As String = ""
        Public HoCategory As String = ""
        Public HoCategoryTrim As String = ""
        Public HoCategoryIsNull As Boolean = True
        Public CommonCategoryTrim As String = ""
        Public CommonCategoryIsNull As Boolean = True
        Public EmpBranchCode As String = ""
        Public EmpBranchCodeTrim As String = ""
        Public EmpBranchIsNull As Boolean = True
        Public BrBranchCode As String = ""
        Public BrBranchCodeTrim As String = ""
        Public BrBranchIsNull As Boolean = True
        Public BranchName As String = ""
        Public BrCategory As String = ""
        Public AddressRaw As String = ""
        Public AddressTrim As String = ""
        Public AddressIsNull As Boolean = True
        Public Fullname As String = ""
    End Class

    Private Class BranchMapRow
        Public BranchCode As String = ""
        Public AddressTrim As String = ""
        Public CategoryTrim As String = ""
        Public CompanyTrim As String = ""
    End Class

    Private Class PercentageRow
        Public Category As String = ""
        Public Dalton As Decimal = 0D
        Public Photo As Decimal = 0D
        Public DavaoP As Decimal = 0D
        Public Perfecom As Decimal = 0D
        Public G3 As Decimal = 0D
        Public Seven11 As Decimal = 0D
        Public ComiToFuji As Decimal = 0D
        Public Household As Decimal = 0D
        Public Leasing As Decimal = 0D

        Public Function GetByColumn(colName As String) As Decimal
            Select Case colName.Trim().ToUpperInvariant()
                Case "DALTON" : Return Dalton
                Case "PHOTO" : Return Photo
                Case "DAVAOP" : Return DavaoP
                Case "PERFECOM" : Return Perfecom
                Case "G3" : Return G3
                Case "SEVEN11" : Return Seven11
                Case "COMI_TO_FUJI" : Return ComiToFuji
                Case "HOUSEHOLD" : Return Household
                Case "LEASING" : Return Leasing
                Case Else : Return 0D
            End Select
        End Function
    End Class

    Private Class SummarySnapshot
        Public PayDateIso As String = ""
        Public Rows As New List(Of SummaryPayoutRow)()
        Public BranchRows As New List(Of BranchMapRow)()
        Public Percentages As New Dictionary(Of String, PercentageRow)(StringComparer.OrdinalIgnoreCase)
    End Class

    Private activeSummarySnapshot As SummarySnapshot = Nothing

    Private Function ParseDec(val As Object) As Decimal
        If val Is Nothing OrElse IsDBNull(val) Then Return 0D
        Dim d As Decimal = 0D
        If Decimal.TryParse(val.ToString().Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, d) Then Return d
        If Decimal.TryParse(val.ToString().Trim(), NumberStyles.Any, CultureInfo.CurrentCulture, d) Then Return d
        Return 0D
    End Function

    Friend Sub BeginSummaryBatch(paydate As String)
        activeSummarySnapshot = BuildSummarySnapshot(paydate)
    End Sub

    Friend Sub EndSummaryBatch()
        activeSummarySnapshot = Nothing
    End Sub

    Private Function GetSnapshot(paydate As String) As SummarySnapshot
        Dim iso As String = CDate(paydate).ToString("yyyy-MM-dd")
        If activeSummarySnapshot IsNot Nothing AndAlso activeSummarySnapshot.PayDateIso = iso Then
            Return activeSummarySnapshot
        End If
        Return BuildSummarySnapshot(paydate)
    End Function

    Private Function BuildSummarySnapshot(paydate As String) As SummarySnapshot
        Dim snap As New SummarySnapshot()
        snap.PayDateIso = CDate(paydate).ToString("yyyy-MM-dd")

        ' 1. Isang query para sa lahat ng Payout rows sa napiling PAYDATE
        Dim sqlPayout As String = $"SELECT
                A.BIOMETRIC_ID,
                COALESCE(A.NET_PAY, 0) AS NET_PAY,
                C.BIOMETRICID,
                C.COMPANY,
                C.PHOTO_CATEGORY,
                C.HO_CATEGORY,
                C.COMMON_CATEGORY,
                C.BRANCHCODE AS EMP_BRANCHCODE,
                B.BRANCHCODE AS BR_BRANCHCODE,
                B.BRANCHNAME,
                B.CATEGORY AS BR_CATEGORY,
                B.ADDRESS AS ADDRESS_,
                C.LASTNAME || ', ' || C.FIRSTNAME ||
                CASE WHEN C.MIDDLENAME IS NOT NULL AND C.MIDDLENAME <> '' THEN ' ' || LEFT(C.MIDDLENAME, 1) || '.' ELSE '' END ||
                CASE WHEN C.SUFFIX IS NOT NULL AND C.SUFFIX <> '' THEN ' ' || C.SUFFIX ELSE '' END AS FULLNAME
            FROM PAYROLL_PAYOUT A
            INNER JOIN TBL_EMPLOYEE C ON C.BIOMETRICID = A.BIOMETRIC_ID
            LEFT JOIN PAYROLL_CITY_BRANCH B ON B.BRANCHCODE = C.BRANCHCODE
            WHERE A.PAYDATE = '{snap.PayDateIso}'"

        Using ds As DataSet = LoadSQL(sqlPayout, "PAYROLL_PAYOUT")
            If ds IsNot Nothing AndAlso ds.Tables.Count > 0 Then
                Dim idx As Integer = 0
                For Each dr As DataRow In ds.Tables(0).Rows
                    Dim r As New SummaryPayoutRow()
                    r.PayoutOrder = idx
                    idx += 1
                    r.BioId = If(IsDBNull(dr("BIOMETRICID")), "", dr("BIOMETRICID").ToString().Trim())
                    r.NetPay = ParseDec(dr("NET_PAY"))

                    r.Company = If(IsDBNull(dr("COMPANY")), "", dr("COMPANY").ToString())
                    r.CompanyTrim = r.Company.Trim()

                    r.PhotoCategory = If(IsDBNull(dr("PHOTO_CATEGORY")), "", dr("PHOTO_CATEGORY").ToString())
                    r.PhotoCategoryTrim = r.PhotoCategory.Trim()

                    r.HoCategoryIsNull = IsDBNull(dr("HO_CATEGORY"))
                    r.HoCategory = If(r.HoCategoryIsNull, "", dr("HO_CATEGORY").ToString())
                    r.HoCategoryTrim = r.HoCategory.Trim()

                    r.CommonCategoryIsNull = IsDBNull(dr("COMMON_CATEGORY"))
                    r.CommonCategoryTrim = If(r.CommonCategoryIsNull, "", dr("COMMON_CATEGORY").ToString().Trim())

                    r.EmpBranchIsNull = IsDBNull(dr("EMP_BRANCHCODE"))
                    r.EmpBranchCode = If(r.EmpBranchIsNull, "", dr("EMP_BRANCHCODE").ToString())
                    r.EmpBranchCodeTrim = r.EmpBranchCode.Trim()

                    r.BrBranchIsNull = IsDBNull(dr("BR_BRANCHCODE"))
                    r.BrBranchCode = If(r.BrBranchIsNull, "", dr("BR_BRANCHCODE").ToString())
                    r.BrBranchCodeTrim = r.BrBranchCode.Trim()

                    r.BranchName = If(IsDBNull(dr("BRANCHNAME")), "", dr("BRANCHNAME").ToString())
                    r.BrCategory = If(IsDBNull(dr("BR_CATEGORY")), "", dr("BR_CATEGORY").ToString())

                    r.AddressIsNull = IsDBNull(dr("ADDRESS_"))
                    r.AddressRaw = If(r.AddressIsNull, "", dr("ADDRESS_").ToString())
                    r.AddressTrim = r.AddressRaw.Trim()

                    r.Fullname = If(IsDBNull(dr("FULLNAME")), "", dr("FULLNAME").ToString())
                    snap.Rows.Add(r)
                Next
            End If
        End Using

        ' 2. Isang maliit na query para sa branch grouping (kapalit ng paulit-ulit na GetList_Branch)
        Dim sqlBranches As String = "SELECT DISTINCT A.BRANCHCODE, A.ADDRESS, A.CATEGORY, B.COMPANY " &
                                    "FROM PAYROLL_CITY_BRANCH A " &
                                    "INNER JOIN TBL_EMPLOYEE B ON A.BRANCHCODE = B.BRANCHCODE " &
                                    "WHERE A.BRANCHCODE IS NOT NULL AND A.ADDRESS IS NOT NULL"
        Using dsB As DataSet = LoadSQL(sqlBranches, "PAYROLL_CITY_BRANCH")
            If dsB IsNot Nothing AndAlso dsB.Tables.Count > 0 Then
                For Each dr As DataRow In dsB.Tables(0).Rows
                    snap.BranchRows.Add(New BranchMapRow With {
                        .BranchCode = dr("BRANCHCODE").ToString().Trim(),
                        .AddressTrim = dr("ADDRESS").ToString().Trim(),
                        .CategoryTrim = If(IsDBNull(dr("CATEGORY")), "", dr("CATEGORY").ToString().Trim()),
                        .CompanyTrim = If(IsDBNull(dr("COMPANY")), "", dr("COMPANY").ToString().Trim())
                    })
                Next
            End If
        End Using

        ' 3. Isang query sa PAYROLL_PERCENTAGEE (~12 rows lang, kapalit ng 6x Get_PGC + Realty queries)
        Using dsP As DataSet = LoadSQL("SELECT * FROM PAYROLL_PERCENTAGEE", "PAYROLL_PERCENTAGEE")
            If dsP IsNot Nothing AndAlso dsP.Tables.Count > 0 Then
                For Each dr As DataRow In dsP.Tables(0).Rows
                    If Not IsDBNull(dr("CATEGORY")) Then
                        Dim catKey As String = dr("CATEGORY").ToString().Trim()
                        If catKey <> "" Then
                            snap.Percentages(catKey) = New PercentageRow With {
                                .Category = catKey,
                                .Dalton = ParseDec(dr("DALTON")),
                                .Photo = ParseDec(dr("PHOTO")),
                                .DavaoP = ParseDec(dr("DAVAOP")),
                                .Perfecom = ParseDec(dr("PERFECOM")),
                                .G3 = ParseDec(dr("G3")),
                                .Seven11 = ParseDec(dr("SEVEN11")),
                                .ComiToFuji = ParseDec(dr("COMI_TO_FUJI")),
                                .Household = ParseDec(dr("HOUSEHOLD")),
                                .Leasing = ParseDec(dr("LEASING"))
                            }
                        End If
                    End If
                Next
            End If
        End Using

        Return snap
    End Function

    Private Function SumByBranchCode(snap As SummarySnapshot, branchCodeTrim As String) As Decimal
        Dim total As Decimal = 0D
        For Each r As SummaryPayoutRow In snap.Rows
            If Not r.EmpBranchIsNull AndAlso String.Equals(r.EmpBranchCodeTrim, branchCodeTrim, StringComparison.Ordinal) Then
                total += r.NetPay
            End If
        Next
        Return total
    End Function

    Private Function SumByHoCategory(snap As SummarySnapshot, hoCatTrim As String) As Decimal
        Dim total As Decimal = 0D
        For Each r As SummaryPayoutRow In snap.Rows
            If Not r.HoCategoryIsNull AndAlso String.Equals(r.HoCategoryTrim, hoCatTrim, StringComparison.Ordinal) Then
                total += r.NetPay
            End If
        Next
        Return total
    End Function

    Friend Function LoadDataTable_GensanJR(paydate As String) As DataTable
        Dim PAYROLL As DateTime = CDate(paydate)
        Dim payrollUpper As String = PAYROLL.ToString("MMMM dd, yyyy").ToUpper()
        Dim info As TextInfo = CultureInfo.InvariantCulture.TextInfo

        Dim dt_PhotoGensanJR As New DataTable()
        With dt_PhotoGensanJR
            .Columns.Add("PAYDATE")
            .Columns.Add("COMPANY")
            .Columns.Add("ADDRESS")
            .Columns.Add("EMAIL_GENSANJR")
            .Columns.Add("WD")
            .Columns.Add("DEP")
            .Columns.Add("TOTAL_AMOUNT")
        End With

        Dim snap As SummarySnapshot = GetSnapshot(paydate)
        Dim filtered = snap.Rows.Where(Function(r) _
            (r.CompanyTrim = "PHOTO" AndAlso (r.PhotoCategoryTrim = "GENSAN PERFECT" OrElse r.PhotoCategoryTrim = "JR PHOTO")) _
            OrElse (Not r.HoCategoryIsNull AndAlso r.HoCategory.StartsWith("Photo", StringComparison.Ordinal))
        ).OrderBy(Function(r) If(r.AddressIsNull, 0, 1)).ThenBy(Function(r) r.AddressTrim, StringComparer.Ordinal).ThenBy(Function(r) r.PayoutOrder).ToList()

        Dim emailCache As New Dictionary(Of String, Decimal)(StringComparer.Ordinal)

        For Each r As SummaryPayoutRow In filtered
            Dim ADDRESS As String = r.AddressRaw
            Dim HO_CATEGORY As String = r.HoCategory
            Dim EMAIL As Decimal = 0D

            If HO_CATEGORY.Contains("Photo") Then
                Dim HO_array As String() = HO_CATEGORY.TrimEnd().Split(New Char() {" "c})
                ADDRESS = $"Admin {HO_array.Last()}"
                Dim cKey As String = "HO|" & r.HoCategoryTrim
                If Not emailCache.TryGetValue(cKey, EMAIL) Then
                    EMAIL = SumByHoCategory(snap, r.HoCategoryTrim)
                    emailCache(cKey) = EMAIL
                End If
            Else
                Dim addrKey As String = ADDRESS.Trim()
                Dim cKey As String = "ADDR|" & addrKey & "|" & r.BrBranchCodeTrim
                If Not emailCache.TryGetValue(cKey, EMAIL) Then
                    Dim branchSet As New HashSet(Of String)(
                        snap.BranchRows.Where(Function(b) b.AddressTrim = addrKey AndAlso (b.CategoryTrim = "GENSAN PERFECT" OrElse b.CategoryTrim = "JR PHOTO")).Select(Function(b) b.BranchCode),
                        StringComparer.Ordinal)

                    If branchSet.Count > 0 Then
                        EMAIL = snap.Rows.Where(Function(x) Not x.EmpBranchIsNull AndAlso x.CompanyTrim = "PHOTO" AndAlso branchSet.Contains(x.EmpBranchCodeTrim)).Sum(Function(x) x.NetPay)
                    Else
                        EMAIL = SumByBranchCode(snap, r.BrBranchCodeTrim)
                    End If
                    emailCache(cKey) = EMAIL
                End If
                ADDRESS = ADDRESS.ToLower()
            End If

            dt_PhotoGensanJR.Rows.Add(payrollUpper, "PHOTO(GENSAN PERFECT/JR PHOTO)",
                                      info.ToTitleCase(ADDRESS), EMAIL.ToString("n"), 0, 0, 0)
        Next

        Return dt_PhotoGensanJR
    End Function

    Friend Function LoadDataTable_DavaoPerfect(paydate As String) As DataTable
        Dim PAYROLL As DateTime = CDate(paydate)
        Dim payrollUpper As String = PAYROLL.ToString("MMMM dd, yyyy").ToUpper()
        Dim info As TextInfo = CultureInfo.InvariantCulture.TextInfo

        Dim dt_PhotoDavao As New DataTable()
        With dt_PhotoDavao
            .Columns.Add("PAYDATE")
            .Columns.Add("COMPANY")
            .Columns.Add("ADDRESS")
            .Columns.Add("EMAIL")
            .Columns.Add("WD")
            .Columns.Add("DEP")
            .Columns.Add("TOTAL_AMOUNT")
        End With

        Dim snap As SummarySnapshot = GetSnapshot(paydate)
        Dim filtered = snap.Rows.Where(Function(r) _
            r.CompanyTrim = "PHOTO" AndAlso r.PhotoCategoryTrim = "DAVAO PERFECT"
        ).OrderBy(Function(r) If(r.AddressIsNull, 0, 1)).ThenBy(Function(r) r.AddressTrim, StringComparer.Ordinal).ThenBy(Function(r) r.PayoutOrder).ToList()

        Dim emailCache As New Dictionary(Of String, Decimal)(StringComparer.Ordinal)

        For Each r As SummaryPayoutRow In filtered
            Dim ADDRESS As String = r.AddressRaw
            Dim addrKey As String = ADDRESS.Trim()
            Dim EMAIL As Decimal = 0D
            Dim cKey As String = "DP|" & addrKey & "|" & r.BrBranchCodeTrim

            If Not emailCache.TryGetValue(cKey, EMAIL) Then
                Dim branchSet As New HashSet(Of String)(
                    snap.BranchRows.Where(Function(b) b.AddressTrim = addrKey AndAlso b.CategoryTrim = "DAVAO PERFECT").Select(Function(b) b.BranchCode),
                    StringComparer.Ordinal)

                If branchSet.Count > 0 Then
                    EMAIL = snap.Rows.Where(Function(x) Not x.EmpBranchIsNull AndAlso x.CompanyTrim = "PHOTO" AndAlso branchSet.Contains(x.EmpBranchCodeTrim)).Sum(Function(x) x.NetPay)
                Else
                    EMAIL = SumByBranchCode(snap, r.BrBranchCodeTrim)
                End If
                emailCache(cKey) = EMAIL
            End If

            dt_PhotoDavao.Rows.Add(payrollUpper, "PHOTO(DAVAO PERFECT)",
                                   info.ToTitleCase(ADDRESS.ToLower()), EMAIL.ToString("n"), 0, 0, 0)
        Next

        Return dt_PhotoDavao
    End Function

    Friend Function LoadDataTable_Dalton(paydate As String) As DataTable
        Dim PAYROLL As DateTime = CDate(paydate)
        Dim payrollUpper As String = PAYROLL.ToString("MMMM dd, yyyy").ToUpper()
        Dim info As TextInfo = CultureInfo.InvariantCulture.TextInfo

        Dim dt_Dalton As New DataTable()
        With dt_Dalton
            .Columns.Add("PAYDATE")
            .Columns.Add("COMPANY")
            .Columns.Add("ADDRESS")
            .Columns.Add("EMAIL")
            .Columns.Add("WD")
            .Columns.Add("DEP")
            .Columns.Add("TOTAL_AMOUNT")
        End With

        Dim snap As SummarySnapshot = GetSnapshot(paydate)
        Dim filtered = snap.Rows.Where(Function(r) _
            r.CompanyTrim = "DALTON" OrElse (Not r.HoCategoryIsNull AndAlso r.HoCategory.StartsWith("Dalton", StringComparison.Ordinal))
        ).OrderBy(Function(r) If(r.AddressIsNull, 0, 1)).ThenBy(Function(r) r.AddressTrim, StringComparer.Ordinal).ThenBy(Function(r) r.PayoutOrder).ToList()

        Dim emailCache As New Dictionary(Of String, Decimal)(StringComparer.Ordinal)

        For Each r As SummaryPayoutRow In filtered
            Dim ADDRESS As String = r.AddressRaw
            Dim HO_CATEGORY As String = r.HoCategory
            Dim EMAIL As Decimal = 0D

            If HO_CATEGORY.Contains("Dalton") Then
                Dim HO_array As String() = HO_CATEGORY.TrimEnd().Split(New Char() {" "c})
                ADDRESS = $"Admin {HO_array.Last()}"
                Dim cKey As String = "HO|" & r.HoCategoryTrim
                If Not emailCache.TryGetValue(cKey, EMAIL) Then
                    EMAIL = SumByHoCategory(snap, r.HoCategoryTrim)
                    emailCache(cKey) = EMAIL
                End If
            Else
                Dim addrKey As String = ADDRESS.Trim()
                Dim cKey As String = "ADDR|" & addrKey & "|" & r.BrBranchCodeTrim
                If Not emailCache.TryGetValue(cKey, EMAIL) Then
                    Dim branchSet As New HashSet(Of String)(
                        snap.BranchRows.Where(Function(b) b.AddressTrim = addrKey AndAlso b.CompanyTrim = "DALTON").Select(Function(b) b.BranchCode),
                        StringComparer.Ordinal)

                    If branchSet.Count > 0 Then
                        EMAIL = snap.Rows.Where(Function(x) Not x.EmpBranchIsNull AndAlso Not x.AddressIsNull AndAlso x.CompanyTrim = "DALTON" AndAlso x.AddressTrim = addrKey AndAlso branchSet.Contains(x.EmpBranchCodeTrim)).Sum(Function(x) x.NetPay)
                    Else
                        EMAIL = SumByBranchCode(snap, r.BrBranchCodeTrim)
                    End If
                    emailCache(cKey) = EMAIL
                End If
                ADDRESS = ADDRESS.ToLower()
            End If

            dt_Dalton.Rows.Add(payrollUpper, "DALTON",
                               info.ToTitleCase(ADDRESS), EMAIL.ToString("n"), 0, 0, 0)
        Next

        Return dt_Dalton
    End Function

    Friend Function LoadDataTable_Perfecom(paydate As String) As DataTable
        Dim PAYROLL As DateTime = CDate(paydate)
        Dim payrollUpper As String = PAYROLL.ToString("MMMM dd, yyyy").ToUpper()
        Dim info As TextInfo = CultureInfo.InvariantCulture.TextInfo

        Dim dt_Perfecom As New DataTable()
        With dt_Perfecom
            .Columns.Add("PAYDATE")
            .Columns.Add("COMPANY")
            .Columns.Add("ADDRESS")
            .Columns.Add("EMAIL")
            .Columns.Add("WD")
            .Columns.Add("DEP")
            .Columns.Add("TOTAL_AMOUNT")
        End With

        Dim snap As SummarySnapshot = GetSnapshot(paydate)
        Dim filtered = snap.Rows.Where(Function(r) _
            r.CompanyTrim = "PERFECOM" OrElse (Not r.HoCategoryIsNull AndAlso r.HoCategory.StartsWith("Perfecom", StringComparison.Ordinal))
        ).OrderBy(Function(r) If(r.AddressIsNull, 0, 1)).ThenBy(Function(r) r.AddressTrim, StringComparer.Ordinal).ThenBy(Function(r) r.PayoutOrder).ToList()

        Dim emailCache As New Dictionary(Of String, Decimal)(StringComparer.Ordinal)

        For Each r As SummaryPayoutRow In filtered
            Dim ADDRESS As String = r.AddressRaw
            Dim HO_CATEGORY As String = r.HoCategory
            Dim EMAIL As Decimal = 0D

            If HO_CATEGORY.Contains("Perfecom") Then
                Dim HO_array As String() = HO_CATEGORY.TrimEnd().Split(New Char() {" "c})
                ADDRESS = $"Admin {HO_array.Last()}"
                Dim cKey As String = "HO|" & r.HoCategoryTrim
                If Not emailCache.TryGetValue(cKey, EMAIL) Then
                    EMAIL = SumByHoCategory(snap, r.HoCategoryTrim)
                    emailCache(cKey) = EMAIL
                End If
            Else
                Dim addrKey As String = ADDRESS.Trim()
                Dim cKey As String = "ADDR|" & addrKey & "|" & r.BrBranchCodeTrim
                If Not emailCache.TryGetValue(cKey, EMAIL) Then
                    Dim branchSet As New HashSet(Of String)(
                        snap.BranchRows.Where(Function(b) b.AddressTrim = addrKey AndAlso b.CompanyTrim = "PERFECOM").Select(Function(b) b.BranchCode),
                        StringComparer.Ordinal)

                    If branchSet.Count > 0 Then
                        EMAIL = snap.Rows.Where(Function(x) Not x.EmpBranchIsNull AndAlso Not x.AddressIsNull AndAlso x.CompanyTrim = "PERFECOM" AndAlso x.AddressTrim = addrKey AndAlso branchSet.Contains(x.EmpBranchCodeTrim)).Sum(Function(x) x.NetPay)
                    Else
                        EMAIL = SumByBranchCode(snap, r.BrBranchCodeTrim)
                    End If
                    emailCache(cKey) = EMAIL
                End If
                ADDRESS = ADDRESS.ToLower()
            End If

            dt_Perfecom.Rows.Add(payrollUpper, "PERFECOM",
                                 info.ToTitleCase(ADDRESS), EMAIL.ToString("n"), 0, 0, 0)
        Next

        Return dt_Perfecom
    End Function

    Friend Function LoadDataTable_PG_UY(paydate As String) As DataTable
        Dim PAYROLL As DateTime = CDate(paydate)
        Dim payrollUpper As String = PAYROLL.ToString("MMMM dd, yyyy").ToUpper()
        Dim info As TextInfo = CultureInfo.InvariantCulture.TextInfo

        Dim dt_PGUY As New DataTable()
        With dt_PGUY
            .Columns.Add("PAYDATE")
            .Columns.Add("COMPANY")
            .Columns.Add("ADDRESS")
            .Columns.Add("EMAIL")
            .Columns.Add("WD")
            .Columns.Add("DEP")
            .Columns.Add("TOTAL_AMOUNT")
        End With

        Dim snap As SummarySnapshot = GetSnapshot(paydate)
        Dim filtered = snap.Rows.Where(Function(r) _
            r.CompanyTrim = "P&G UY" OrElse (Not r.HoCategoryIsNull AndAlso r.HoCategory.StartsWith("GHS/P&G UY", StringComparison.Ordinal))
        ).OrderBy(Function(r) If(r.EmpBranchIsNull, 0, 1)).ThenBy(Function(r) r.EmpBranchCodeTrim, StringComparer.Ordinal).ThenBy(Function(r) r.PayoutOrder).ToList()

        Dim sevenElevenSum As Decimal = snap.Rows.Where(Function(x) Not x.EmpBranchIsNull AndAlso (x.EmpBranchCodeTrim = "711-ROX" OrElse x.EmpBranchCodeTrim = "711-POL")).Sum(Function(x) x.NetPay)
        Dim emailCache As New Dictionary(Of String, Decimal)(StringComparer.Ordinal)

        For Each r As SummaryPayoutRow In filtered
            Dim BRANCHCODE As String = r.BrBranchCodeTrim
            Dim HO_CATEGORY As String = r.HoCategory
            Dim ADDRESS As String = HO_CATEGORY.ToLower()
            Dim EMAIL As Decimal = 0D

            If HO_CATEGORY.Contains("GHS") Then
                ADDRESS = HO_CATEGORY
                Dim cKey As String = "HO|" & r.HoCategoryTrim
                If Not emailCache.TryGetValue(cKey, EMAIL) Then
                    EMAIL = SumByHoCategory(snap, r.HoCategoryTrim)
                    emailCache(cKey) = EMAIL
                End If
            Else
                Dim cKey As String = "BR|" & BRANCHCODE
                If Not emailCache.TryGetValue(cKey, EMAIL) Then
                    EMAIL = SumByBranchCode(snap, BRANCHCODE)
                    emailCache(cKey) = EMAIL
                End If

                If Not HO_CATEGORY.Contains("PGC") AndAlso Not HO_CATEGORY.Contains("GHS") Then
                    ADDRESS = r.BranchName
                    If BRANCHCODE = "711-ROX" OrElse BRANCHCODE = "711-POL" Then
                        EMAIL = sevenElevenSum
                        ADDRESS = "7 Eleven"
                    End If
                End If
            End If

            dt_PGUY.Rows.Add(payrollUpper, "P & G UY SONS/GHS",
                             info.ToTitleCase(ADDRESS), EMAIL.ToString("n"), 0, 0, 0)
        Next

        Return dt_PGUY
    End Function

    Friend Function LoadDataTable_Household(paydate As String) As DataTable
        Dim PAYROLL As DateTime = CDate(paydate)
        Dim info As TextInfo = CultureInfo.InvariantCulture.TextInfo

        Dim dt_Household As New DataTable()
        With dt_Household
            .Columns.Add("PAYDATE")
            .Columns.Add("COMPANY")
            .Columns.Add("ADDRESS")
            .Columns.Add("EMAIL")
            .Columns.Add("WD")
            .Columns.Add("DEP")
            .Columns.Add("TOTAL_AMOUNT")
        End With

        Dim snap As SummarySnapshot = GetSnapshot(paydate)
        Dim empRows = snap.Rows.Where(Function(r) r.BioId = "2788").ToList()
        If empRows.Count > 0 Then
            Dim TOTALS As Decimal = empRows.Last().NetPay * 0.5D
            dt_Household.Rows.Add(PAYROLL.ToString("MMMM dd, yyyy").ToUpper(), "HOUSEHOLD",
                                  info.ToTitleCase("PGC/GENSAN"), TOTALS.ToString("n"), 0, 0, 0)
        End If

        Return dt_Household
    End Function

    Friend Function LoadDataTable_Realty(paydate As String) As DataTable
        Dim PAYROLL As DateTime = CDate(paydate)
        Dim info As TextInfo = CultureInfo.InvariantCulture.TextInfo

        Dim dt_Realty As New DataTable()
        With dt_Realty
            .Columns.Add("PAYDATE")
            .Columns.Add("COMPANY")
            .Columns.Add("ADDRESS")
            .Columns.Add("EMAIL")
            .Columns.Add("WD")
            .Columns.Add("DEP")
            .Columns.Add("TOTAL_AMOUNT")
        End With

        Dim snap As SummarySnapshot = GetSnapshot(paydate)
        Dim TOTALS As Decimal = 0D
        Dim matchedCount As Integer = 0

        For Each r As SummaryPayoutRow In snap.Rows
            If Not r.HoCategoryIsNull AndAlso (r.HoCategoryTrim = "PGC Head Office" OrElse r.HoCategoryTrim = "Construction" OrElse r.HoCategoryTrim = "Leasing Admin Office") Then
                Dim pct As PercentageRow = Nothing
                If Not r.CommonCategoryIsNull AndAlso snap.Percentages.TryGetValue(r.CommonCategoryTrim, pct) Then
                    matchedCount += 1
                    Dim leasingVal As Decimal = pct.Leasing
                    If r.BioId = "2788" Then
                        leasingVal = (50D * leasingVal) / 100D
                    End If
                    TOTALS += r.NetPay * leasingVal
                End If
            End If
        Next

        If matchedCount > 0 Then
            dt_Realty.Rows.Add(PAYROLL.ToString("MMMM dd, yyyy").ToUpper(), "P&G REALTY",
                               info.ToTitleCase("PGC/GENSAN"), TOTALS.ToString("n"), 0, 0, 0)
        End If

        Return dt_Realty
    End Function

    Public Function Get_PGC(column As String, paydate As String) As Double
        Dim snap As SummarySnapshot = GetSnapshot(paydate)
        Dim TOTALS As Decimal = 0D
        Dim G3_tot As Decimal = 0D
        Dim Seven11_tot As Decimal = 0D
        Dim COMI_TO_FUJI_tot As Decimal = 0D
        Dim isComi As Boolean = column.Trim().Equals("COMI_TO_FUJI", StringComparison.OrdinalIgnoreCase)

        For Each r As SummaryPayoutRow In snap.Rows
            If Not r.HoCategoryIsNull AndAlso (r.HoCategoryTrim = "PGC Head Office" OrElse r.HoCategoryTrim = "Construction" OrElse r.HoCategoryTrim = "Leasing Admin Office") Then
                Dim pct As PercentageRow = Nothing
                If Not r.CommonCategoryIsNull AndAlso snap.Percentages.TryGetValue(r.CommonCategoryTrim, pct) Then
                    Dim val As Decimal = pct.GetByColumn(column)
                    If r.BioId = "2788" Then
                        val = (50D * val) / 100D
                    End If

                    If isComi Then
                        If r.BioId = "2788" Then
                            G3_tot += r.NetPay * ((50D * pct.G3) / 100D)
                            Seven11_tot += r.NetPay * ((50D * pct.Seven11) / 100D)
                            COMI_TO_FUJI_tot += r.NetPay * ((50D * pct.ComiToFuji) / 100D)
                        Else
                            G3_tot += r.NetPay * pct.G3
                            Seven11_tot += r.NetPay * pct.Seven11
                            COMI_TO_FUJI_tot += r.NetPay * pct.ComiToFuji
                        End If
                    End If

                    TOTALS += r.NetPay * val
                End If
            End If
        Next

        If isComi Then
            TOTALS = G3_tot + Seven11_tot + COMI_TO_FUJI_tot
        End If

        Return CDbl(TOTALS)
    End Function

    Public Function GetOVERALL_COUNT(COLUMN As String, PAYDATE As String)
        Dim VALUEE As Integer = 0
        Dim payDateIso As String = CDate(PAYDATE).ToString("yyyy-MM-dd")
        Dim mysql As String = $"SELECT COUNT({COLUMN}) AS TOTS FROM PAYROLL_PAYOUT WHERE PAYDATE = '{payDateIso}'"
        Using ds As DataSet = LoadSQL(mysql, "PAYROLL_PAYOUT")
            If ds IsNot Nothing AndAlso ds.Tables.Count > 0 AndAlso ds.Tables(0).Rows.Count > 0 Then
                Dim v = ds.Tables(0).Rows(0)("TOTS")
                VALUEE = If(IsDBNull(v), 0, CInt(v))
            End If
        End Using
        Return VALUEE
    End Function

    Public Function GetOVERALL_SUM(COLUMN As String, PAYDATE As String)
        Dim VALUEE As Decimal = 0D
        Dim payDateIso As String = CDate(PAYDATE).ToString("yyyy-MM-dd")
        Dim mysql As String = $"SELECT COALESCE(SUM({COLUMN}), 0) AS TOTS FROM PAYROLL_PAYOUT WHERE PAYDATE = '{payDateIso}'"
        Using ds As DataSet = LoadSQL(mysql, "PAYROLL_PAYOUT")
            If ds IsNot Nothing AndAlso ds.Tables.Count > 0 AndAlso ds.Tables(0).Rows.Count > 0 Then
                Dim v = ds.Tables(0).Rows(0)("TOTS")
                VALUEE = If(IsDBNull(v), 0D, CDec(v))
            End If
        End Using
        Return VALUEE
    End Function

    Public Function Get13MONTH_TOTAL(PAYDATE As String)
        Dim VALUEE As Decimal = 0D
        Dim payDateIso As String = CDate(PAYDATE).ToString("yyyy-MM-dd")
        Dim mysql As String = $"SELECT COALESCE(SUM(AMOUNT), 0) AS TOTS FROM RECORDED_ALLOW_DEDUC WHERE PAYDATE = '{payDateIso}' AND CATEGORY = '13th Month Pay'"
        Using ds As DataSet = LoadSQL(mysql, "RECORDED_ALLOW_DEDUC")
            If ds IsNot Nothing AndAlso ds.Tables.Count > 0 AndAlso ds.Tables(0).Rows.Count > 0 Then
                Dim v = ds.Tables(0).Rows(0)("TOTS")
                VALUEE = If(IsDBNull(v), 0D, CDec(v))
            End If
        End Using
        Return VALUEE
    End Function

    Public Function Get_PI_ECOLA_SIL_TOTAL(PAYDATE As String)
        Dim VALUEE As Decimal = 0D
        Dim payDateIso As String = CDate(PAYDATE).ToString("yyyy-MM-dd")
        Dim mysql As String = $"SELECT COALESCE(SUM(AMOUNT), 0) AS TOTS FROM RECORDED_ALLOW_DEDUC WHERE PAYDATE = '{payDateIso}' AND TRANSAC_NAME = 'ALLOWANCE' AND CATEGORY <> '13th Month Pay'"
        Using ds As DataSet = LoadSQL(mysql, "RECORDED_ALLOW_DEDUC")
            If ds IsNot Nothing AndAlso ds.Tables.Count > 0 AndAlso ds.Tables(0).Rows.Count > 0 Then
                Dim v = ds.Tables(0).Rows(0)("TOTS")
                VALUEE = If(IsDBNull(v), 0D, CDec(v))
            End If
        End Using
        Return VALUEE
    End Function

    Public Function Get_PI_ECOLA_SIL(BIO_NO As Integer, PAYDATE As String)
        Dim VALUEE As Decimal = 0D
        Dim mysql As String = $"SELECT COALESCE(SUM(AMOUNT), 0) AS TOTS FROM RECORDED_ALLOW_DEDUC WHERE BIO_NO = {BIO_NO} AND PAYDATE = '{PAYDATE}' AND TRANSAC_NAME = 'ALLOWANCE' AND CATEGORY <> '13th Month Pay'"
        Using ds As DataSet = LoadSQL(mysql, "RECORDED_ALLOW_DEDUC")
            If ds IsNot Nothing AndAlso ds.Tables.Count > 0 AndAlso ds.Tables(0).Rows.Count > 0 Then
                VALUEE = CDec(ds.Tables(0).Rows(0)("TOTS"))
            End If
        End Using
        Return VALUEE
    End Function

    Public Function Get_TOTAL_SIL(BIO_NO As Integer, PAYDATE As String)
        Dim VALUEE As Decimal = 0D
        Dim mysql As String = $"SELECT COALESCE(SUM(AMOUNT), 0) AS TOTS FROM RECORDED_ALLOW_DEDUC WHERE BIO_NO = {BIO_NO} AND PAYDATE = '{PAYDATE}' AND TRANSAC_NAME = 'ALLOWANCE' AND CATEGORY = 'SIL'"
        Using ds As DataSet = LoadSQL(mysql, "RECORDED_ALLOW_DEDUC")
            If ds IsNot Nothing AndAlso ds.Tables.Count > 0 AndAlso ds.Tables(0).Rows.Count > 0 Then
                VALUEE = CDec(ds.Tables(0).Rows(0)("TOTS"))
            End If
        End Using
        Return VALUEE
    End Function

    Public Function Get_PERF_IN(BIO_NO As Integer, PAYDATE As String)
        Dim VALUEE As Decimal = 0D
        Dim mysql As String = $"SELECT AMOUNT FROM RECORDED_ALLOW_DEDUC WHERE BIO_NO = {BIO_NO} AND PAYDATE = '{PAYDATE}' AND TRANSAC_NAME = 'ALLOWANCE' AND CATEGORY = 'PERFORMANCE INCENTIVES'"
        Using ds As DataSet = LoadSQL(mysql, "RECORDED_ALLOW_DEDUC")
            If ds IsNot Nothing AndAlso ds.Tables.Count > 0 AndAlso ds.Tables(0).Rows.Count > 0 Then
                Dim v = ds.Tables(0).Rows(0)("AMOUNT")
                VALUEE = If(IsDBNull(v), 0D, CDec(v))
            End If
        End Using
        Return VALUEE
    End Function

    Public Function Get_SALES_IN(BIO_NO As Integer, PAYDATE As String)
        Dim VALUEE As Decimal = 0D
        Dim mysql As String = $"SELECT AMOUNT FROM RECORDED_ALLOW_DEDUC WHERE BIO_NO = {BIO_NO} AND PAYDATE = '{PAYDATE}' AND TRANSAC_NAME = 'ALLOWANCE' AND CATEGORY = 'Sales Incentive'"
        Using ds As DataSet = LoadSQL(mysql, "RECORDED_ALLOW_DEDUC")
            If ds IsNot Nothing AndAlso ds.Tables.Count > 0 AndAlso ds.Tables(0).Rows.Count > 0 Then
                Dim v = ds.Tables(0).Rows(0)("AMOUNT")
                VALUEE = If(IsDBNull(v), 0D, CDec(v))
            End If
        End Using
        Return VALUEE
    End Function

    Public Function Get_OTHER_ADDTL(BIO_NO As Integer, PAYDATE As String)
        Dim VALUEE As Decimal = 0D
        Dim mysql As String = $"SELECT COALESCE(SUM(AMOUNT), 0) AS TOTS FROM RECORDED_ALLOW_DEDUC WHERE BIO_NO = {BIO_NO} AND PAYDATE = '{PAYDATE}' AND TRANSAC_NAME = 'ALLOWANCE' AND CATEGORY NOT IN ('13th Month Pay','Sales Incentive','PERFORMANCE INCENTIVES','SIL')"
        Using ds As DataSet = LoadSQL(mysql, "RECORDED_ALLOW_DEDUC")
            If ds IsNot Nothing AndAlso ds.Tables.Count > 0 AndAlso ds.Tables(0).Rows.Count > 0 Then
                VALUEE = CDec(ds.Tables(0).Rows(0)("TOTS"))
            End If
        End Using
        Return VALUEE
    End Function

    Friend Function Load_Remittance_SSS(paydate As String, str As String) As DataTable
        Dim linee As String = Nothing
        Dim payDateIso As String = CDate(paydate).ToString("yyyy-MM-dd")

        Dim dt_Remittance As New DataTable()
        With dt_Remittance
            .Columns.Add("NAME")
            .Columns.Add("NO")
            .Columns.Add("EE")
            .Columns.Add("ER")
            .Columns.Add("EC")
            .Columns.Add("BRANCH")
        End With

        Try
            Dim mysql As String = $"SELECT A.BIOMETRIC_ID, B.SSSNO, A.SSS_COMP, A.SSS_ER, A.SSS_EC, B.BRANCHCODE, B.COMPANY, B.HO_CATEGORY, B.PHOTO_CATEGORY, C.BRANCHNAME,
                    B.LASTNAME || ', ' || B.FIRSTNAME || 
                    CASE WHEN B.MIDDLENAME IS NOT NULL AND B.MIDDLENAME <> '' THEN ' ' || LEFT(B.MIDDLENAME, 1) || '.' ELSE '' END || 
                    CASE WHEN B.SUFFIX IS NOT NULL AND B.SUFFIX <> '' THEN ' ' || B.SUFFIX ELSE '' END AS FULLNAME 
                    FROM PAYROLL_PAYOUT A 
                    INNER JOIN TBL_EMPLOYEE B ON B.BIOMETRICID = A.BIOMETRIC_ID 
                    LEFT JOIN PAYROLL_CITY_BRANCH C ON C.BRANCHCODE = B.BRANCHCODE 
                    WHERE A.PAYDATE = '{payDateIso}' {str} AND A.SSS_COMP <> 0
                    ORDER BY FULLNAME"

            TestingScript_String(mysql)
            Using ds As DataSet = LoadSQL(mysql, "PAYROLL_PAYOUT")
                If ds IsNot Nothing AndAlso ds.Tables.Count > 0 AndAlso ds.Tables(0).Rows.Count > 0 Then
                    For Each dr As DataRow In ds.Tables(0).Rows
                        Dim FULLNAME As String = If(IsDBNull(dr("FULLNAME")), "", dr("FULLNAME").ToString())
                        Dim sssCompVal As Decimal = If(IsDBNull(dr("SSS_COMP")), 0D, CDec(dr("SSS_COMP")))
                        Dim sssErVal As Decimal = If(IsDBNull(dr("SSS_ER")), 0D, CDec(dr("SSS_ER")))
                        Dim sssEcVal As Decimal = If(IsDBNull(dr("SSS_EC")), 0D, CDec(dr("SSS_EC")))

                        ' Tumawag lang sa fallback computation kung lumang record na walang naka-save na SSS_ER / SSS_EC
                        If sssCompVal = 0D OrElse sssErVal = 0D OrElse sssEcVal = 0D Then
                            Dim monthly_Basic As Decimal = GetMonthly_Basic(dr("BIOMETRIC_ID").ToString(), paydate)
                            Get_SSS(monthly_Basic)
                        End If

                        Dim NOO As String = If(IsDBNull(dr("SSSNO")), "", dr("SSSNO").ToString())
                        Dim EE As String = If(sssCompVal = 0D, SSSEE.ToString(), dr("SSS_COMP").ToString())
                        Dim ER As String = If(sssErVal = 0D, SSSER.ToString(), dr("SSS_ER").ToString())
                        Dim EC As String = If(sssEcVal = 0D, SSSEC.ToString(), dr("SSS_EC").ToString())

                        linee = $"COMPANY -{FULLNAME}"
                        Dim COMPANY As String = If(IsDBNull(dr("COMPANY")), "", dr("COMPANY").ToString())
                        Dim HO_CATEGORY As String = If(IsDBNull(dr("HO_CATEGORY")), "", dr("HO_CATEGORY").ToString())
                        Dim BRANCH_CODE As String

                        If IsDBNull(dr("BRANCHCODE")) OrElse dr("BRANCHCODE").ToString() = "" Then
                            BRANCH_CODE = HO_CATEGORY
                        Else
                            If COMPANY = "DALTON" Then COMPANY = "Dalton"
                            If COMPANY = "PHOTO" Then COMPANY = "Photo"
                            If COMPANY = "PERFECOM" Then COMPANY = "Perfecom"
                            If COMPANY = "P&G UY" Then COMPANY = "P&G Uy"

                            If str = Nothing Then
                                BRANCH_CODE = COMPANY
                            Else
                                BRANCH_CODE = $"{COMPANY} - {dr("BRANCHNAME")}"
                            End If
                        End If

                        If HO_CATEGORY = "GHS/P&G UY Admin Office" OrElse HO_CATEGORY = "GHS/P&G UY Admin Operation" Then
                            BRANCH_CODE = HO_CATEGORY
                        ElseIf HO_CATEGORY.Contains("Dalton") Then
                            BRANCH_CODE = HO_CATEGORY
                        ElseIf HO_CATEGORY.Contains("Photo") OrElse HO_CATEGORY.Contains("PGC") Then
                            BRANCH_CODE = HO_CATEGORY
                        End If

                        dt_Remittance.Rows.Add(FULLNAME, NOO, EE, ER, EC, BRANCH_CODE)
                    Next
                End If
            End Using
        Catch ex As Exception
            MsgBox($"{ex.ToString} {vbCrLf} {linee}")
        End Try

        Return dt_Remittance
    End Function

    Friend Function Load_Loan_Report(paydate As String, str As String, category As String) As DataTable
        Dim payDateIso As String = CDate(paydate).ToString("yyyy-MM-dd")
        Dim dt_Loans As New DataTable()
        With dt_Loans
            .Columns.Add("NAME")
            .Columns.Add("EE")
            .Columns.Add("BRANCH")
        End With

        Dim catFilter As String = If(category = "SSS",
            "UPPER(A.CATEGORY) LIKE '%SSS%'",
            "(UPPER(A.CATEGORY) LIKE '%PAG IBIG%' OR UPPER(A.CATEGORY) LIKE '%PAG-IBIG%')")

        Dim mysql As String = $"SELECT A.AMOUNT, B.BRANCHCODE, B.COMPANY, B.HO_CATEGORY, B.PHOTO_CATEGORY, C.BRANCHNAME,
                    B.LASTNAME || ', ' || B.FIRSTNAME || 
                    CASE WHEN B.MIDDLENAME IS NOT NULL AND B.MIDDLENAME <> '' THEN ' ' || LEFT(B.MIDDLENAME, 1) || '.' ELSE '' END || 
                    CASE WHEN B.SUFFIX IS NOT NULL AND B.SUFFIX <> '' THEN ' ' || B.SUFFIX ELSE '' END AS FULLNAME
                FROM RECORDED_ALLOW_DEDUC A
                INNER JOIN TBL_EMPLOYEE B ON B.BIOMETRICID = A.BIO_NO
                LEFT JOIN PAYROLL_CITY_BRANCH C ON C.BRANCHCODE = B.BRANCHCODE
                WHERE A.PAYDATE = '{payDateIso}' AND A.TRANSAC_NAME = 'DEDUCTION' AND {catFilter} {str}
                ORDER BY FULLNAME"

        Using ds As DataSet = LoadSQL(mysql, "RECORDED_ALLOW_DEDUC")
            If ds IsNot Nothing AndAlso ds.Tables.Count > 0 Then
                For Each dr As DataRow In ds.Tables(0).Rows
                    Dim FULLNAME As String = If(IsDBNull(dr("FULLNAME")), "", dr("FULLNAME").ToString())
                    Dim AMOUNT As String = FormatNumber(dr("AMOUNT"))
                    Dim COMPANY As String = If(IsDBNull(dr("COMPANY")), "", dr("COMPANY").ToString())
                    Dim HO_CATEGORY As String = If(IsDBNull(dr("HO_CATEGORY")), "", dr("HO_CATEGORY").ToString())
                    Dim PHOTO_CATEGORY As String = If(IsDBNull(dr("PHOTO_CATEGORY")), "", dr("PHOTO_CATEGORY").ToString())
                    Dim rawBranch As String = If(IsDBNull(dr("BRANCHCODE")), "", dr("BRANCHCODE").ToString())
                    Dim bName As String = If(IsDBNull(dr("BRANCHNAME")), "", dr("BRANCHNAME").ToString())

                    Dim BRANCH_CODE As String = If(rawBranch = "", HO_CATEGORY, bName)

                    If COMPANY = "DALTON" Then
                        BRANCH_CODE = If(rawBranch = "", HO_CATEGORY, TitleCase(COMPANY) & "-" & bName)
                    End If

                    If HO_CATEGORY = "GHS/P&G UY Admin Office" OrElse HO_CATEGORY = "GHS/P&G UY Admin Operation" Then
                        BRANCH_CODE = HO_CATEGORY
                    ElseIf HO_CATEGORY.Contains("Dalton") Then
                        BRANCH_CODE = HO_CATEGORY
                    ElseIf HO_CATEGORY.Contains("Photo") OrElse HO_CATEGORY.Contains("PGC") Then
                        BRANCH_CODE = HO_CATEGORY
                    End If

                    If PHOTO_CATEGORY <> "" Then
                        BRANCH_CODE = PHOTO_CATEGORY
                    End If

                    dt_Loans.Rows.Add(FULLNAME, AMOUNT, BRANCH_CODE)
                Next
            End If
        End Using

        Return dt_Loans
    End Function

    Friend Function Load_Remittance_Pagibig(paydate As String, str As String) As DataTable
        Dim payDateIso As String = CDate(paydate).ToString("yyyy-MM-dd")
        Dim dt_Remittance As New DataTable()
        With dt_Remittance
            .Columns.Add("NAME")
            .Columns.Add("NO")
            .Columns.Add("EE")
            .Columns.Add("ER")
            .Columns.Add("EC")
            .Columns.Add("BRANCH")
        End With

        Dim mysql As String = $"SELECT A.PAGIBIG_COMP, B.PAGIBIG, B.BRANCHCODE, B.COMPANY, B.HO_CATEGORY, C.BRANCHNAME,
                    B.LASTNAME || ', ' || B.FIRSTNAME || 
                    CASE WHEN B.MIDDLENAME IS NOT NULL AND B.MIDDLENAME <> '' THEN ' ' || LEFT(B.MIDDLENAME, 1) || '.' ELSE '' END || 
                    CASE WHEN B.SUFFIX IS NOT NULL AND B.SUFFIX <> '' THEN ' ' || B.SUFFIX ELSE '' END AS FULLNAME
                FROM PAYROLL_PAYOUT A 
                INNER JOIN TBL_EMPLOYEE B ON B.BIOMETRICID = A.BIOMETRIC_ID   
                LEFT JOIN PAYROLL_CITY_BRANCH C ON C.BRANCHCODE = B.BRANCHCODE     
                WHERE A.PAYDATE = '{payDateIso}' {str} AND A.PAGIBIG_COMP <> 0
                ORDER BY FULLNAME"

        Using ds As DataSet = LoadSQL(mysql, "PAYROLL_PAYOUT")
            If ds IsNot Nothing AndAlso ds.Tables.Count > 0 Then
                For Each dr As DataRow In ds.Tables(0).Rows
                    Dim FULLNAME As String = If(IsDBNull(dr("FULLNAME")), "", dr("FULLNAME").ToString())
                    Dim NOO As String = If(IsDBNull(dr("PAGIBIG")), "", dr("PAGIBIG").ToString())
                    Dim EE As String = dr("PAGIBIG_COMP").ToString()
                    Dim COMPANY As String = If(IsDBNull(dr("COMPANY")), "", dr("COMPANY").ToString())
                    Dim HO_CATEGORY As String = If(IsDBNull(dr("HO_CATEGORY")), "", dr("HO_CATEGORY").ToString())
                    Dim BRANCH_CODE As String

                    If IsDBNull(dr("BRANCHCODE")) OrElse dr("BRANCHCODE").ToString() = "" Then
                        BRANCH_CODE = HO_CATEGORY
                    Else
                        If COMPANY = "DALTON" Then COMPANY = "Dalton"
                        If COMPANY = "PHOTO" Then COMPANY = "Photo"
                        If COMPANY = "PERFECOM" Then COMPANY = "Perfecom"
                        If COMPANY = "P&G UY" Then COMPANY = "P&G Uy"

                        BRANCH_CODE = If(str = Nothing, COMPANY, $"{COMPANY} - {dr("BRANCHNAME")}")
                    End If

                    If HO_CATEGORY = "GHS/P&G UY Admin Office" OrElse HO_CATEGORY = "GHS/P&G UY Admin Operation" Then
                        BRANCH_CODE = HO_CATEGORY
                    ElseIf HO_CATEGORY.Contains("Dalton") Then
                        BRANCH_CODE = HO_CATEGORY
                    ElseIf HO_CATEGORY.Contains("Photo") OrElse HO_CATEGORY.Contains("PGC") Then
                        BRANCH_CODE = HO_CATEGORY
                    End If

                    dt_Remittance.Rows.Add(FULLNAME, NOO, EE, EE, Nothing, BRANCH_CODE)
                Next
            End If
        End Using

        Return dt_Remittance
    End Function

    Friend Function Load_Remittance_PhilHealth(paydate As String, str As String) As DataTable
        Dim payDateIso As String = CDate(paydate).ToString("yyyy-MM-dd")
        Dim dt_Remittance As New DataTable()
        With dt_Remittance
            .Columns.Add("NAME")
            .Columns.Add("NO")
            .Columns.Add("EE")
            .Columns.Add("ER")
            .Columns.Add("EC")
            .Columns.Add("BRANCH")
        End With

        Dim mysql As String = $"SELECT A.PHILHEALTH_COMP, B.PHILHEALTHNO, B.BRANCHCODE, B.COMPANY, B.HO_CATEGORY, C.BRANCHNAME,
                    B.LASTNAME || ', ' || B.FIRSTNAME || 
                    CASE WHEN B.MIDDLENAME IS NOT NULL AND B.MIDDLENAME <> '' THEN ' ' || LEFT(B.MIDDLENAME, 1) || '.' ELSE '' END || 
                    CASE WHEN B.SUFFIX IS NOT NULL AND B.SUFFIX <> '' THEN ' ' || B.SUFFIX ELSE '' END AS FULLNAME
                FROM PAYROLL_PAYOUT A
                INNER JOIN TBL_EMPLOYEE B ON B.BIOMETRICID = A.BIOMETRIC_ID   
                LEFT JOIN PAYROLL_CITY_BRANCH C ON C.BRANCHCODE = B.BRANCHCODE     
                WHERE A.PAYDATE = '{payDateIso}' {str} AND A.PHILHEALTH_COMP <> 0
                ORDER BY FULLNAME"

        Using ds As DataSet = LoadSQL(mysql, "PAYROLL_PAYOUT")
            If ds IsNot Nothing AndAlso ds.Tables.Count > 0 Then
                For Each dr As DataRow In ds.Tables(0).Rows
                    Dim FULLNAME As String = If(IsDBNull(dr("FULLNAME")), "", dr("FULLNAME").ToString())
                    Dim NOO As String = If(IsDBNull(dr("PHILHEALTHNO")), "", dr("PHILHEALTHNO").ToString())
                    Dim EE As String = dr("PHILHEALTH_COMP").ToString()
                    Dim COMPANY As String = If(IsDBNull(dr("COMPANY")), "", dr("COMPANY").ToString())
                    Dim HO_CATEGORY As String = If(IsDBNull(dr("HO_CATEGORY")), "", dr("HO_CATEGORY").ToString())
                    Dim BRANCH_CODE As String

                    If IsDBNull(dr("BRANCHCODE")) OrElse dr("BRANCHCODE").ToString() = "" Then
                        BRANCH_CODE = HO_CATEGORY
                    Else
                        If COMPANY = "DALTON" Then COMPANY = "Dalton"
                        If COMPANY = "PHOTO" Then COMPANY = "Photo"
                        If COMPANY = "PERFECOM" Then COMPANY = "Perfecom"
                        If COMPANY = "P&G UY" Then COMPANY = "P&G Uy"

                        BRANCH_CODE = If(str = Nothing, COMPANY, $"{COMPANY} - {dr("BRANCHNAME")}")
                    End If

                    If HO_CATEGORY = "GHS/P&G UY Admin Office" OrElse HO_CATEGORY = "GHS/P&G UY Admin Operation" Then
                        BRANCH_CODE = HO_CATEGORY
                    ElseIf HO_CATEGORY.Contains("Dalton") Then
                        BRANCH_CODE = HO_CATEGORY
                    ElseIf HO_CATEGORY.Contains("Photo") OrElse HO_CATEGORY.Contains("PGC") Then
                        BRANCH_CODE = HO_CATEGORY
                    End If

                    dt_Remittance.Rows.Add(FULLNAME, NOO, EE, EE, Nothing, BRANCH_CODE)
                Next
            End If
        End Using

        Return dt_Remittance
    End Function

    Public Function GetList_Branch(address As String, str As String) As String
        Dim branch_group As New List(Of String)()
        Dim mysql As String = $"SELECT DISTINCT A.BRANCHCODE AS BRANCH_CODE FROM PAYROLL_CITY_BRANCH A
                                INNER JOIN TBL_EMPLOYEE B ON A.BRANCHCODE = B.BRANCHCODE 
                                WHERE A.ADDRESS = '{address}' AND {str}"
        Using ds As DataSet = LoadSQL(mysql, "PAYROLL_CITY_BRANCH")
            If ds IsNot Nothing AndAlso ds.Tables.Count > 0 Then
                For Each dr As DataRow In ds.Tables(0).Rows
                    branch_group.Add($"'{dr("BRANCH_CODE")}'")
                Next
            End If
        End Using

        Return String.Join(",", branch_group.Distinct())
    End Function

    Friend Function GET_STRING(TABLE As String, column As String, STR As String)
        Dim VALUEE As String = ""
        Dim MYSQL = $"SELECT {column} FROM {TABLE} WHERE {STR}"
        Using ds As DataSet = LoadSQL(MYSQL, TABLE)
            If ds IsNot Nothing AndAlso ds.Tables.Count > 0 AndAlso ds.Tables(0).Rows.Count > 0 Then
                Dim v = ds.Tables(0).Rows(0)(column)
                VALUEE = If(IsDBNull(v), "", v.ToString())
            End If
        End Using
        Return VALUEE
    End Function

    Friend Sub Laod_13Month(bioNo As String, report As Microsoft.Reporting.WinForms.ReportViewer, Optional range As DateTime = Nothing)
        Dim noRemantic As Boolean = True
        Dim datee As DateTime = If(range = Nothing, Date.Today, range.Date)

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

        report.LocalReport.DataSources.Clear()

        Try
            Dim dt As New DataTable()
            With dt
                .Columns.Add("EMP_NAME")
                .Columns.Add("PAYROLL_PERIOD")
                .Columns.Add("NO_OF_DAYS")
                .Columns.Add("BASIC_PAY")
                .Columns.Add("OTHER_INCOME")
                .Columns.Add("REGULAR_PAY")
            End With

            Dim attDays As New Dictionary(Of DateTime, Decimal)()
            Using dsAtt As DataSet = LoadSQL($"SELECT PAYDATE, COALESCE(PRESENT_DAYS, 0) AS PRESENT_DAYS FROM PAYROLL_ATTENDANCE WHERE BIOMETRICID = '{bioNo}' AND PAYDATE BETWEEN '{starting_date}' AND '{ending_date}'", "PAYROLL_ATTENDANCE")
                If dsAtt IsNot Nothing AndAlso dsAtt.Tables.Count > 0 Then
                    For Each r As DataRow In dsAtt.Tables(0).Rows
                        Dim pd As DateTime = CDate(r("PAYDATE")).Date
                        If Not attDays.ContainsKey(pd) Then attDays(pd) = CDec(r("PRESENT_DAYS"))
                    Next
                End If
            End Using

            Dim allowByDate As New Dictionary(Of DateTime, Decimal)()
            Dim sqlAllow As String = $"SELECT PAYDATE,
                    COALESCE(SUM(CASE WHEN CATEGORY = 'ECOLA' THEN AMOUNT ELSE 0 END), 0) +
                    COALESCE(SUM(CASE WHEN CATEGORY LIKE '%SIL' THEN AMOUNT ELSE 0 END), 0) +
                    COALESCE(SUM(CASE WHEN CATEGORY = 'PERFORMANCE INCENTIVES' THEN AMOUNT ELSE 0 END), 0) AS ALLOW_SUM
                FROM RECORDED_ALLOW_DEDUC
                WHERE BIO_NO = '{bioNo}' AND PAYDATE BETWEEN '{starting_date}' AND '{ending_date}'
                  AND (CATEGORY IN ('ECOLA', 'PERFORMANCE INCENTIVES') OR CATEGORY LIKE '%SIL')
                GROUP BY PAYDATE"
            Using dsAllow As DataSet = LoadSQL(sqlAllow, "RECORDED_ALLOW_DEDUC")
                If dsAllow IsNot Nothing AndAlso dsAllow.Tables.Count > 0 Then
                    For Each r As DataRow In dsAllow.Tables(0).Rows
                        allowByDate(CDate(r("PAYDATE")).Date) = CDec(r("ALLOW_SUM"))
                    Next
                End If
            End Using

            Dim fromRematic As Decimal = 0D
            If datee = New DateTime(2024, 5, 15) Then
                fromRematic = GetData_Decimal("AMOUNT", $"PAYROLL_13MONTH WHERE BIO_NO = '{bioNo}' AND PAYDATE = '2024-05-15'")
            End If

            Dim mysql As String = $"SELECT B.PAYDATE, COALESCE(B.TOTAL_BASIC, 0) AS TOTAL_BASIC, COALESCE(B.TOTAL_LATE_UT, 0) AS TOTAL_LATE_UT,
                                A.LASTNAME || ', ' || A.FIRSTNAME || 
                                CASE WHEN A.MIDDLENAME IS NOT NULL AND A.MIDDLENAME <> '' THEN ' ' || LEFT(A.MIDDLENAME, 1) || '.' ELSE '' END || 
                                CASE WHEN A.SUFFIX IS NOT NULL AND A.SUFFIX <> '' THEN ' ' || A.SUFFIX ELSE '' END AS FULLNAME
                                FROM TBL_EMPLOYEE A
                                INNER JOIN PAYROLL_PAYOUT B ON B.BIOMETRIC_ID = A.BIOMETRICID
                                WHERE A.BIOMETRICID = '{bioNo}' AND B.PAYDATE BETWEEN '{starting_date}' AND '{ending_date}'
                                ORDER BY B.PAYDATE ASC"

            Using ds As DataSet = LoadSQL(mysql, "TBL_EMPLOYEE")
                If ds IsNot Nothing AndAlso ds.Tables.Count > 0 Then
                    For Each dr As DataRow In ds.Tables(0).Rows
                        Dim FULLNAME As String = dr("FULLNAME").ToString()
                        Dim pd As DateTime = CDate(dr("PAYDATE")).Date
                        Dim NO_OF_DAYS As Decimal = 0D : attDays.TryGetValue(pd, NO_OF_DAYS)
                        Dim allowSum As Decimal = 0D : allowByDate.TryGetValue(pd, allowSum)
                        Dim tOTAL_BASIC As Decimal = CDec(dr("TOTAL_BASIC"))
                        Dim tOTAL_LATE_UT As Decimal = CDec(dr("TOTAL_LATE_UT"))

                        Dim OTHER_INCOME As Decimal = allowSum - tOTAL_LATE_UT
                        Dim TOTALS As Decimal = tOTAL_BASIC + OTHER_INCOME

                        If datee = New DateTime(2024, 5, 15) AndAlso fromRematic <> 0D AndAlso noRemantic Then
                            dt.Rows.Add(FULLNAME, "Dec. to Feb. 2024", "-", "-", "-", fromRematic.ToString("N"))
                            noRemantic = False
                        End If

                        dt.Rows.Add(FULLNAME, pd.ToString("MMMM dd, yyyy"), NO_OF_DAYS, tOTAL_BASIC.ToString("N"), OTHER_INCOME.ToString("N"), TOTALS.ToString("N"))
                    Next
                End If
            End Using

            Dim dataSource As New Microsoft.Reporting.WinForms.ReportDataSource("DataSet1", dt)
            report.LocalReport.ReportEmbeddedResource = "WindowsApp1.rpt_13Month.rdlc"
            report.LocalReport.DataSources.Add(dataSource)
            report.RefreshReport()

        Catch ex As Exception
            MsgBox(ex.ToString)
        End Try
    End Sub

End Module