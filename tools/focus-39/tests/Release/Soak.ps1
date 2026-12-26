#requires -Version 7.0
# Measure an offscreen player with an isolated profile and desktop effects disabled.
# Charge readings describe the entire laptop. -RunTimer exercises the real Start button.
# For a battery trial, unplug before launch and keep other workloads consistent.
param(
    [string]$Build = 'dist/windows',
    [ValidateRange(1,86400)][int]$Seconds = 300,
    [ValidateRange(1,3600)][int]$SampleSeconds = 15,
    [switch]$RunTimer
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
if ($RunTimer) {
    if ($Seconds -gt 1440) { throw 'Keep the timed trial under 25 minutes to avoid the end-of-session bell.' }
    Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
}

function Get-FocusSample([Diagnostics.Process]$Player) {
    $Player.Refresh()
    if ($Player.HasExited) { throw "Player exited during the trial with code $($Player.ExitCode)" }
    $power = [Windows.Forms.SystemInformation]::PowerStatus
    $line = $power.PowerLineStatus.ToString()
    $state = $power.BatteryChargeStatus
    $charge = $null
    if ($state -eq 'Unknown' -or $state.HasFlag([Windows.Forms.BatteryChargeStatus]::NoSystemBattery)) {
        $mode = "$line ($state)"
    } else {
        $charge = [math]::Round(100 * $power.BatteryLifePercent)
        $mode = if ($line -eq 'Offline') { 'Discharging' }
                elseif ($line -eq 'Online' -and $state.HasFlag([Windows.Forms.BatteryChargeStatus]::Charging)) { 'AC charging' }
                elseif ($line -eq 'Online') { 'AC' } else { 'Unknown' }
    }
    [pscustomobject]@{
        Cpu = $Player.TotalProcessorTime.TotalMilliseconds
        PrivateMiB = [math]::Round($Player.PrivateMemorySize64 / 1MB, 2)
        Handles = $Player.HandleCount
        Power = $mode
        Charge = $charge
    }
}

$exe = (Resolve-Path -LiteralPath (Join-Path $Build 'Focus39.exe')).Path
$version = [Diagnostics.FileVersionInfo]::GetVersionInfo($exe).ProductVersion
$info = [Diagnostics.ProcessStartInfo]::new($exe)
$info.UseShellExecute = $false
$info.WindowStyle = [Diagnostics.ProcessWindowStyle]::Hidden
$info.Environment['FOCUS39_BENCHMARK'] = '1'
$created = $false
$ready = [Threading.EventWaitHandle]::new($false, [Threading.EventResetMode]::AutoReset, 'Local\Focus39_Measured', [ref]$created)
$player = $null
$trialError = $null
try {
    if (!$created) { throw 'Another Focus 39 benchmark is running.' }
    $clock = [Diagnostics.Stopwatch]::StartNew()
    $player = [Diagnostics.Process]::Start($info)
    if (!$ready.WaitOne(12000)) { throw "No first render from process $($player.Id)" }
    $startup = $clock.ElapsedMilliseconds
    if ($RunTimer) {
        $player.Refresh()
        if ($player.HasExited -or !$player.MainWindowHandle) { throw 'No benchmark window' }
        $window = [Windows.Automation.AutomationElement]::FromHandle($player.MainWindowHandle)
        $id = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::AutomationIdProperty, 'Play')
        $play = $window.FindFirst([Windows.Automation.TreeScope]::Descendants, $id)
        if (!$play -or $play.Current.ProcessId -ne $player.Id) { throw 'No benchmark Start button' }
        $play.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
    }
    Start-Sleep -Seconds 2
    $first = Get-FocusSample $player
    $startTitle = $player.MainWindowTitle
    if ($RunTimer -and $startTitle -notlike '24:*') { throw 'Benchmark countdown did not start' }
    $peakMemory = $first.PrivateMiB
    $peakHandles = $first.Handles
    $modes = @($first.Power)
    $samples = 1
    $clock.Restart()
    do {
        $remaining = $Seconds * 1000 - $clock.ElapsedMilliseconds
        if ($remaining -gt 0) { Start-Sleep -Milliseconds ([math]::Min($remaining, 1000L * $SampleSeconds)) }
        $last = Get-FocusSample $player
        $samples++
        $peakMemory = [math]::Max($peakMemory, $last.PrivateMiB)
        $peakHandles = [math]::Max($peakHandles, $last.Handles)
        if ($last.Power -notin $modes) { $modes += $last.Power }
    } while ($clock.Elapsed.TotalSeconds -lt $Seconds)
    $elapsed = $clock.Elapsed.TotalSeconds
    $endTitle = $player.MainWindowTitle
    if ($RunTimer -and $Seconds -ge 2 -and $endTitle -eq $startTitle) { throw 'Countdown stalled' }
} catch {
    $trialError = $_
    throw
} finally {
    try {
        if ($player -and !$player.HasExited) {
            $player.Refresh()
            $clock.Restart()
            if (!$player.CloseMainWindow() -or !$player.WaitForExit(7000)) {
                # Only this temporary-profile process, never another running player.
                if (!$player.HasExited) {
                    $player.Kill()
                    [void]$player.WaitForExit(3000)
                }
                throw "Clean shutdown failed for benchmark process $($player.Id)"
            }
            if ($player.ExitCode -ne 0) { throw "Benchmark exited with code $($player.ExitCode)" }
            $close = $clock.ElapsedMilliseconds
        }
    } catch {
        if (!$trialError) { throw }
        Write-Warning $_.Exception.Message
    } finally {
        if ($player) { $player.Dispose() }
        $ready.Dispose()
    }
}

$cpu = $last.Cpu - $first.Cpu
[pscustomobject]@{
    ProductVersion = $version
    StartTitle = $startTitle
    EndTitle = $endTitle
    FirstRenderMs = $startup
    CloseMs = $close
    ElapsedSeconds = [math]::Round($elapsed, 3)
    Samples = $samples
    CpuMs = $cpu
    MachineCpuPercent = [math]::Round($cpu / (10 * $elapsed * [Environment]::ProcessorCount), 5)
    StartPrivateMiB = $first.PrivateMiB
    PeakPrivateMiB = $peakMemory
    EndPrivateMiB = $last.PrivateMiB
    StartHandles = $first.Handles
    PeakHandles = $peakHandles
    EndHandles = $last.Handles
    LaptopPowerModes = $modes -join ', '
    StartChargePercent = $first.Charge
    EndChargePercent = $last.Charge
}
