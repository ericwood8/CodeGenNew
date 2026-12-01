param([Parameter(Mandatory)][string]$Exe, [string]$Menu = 'Category', [string]$Name = 'Harness child', [switch]$Loop)
# Clicks through the tree view of a list (TreeTables) in a generated WinUI3 app over a scratch SQLite copy of Schemas/trees.sql, with UI Automation:
#   powershell -File winui3_tree_check.ps1 -Exe <app.exe> [-Loop]
# -Loop (WinUI3, whose repository makes the checks): also checks that a row put under its own child is refused.
# Checks that Tree view shows the branches and closes and opens them, that Add child opens the new-row dialog with the picked row as the parent and saves under it, and that the row is then in the tree.
Import-Module C:\Github\CodeGenNew\Docs\Verification\UiAutomation.psm1 -Force -WarningAction Ignore
$ErrorActionPreference = 'Stop'

function Get-Shown($Scope) { (List-Names $Scope | Select-Object -First 800) -join ' | ' }

Start-App -Path $Exe | Out-Null
try {
    Start-Sleep -Seconds 5
    Select-El (Find-Name $Menu)
    Start-Sleep -Seconds 4
    Invoke-El (Find-Name 'Tree view')
    Start-Sleep -Seconds 3
    $shown = Get-Shown
    Assert-That ($shown.Contains('Collapse Hardware') -and $shown.Contains('Add child of Tools')) "the tree view lists the branches ($shown)"
    Assert-That (-not $shown.Contains('Add child of Hammers')) 'a row at the deepest level offers no Add child'
    Invoke-El (Find-Name 'Collapse all')
    Start-Sleep -Seconds 2
    $shown = Get-Shown
    Assert-That ($shown.Contains('Expand Hardware') -and -not $shown.Contains('Add child of Tools')) "Collapse all leaves the roots ($shown)"
    Invoke-El (Find-Name 'Expand all')
    Start-Sleep -Seconds 2
    Invoke-El (Find-Name 'Add child of Tools')
    Start-Sleep -Seconds 4
    $title = Find-Name "Add $Menu"
    Assert-That ($null -ne $title) 'Add child opens the new-row dialog'
    $parent = Find-Name 'Parent Category'
    $picked = ($parent.GetCurrentPattern([System.Windows.Automation.SelectionPattern]::Pattern).Current.GetSelection() | ForEach-Object { (List-Names $_) -join ' ' }) -join ' '
    Assert-That ($picked.Contains('Tools')) "the picked row is the parent ($picked)"
    # the list's search box has the same name, so the dialog's box is the first text box after the dialog's title
    $box = (Find-Type Edit) | Where-Object { $_.Current.Name -eq 'Name' } | Select-Object -First 1
    if (-not $box) { Write-Output "no Name box: $((Get-Shown))"; throw 'no Name box' }
    $box.SetFocus()
    Start-Sleep -Milliseconds 400
    Set-Text $box $Name
    $number = (Find-Type Spinner) | Where-Object { $_.Current.Name -eq 'Sort Order' } | Select-Object -First 1
    if ($number) { $number.GetCurrentPattern([System.Windows.Automation.RangeValuePattern]::Pattern).SetValue(5) }   # a required number of Category
    $save = Find-Name 'Save'
    $save.SetFocus()
    Invoke-El $save
    Start-Sleep -Seconds 4
    $open = Find-Name "Add $Menu"
    Assert-That ($null -eq $open) "the new row is saved and the dialog closes ($(if ($open) { Get-Shown }))"
    if ($open) { throw 'the dialog is still open' }   # a second dialog over it would end the app
    Invoke-El (Find-Name 'Tree view')
    Start-Sleep -Seconds 3
    $shown = Get-Shown
    Assert-That ($shown.Contains("Add child of $Name") -or $shown.Contains($Name)) "the new row is in the tree ($shown)"
    Invoke-El (Find-Name 'Close')
    if ($Loop) {
        # the first row is Hardware: putting it under its own child Tools is refused (WinUI3 writes to the database itself)
        Start-Sleep -Seconds 2
        $row = Find-Type ListItem | Where-Object { (Find-Type Text $_ | Select-Object -First 1).Current.Name -eq 'Hardware' } | Select-Object -First 1
        Invoke-El (Find-Name 'Edit' $row)
        Start-Sleep -Seconds 4
        $parent = Find-Name 'Parent Category'
        Expand-El $parent
        Start-Sleep -Seconds 2
        $item = Find-Type ListItem $parent | Where-Object { (List-Names $_) -match ': Tools$' } | Select-Object -First 1
        Assert-That ($null -ne $item) "the drop-down lists Tools ($((Find-Type ListItem $parent | ForEach-Object { (List-Names $_) -join ' ' }) -join '; '))"
        Select-El $item
        Start-Sleep -Seconds 1
        $picked = ($parent.GetCurrentPattern([System.Windows.Automation.SelectionPattern]::Pattern).Current.GetSelection() | ForEach-Object { (List-Names $_) -join ' ' }) -join ' '
        Assert-That ($picked.Contains('Tools')) "Tools is picked ($picked)"
        $parent.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Collapse()
        Start-Sleep -Seconds 1
        $save = Find-Name 'Save'
        $save.SetFocus()
        Invoke-El $save
        Start-Sleep -Seconds 4
        $shown = Get-Shown
        Assert-That ($shown.Contains('descendants')) "a row under its own child is refused ($shown)"
        Invoke-El (Find-Name 'Cancel')
    }
} finally { Stop-App }
if ($script:Failed) { exit 1 }
