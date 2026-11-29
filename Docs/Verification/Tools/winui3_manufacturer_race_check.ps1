param([Parameter(Mandatory)][string]$Exe, [Parameter(Mandatory)][string]$DbFile, [string]$Menu = 'Manufacturer Product')
# Plays the race of the WinUI3 product dialog (ManufacturerNumberTables=ManufacturerProduct) in a generated app over a scratch copy of Schemas/manufacturer_numbers.sql:
# another writer takes the manufacturer and catalog number between the dialog's check and its save, so the unique index refuses the save.
#   python manufacturer_rival_writer.py <sqlite file> seed
#   powershell -File winui3_manufacturer_race_check.ps1 -Exe <app.exe> -DbFile <the same sqlite file>
# The dialog shows the rule's sentence and stays open.
Import-Module C:\Github\CodeGenNew\Docs\Verification\UiAutomation.psm1 -Force -WarningAction Ignore
$ErrorActionPreference = 'Stop'
$taken = 'Another product already has this manufacturer and catalog number.'

Start-App -Path $Exe | Out-Null
try {
    Start-Sleep -Seconds 5
    Select-El (Find-Name $Menu)
    Start-Sleep -Seconds 4
    Invoke-El (@(Find-Type 'Button' | Where-Object { $_.Current.Name -like 'Edit*' })[0])
    Wait-Name 'Save' | Out-Null
    Start-Sleep -Seconds 2
    $box = Find-Type 'Edit' | Where-Object { $_.Current.Name -eq 'Catalog #' } | Select-Object -First 1
    $box.SetFocus()
    Start-Sleep -Milliseconds 500
    Set-Text $box 'RACE1'
    Send-Keys '{TAB}'   # a text box writes its value back when it loses focus
    $rival = Start-Process python -ArgumentList @((Join-Path $PSScriptRoot 'manufacturer_rival_writer.py'), $DbFile, 'SQD', 'RACE1', '6') -PassThru -WindowStyle Hidden
    Start-Sleep -Seconds 1.5
    Invoke-El (Find-Name 'Save')
    $rival.WaitForExit()
    Start-Sleep -Seconds 4
    Assert-That (((List-Names | Select-Object -First 400) -join ' | ').Contains($taken)) 'a pair taken between the check and the save is the rule sentence'
    Assert-That ([bool](Find-Name 'Cancel')) 'the dialog stays open'
    if (Find-Name 'Cancel') { Invoke-El (Find-Name 'Cancel') }
} finally { Stop-App }
if ($script:Failed) { exit 1 }
