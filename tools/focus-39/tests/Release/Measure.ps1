param([int]$Count=10,[int]$Idle=60,[string]$Build="dist/windows")
$ErrorActionPreference='Stop'
function Start-FocusTrial {
    $info=[Diagnostics.ProcessStartInfo]::new((Resolve-Path (Join-Path $Build Focus39.exe)).Path)
    $info.UseShellExecute=$false
    $info.WindowStyle=[Diagnostics.ProcessWindowStyle]::Hidden
    $info.Environment['FOCUS39_BENCHMARK']='1'
    [Diagnostics.Process]::Start($info)
}
$ready=[Threading.EventWaitHandle]::new($false,[Threading.EventResetMode]::AutoReset,'Local\Focus39_Measured')
$ready.Reset() | Out-Null
$open=@()
$close=@()
for($i=0;$i -le $Count;$i++){
    $sw=[Diagnostics.Stopwatch]::StartNew()
    $proc=Start-FocusTrial
    if (!$ready.WaitOne(8000)) {throw "No ContentRendered event, pid $($proc.Id). Exited $($proc.HasExited)"}
    $ms=$sw.ElapsedMilliseconds
    if($i -eq 0){"First measured $ms ms"}else{$open+=$ms}
    if($i -eq $Count){
        $second=Start-FocusTrial
        if(!$second.WaitForExit(3000) -or $proc.HasExited -or $second.ExitCode -ne 0){throw 'Second launch failure'}
        "Second launch returned to first process"
        Start-Sleep -Milliseconds 400
        $proc.Refresh()
        $cpu=$proc.TotalProcessorTime
        $sw.Restart()
        Start-Sleep -Seconds $Idle
        $proc.Refresh()
        "Private MiB $([math]::Round($proc.PrivateMemorySize64/1MB,2)) Working MiB $([math]::Round($proc.WorkingSet64/1MB,2))"
        "Idle $Idle s, machine CPU percent $([math]::Round(100*($proc.TotalProcessorTime-$cpu).TotalSeconds/$sw.Elapsed.TotalSeconds/[Environment]::ProcessorCount,4))"
        $tcp=@(Get-NetTCPConnection -OwningProcess $proc.Id -ErrorAction SilentlyContinue)
        $udp=@(Get-NetUDPEndpoint -OwningProcess $proc.Id -ErrorAction SilentlyContinue)
        "TCP $($tcp.Count) UDP $($udp.Count)"
    }
    $proc.Refresh()
    $sw.Restart()
    if(!$proc.CloseMainWindow() -or !$proc.WaitForExit(4500) -or $proc.ExitCode -ne 0){ throw "Close failed for pid $($proc.Id)" }
    if($i -gt 0){$close+=$sw.ElapsedMilliseconds}
    $proc.Dispose()
}
$ready.Dispose()
"Warm ms $open"
"Close ms $close"
"Bytes $((Get-ChildItem $Build -File | Measure-Object Length -Sum).Sum)"
