# Checks the language switch: click the header link through UI Automation, the app restarts in the other language.
param([string]$Exe = "D:\RoundOdds\src\RoundOdds\bin\Release\net8.0-windows\RoundOdds.exe")
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
function Get-Buttons($h) {
    $root = [System.Windows.Automation.AutomationElement]::FromHandle($h)
    $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition) |
        ForEach-Object { $_.Current.Name } | Where-Object { $_ }
}
function Wait-Window {
    for ($i = 0; $i -lt 60; $i++) {
        Start-Sleep -Milliseconds 250
        $p = Get-Process RoundOdds -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
        if ($p) { return $p }
    }
    throw "no window"
}
Get-Process RoundOdds -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Process $Exe | Out-Null
$p = Wait-Window
$names = Get-Buttons $p.MainWindowHandle
"before: " + (($names | Where-Object { $_ -match 'demo|^T.{1,3}rk|English' }) -join ' | ')
$root = [System.Windows.Automation.AutomationElement]::FromHandle($p.MainWindowHandle)
$link = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition) |
    Where-Object { $_.Current.Name -match '^(English|T.{1,3}rk.{1,3}e)$' } | Select-Object -First 1
$pat = $null
if ($link.TryGetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern, [ref]$pat)) { $pat.Invoke() }
else { $link.GetCurrentPattern([System.Windows.Automation.LegacyIAccessiblePattern]::Pattern).DoDefaultAction() }
Start-Sleep -Seconds 3
$old = $p.Id
for ($i = 0; $i -lt 40; $i++) {
    $q = Get-Process RoundOdds -ErrorAction SilentlyContinue | Where-Object { $_.Id -ne $old -and $_.MainWindowHandle -ne 0 } | Select-Object -First 1
    if ($q) { break }; Start-Sleep -Milliseconds 250
}
if (-not $q) { "after: no new window"; Get-Process RoundOdds -ErrorAction SilentlyContinue | Format-Table Id, MainWindowTitle; exit 1 }
$names = Get-Buttons $q.MainWindowHandle
"after:  " + (($names | Where-Object { $_ -match 'demo|^T.{1,3}rk|English' }) -join ' | ')
$ok = (curl.exe -s http://127.0.0.1:3515/state) -match 'status'
"server after restart: $ok"
Get-Process RoundOdds -ErrorAction SilentlyContinue | Stop-Process -Force
