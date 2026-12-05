# End-to-end check of the packaged exe: start it, press "Play demo" through UI Automation
# (no focus change, no mouse), record the /events stream, then quit the app.
param([string]$Exe = "D:\RoundOdds\dist\RoundOdds.exe", [string]$Out = "D:\RoundOdds\tests\e2e_events.txt")
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
Get-Process RoundOdds -ErrorAction SilentlyContinue | Stop-Process -Force
$p = Start-Process $Exe -PassThru
$h = [IntPtr]::Zero
for ($i = 0; $i -lt 40 -and $h -eq [IntPtr]::Zero; $i++) { Start-Sleep -Milliseconds 250; $p.Refresh(); $h = $p.MainWindowHandle }
if ($h -eq [IntPtr]::Zero) { throw "window not found" }

# record the event stream in the background
$job = Start-Job { param($o) curl.exe -sN --max-time 40 http://127.0.0.1:3515/events | Out-File -Encoding utf8 $o } -ArgumentList $Out
Start-Sleep -Seconds 2

$root = [System.Windows.Automation.AutomationElement]::FromHandle($h)
$cond = New-Object System.Windows.Automation.PropertyCondition(
    [System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::Button)
$pressed = $false
foreach ($b in $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $cond)) {
    if ($b.Current.Name -match 'Demo') {
        $b.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); $pressed = $true; break
    }
}
"demo pressed: $pressed"
Wait-Job $job -Timeout 60 | Out-Null
Receive-Job $job | Out-Null
Stop-Process -Id $p.Id -Force
"404 check skipped after exit"
