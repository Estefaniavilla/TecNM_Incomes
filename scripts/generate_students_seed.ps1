Add-Type -AssemblyName System.IO.Compression.FileSystem

$excelFiles = @(
    "C:/Users/Usuario/.gemini/antigravity/brain/0dbfb61d-6959-4e2c-b819-94fc2eb95fa2/.user_uploaded/media_1795490414614_a0bb5ec9.xlsx",
    "C:/Users/Usuario/.gemini/antigravity/brain/0dbfb61d-6959-4e2c-b819-94fc2eb95fa2/.user_uploaded/media_1795493090581_6d7d7622.xlsx",
    "C:/Users/Usuario/.gemini/antigravity/brain/0dbfb61d-6959-4e2c-b819-94fc2eb95fa2/.user_uploaded/media_1795493808177_8a984a3d.xlsx",
    "C:/Users/Usuario/.gemini/antigravity/brain/0dbfb61d-6959-4e2c-b819-94fc2eb95fa2/.user_uploaded/media_1795495526395_a3c63928.xlsx"
)
$outputSql = "scripts/seed_students_registry.sql"

$enc1252 = [System.Text.Encoding]::GetEncoding(1252)
$encUtf8 = [System.Text.Encoding]::UTF8

function Fix-Encoding([string]$text) {
    if ([string]::IsNullOrEmpty($text)) { return "" }
    try {
        if ($text.Contains([char]0x00C3)) {
            $bytes = $enc1252.GetBytes($text)
            $fixed = $encUtf8.GetString($bytes)
            return $fixed
        }
    } catch {}
    return $text
}

# Official TecNM 8 Degree Programs
$carrerasMap = @{
    "64" = "Lic. Informática"
    "65" = "Ing. Mecánica"
    "67" = "Ing. Industrial"
    "68" = "Ing. Electrónica"
    "69" = "Ing. Informática"
    "70" = "Ing. Gestión Emp."
    "71" = "Ing. Energías Renovables"
    "74" = "Ing. Mecatrónica"
}

$seenMatriculas = @{}
$sqlRows = [System.Collections.Generic.List[String]]::new()

foreach ($zipPath in $excelFiles) {
    if (-not (Test-Path $zipPath)) { continue }
    
    $zip = [System.IO.Compression.ZipFile]::OpenRead($zipPath)

    $ssEntry = $zip.GetEntry("xl/sharedStrings.xml")
    $sharedStrings = @()
    if ($ssEntry) {
        $stream = $ssEntry.Open()
        $reader = New-Object System.IO.StreamReader($stream)
        [xml]$ssXml = $reader.ReadToEnd()
        $reader.Close()
        foreach ($si in $ssXml.sst.si) {
            $rawT = $si.InnerText
            $sharedStrings += (Fix-Encoding $rawT)
        }
    }

    $sEntry = $zip.GetEntry("xl/worksheets/sheet1.xml")
    $sStream = $sEntry.Open()
    $sReader = New-Object System.IO.StreamReader($sStream)
    [xml]$sXml = $sReader.ReadToEnd()
    $sReader.Close()
    $zip.Dispose()

    $rows = $sXml.worksheet.sheetData.row

    for ($i = 1; $i -lt $rows.Count; $i++) {
        $r = $rows[$i]
        $cells = @{}
        foreach ($c in $r.c) {
            $col = $c.r -replace '\d+',''
            $val = $c.v
            if ($c.t -eq "s") { $val = $sharedStrings[[int]$val] }
            $cells[$col] = $val
        }

        $mat = if ($cells['A']) { $cells['A'].ToString().Trim() } else { "" }
        if ([string]::IsNullOrWhiteSpace($mat) -or $mat.ToLower() -eq "matricula") { continue }
        if ($seenMatriculas.ContainsKey($mat)) { continue }
        $seenMatriculas[$mat] = $true

        $nom = if ($cells['B']) { $cells['B'].ToString().Trim().Replace("'", "''") } else { "ALUMNO TECNM" }
        $nombres = if ($cells['C']) { $cells['C'].ToString().Trim().Replace("'", "''") } else { $nom }
        
        $sexo = if ($cells['D']) { $cells['D'].ToString().Trim().ToUpper() } else { "" }
        $sexoSql = if ($sexo -eq "M" -or $sexo -eq "F") { "'$sexo'" } else { "NULL" }

        $idCarStr = if ($cells['E']) { $cells['E'].ToString().Trim() } else { "0" }
        $idCarSql = "NULL"
        $carreraNom = "Sin Asignar"
        if ($carrerasMap.ContainsKey($idCarStr)) {
            $idCarSql = "$idCarStr"
            $carreraNom = $carrerasMap[$idCarStr]
        }

        $semStr = if ($cells['F']) { $cells['F'].ToString().Trim() } else { "1" }
        $sem = 1
        [int]::TryParse($semStr, [ref]$sem) | Out-Null
        if ($sem -le 0 -or $sem -gt 30) { $sem = 1 }

        $ctaStr = if ($cells['G']) { $cells['G'].ToString().Trim() } else { "" }
        $cta = 0
        $ctaSql = if ([int]::TryParse($ctaStr, [ref]$cta)) { "$cta" } else { "NULL" }

        $sqlRows.Add("('$mat', '$nom', '$nombres', NULL, $sexoSql, $idCarSql, '$carreraNom', $sem, 'Matutino', $ctaSql, 'Inscrito', false, 0.00)")
    }
}

$sb = New-Object System.Text.StringBuilder
[void]$sb.AppendLine("-- ============================================================================")
[void]$sb.AppendLine("-- SEED: Official TecNM Students Registry (Consolidated Roster)")
[void]$sb.AppendLine("-- Total unique students processed: " + $sqlRows.Count)
[void]$sb.AppendLine("-- ============================================================================")
[void]$sb.AppendLine("INSERT INTO students (student_id, full_name, first_name, last_name, gender, career_id, career_name, semester, shift, internal_account_number, academic_status, has_scholarship, scholarship_percentage)")
[void]$sb.AppendLine("VALUES")

for ($j = 0; $j -lt $sqlRows.Count; $j++) {
    $suffix = if ($j -eq $sqlRows.Count - 1) { "" } else { "," }
    [void]$sb.AppendLine($sqlRows[$j] + $suffix)
}

[void]$sb.AppendLine("ON CONFLICT (student_id) DO UPDATE SET")
[void]$sb.AppendLine("    internal_account_number = COALESCE(EXCLUDED.internal_account_number, students.internal_account_number),")
[void]$sb.AppendLine("    career_id = COALESCE(EXCLUDED.career_id, students.career_id),")
[void]$sb.AppendLine("    career_name = CASE WHEN EXCLUDED.career_id IS NOT NULL THEN EXCLUDED.career_name ELSE students.career_name END,")
[void]$sb.AppendLine("    semester = EXCLUDED.semester;")

[System.IO.File]::WriteAllText($outputSql, $sb.ToString(), [System.Text.Encoding]::UTF8)
Write-Output "Success: $($sqlRows.Count) consolidated students saved to $outputSql"
