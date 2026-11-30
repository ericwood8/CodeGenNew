param([Parameter(Mandatory)][string]$Exe, [string]$Menu = 'Location Stock Ledger')
# Clicks through the stock bar of a location ledger (StockLocationTables) in a generated WinUI3 or Uno (Windows target) app over a scratch copy of Schemas/stock_location.sql, with UI Automation:
#   python stock_location_desktop_seed.py <scratch sqlite file>
#   powershell -File winui3_stock_location_check.ps1 -Exe <app.exe>      (the Uno app needs the API running and API_BASE_URL set)
# Checks that Show stock needs the location, that Stock-take and Low stock answer for it and that Transfer moves what is available to another location and refuses more.
Import-Module C:\Github\CodeGenNew\Docs\Verification\UiAutomation.psm1 -Force -WarningAction Ignore
$ErrorActionPreference = 'Stop'

function Set-Box([string]$name, [string]$value) {
    $box = Find-Name $name
    $box.SetFocus()
    Start-Sleep -Milliseconds 400
    Set-Text $box $value
}

function Press([string]$caption) {
    (Find-Name $caption).SetFocus()   # a text box writes its value back when it loses focus
    Invoke-El (Find-Name $caption)
    Start-Sleep -Seconds 3
    $all = (List-Names | Select-Object -First 600) -join ' | '
    if ($all -match 'Text: ((Give|There|Counted|The |Low:|Nothing|Moved|\d+ available)[^|]*)') { $Matches[1].Trim() } else { $all }
}

Start-App -Path $Exe | Out-Null
try {
    Start-Sleep -Seconds 5
    Select-El (Find-Name $Menu)
    Start-Sleep -Seconds 4
    Set-Box 'Stock item' '1'
    $answer = Press 'Show stock'
    Assert-That ($answer.Contains('Give the location number.')) "the location is asked for ($answer)"
    Set-Box 'Stock location' '1'
    $answer = Press 'Show stock'
    Assert-That ($answer -match '6 available \(10 on hand, 4 reserved\), low') "item 1 has 6 available at location 1 and is low ($answer)"
    Set-Box 'Stock to location' '2'
    Set-Box 'Stock quantity' '7'
    $answer = Press 'Transfer'
    Assert-That ($answer.Contains('The transfer was refused')) "what is held cannot be moved ($answer)"
    Set-Box 'Stock quantity' '5'
    $answer = Press 'Transfer'
    Assert-That ($answer -match 'Moved 5: 1 left, 5 there') "5 move to location 2 ($answer)"
    Set-Box 'Stock counted' '9'
    $answer = Press 'Stock-take'
    Assert-That ($answer -match 'Counted 9 \(\+4\), 5 available') "a count of 9 at location 1 is an adjustment of +4 ($answer)"
    $answer = Press 'Low stock'
    Assert-That ($answer -match 'Low: 1 \(5\)') "item 1 is on the low list of location 1 ($answer)"
} finally { Stop-App }
if ($script:Failed) { exit 1 }
