param([Parameter(Mandatory)][string]$Exe, [string]$Menu = 'Shipment')
# Clicks through the shipping boxes of a shipment list (ShipmentTables) in a generated WinUI3 app over a scratch SQLite copy of Schemas/shipments.sql, with UI Automation:
#   powershell -File winui3_shipment_check.ps1 -Exe <app.exe>
# Checks that Open lines lists what is on no shipment, that Ship open lines needs a carrier and then makes a shipment, and that Track says when the carrier has no tracking number.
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
    if ($all -match 'Text: ((Give|There|Order|Shipment \d|No tracking|Every|A line|The order)[^|]*)') { $Matches[1].Trim() } else { $all }
}

Start-App -Path $Exe | Out-Null
try {
    Start-Sleep -Seconds 5
    Select-El (Find-Name $Menu)
    Start-Sleep -Seconds 4
    Invoke-El (Find-Name 'Shipping')
    Start-Sleep -Seconds 2
    $answer = Press 'Open lines'
    Assert-That ($answer.Contains('Give the order number.')) "the order is asked for ($answer)"
    Set-Box 'Shipping order' '1'
    $answer = Press 'Open lines'
    Assert-That ($answer -match 'Order 1 \(placed\): Anvil 10, Bellows 4') "the open lines of order 1 are listed ($answer)"
    $answer = Press 'Ship open lines'
    Assert-That ($answer.Contains('Give the carrier')) "the carrier is needed ($answer)"
    Set-Box 'Shipping carrier' 'UPS'
    $answer = Press 'Ship open lines'
    Assert-That ($answer -match 'Shipment 1 made') "a shipment of the open lines is made ($answer)"
    $answer = Press 'Open lines'
    Assert-That ($answer.Contains('nothing left to ship')) "nothing is left ($answer)"
    $answer = Press 'Track'
    Assert-That ($answer.Contains('No tracking page is known for it.')) "a shipment without a tracking number has no page ($answer)"
} finally { Stop-App }
if ($script:Failed) { exit 1 }
