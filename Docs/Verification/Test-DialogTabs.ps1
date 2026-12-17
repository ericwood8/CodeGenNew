<#
.SYNOPSIS  Opens the Add New and the Edit dialog of generated screens in a WinUI3 or Uno desktop app and prints the tabs each one shows.
.DESCRIPTION
  Starts the built exe, picks each screen in the navigation menu, presses Add New, reads the visible tab names, cancels, presses the first row's Edit, reads the
  tabs again, cancels, and stops the app. Use it against a scratch copy: it only opens and cancels, it saves nothing. With -Expect, a screen's tabs are compared
  with a list (the Audit tab is on Edit only), and the exit code is 1 when one differs.
.EXAMPLE
  .\Test-DialogTabs.ps1 -Exe C:\scratch\out\App.Uno\bin\Debug\net11.0-desktop\App.Uno.exe -Screens 'Region','Customer Order'
.EXAMPLE
  .\Test-DialogTabs.ps1 -Exe .\App.exe -Screens 'Region' -Expect @{ 'Region' = @{ Add = 'Main, Notes'; Edit = 'Main, Notes, Audit' } }
#>
param(
    [Parameter(Mandatory)][string]$Exe,
    [Parameter(Mandatory)][string[]]$Screens,
    [hashtable]$Expect = @{}
)
Import-Module (Join-Path $PSScriptRoot 'UiAutomation.psm1') -Force
$script:Failed = $false

function Get-Tabs { (Find-Type 'TabItem' | Where-Object { -not $_.Current.IsOffscreen } | ForEach-Object { $_.Current.Name }) -join ', ' }
function Close-Dialog { Invoke-El (Find-Name 'Cancel'); Start-Sleep -Seconds 2 }

try {
    $null = Start-App -Path (Resolve-Path $Exe).Path -TimeoutSeconds 90
    Start-Sleep -Seconds 4
    foreach ($screen in $Screens) {
        $item = Find-Type 'ListItem' | Where-Object { $_.Current.Name -eq $screen } | Select-Object -First 1
        if (-not $item) { throw "No menu item named '$screen'." }
        Select-El $item; Start-Sleep -Seconds 3
        Invoke-El (Find-Name 'Add New'); Start-Sleep -Seconds 3
        $add = Get-Tabs
        Close-Dialog
        Invoke-El (Find-Name 'Edit'); Start-Sleep -Seconds 3
        $edit = Get-Tabs
        Close-Dialog
        "$screen | Add New: $add"
        "$screen | Edit:    $edit"
        if ($Expect.ContainsKey($screen)) {
            Assert-That ($add -eq $Expect[$screen].Add) "$screen Add New tabs are '$($Expect[$screen].Add)'"
            Assert-That ($edit -eq $Expect[$screen].Edit) "$screen Edit tabs are '$($Expect[$screen].Edit)'"
        }
    }
}
catch {
    "ERROR: $($_.Exception.Message)"
    $script:Failed = $true
}
finally { Stop-App }
if ($script:Failed) { exit 1 }
exit 0
