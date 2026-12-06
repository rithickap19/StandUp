[CmdletBinding()]
param(
    [string]$ExePath = '.\publish\StandUp.exe',
    [int]$ProcessId,
    [switch]$StartHidden,
    [ValidateRange(0, 3600)]
    [int]$WarmupSeconds = 300,
    [ValidateRange(1, 3600)]
    [int]$CpuSampleSeconds = 60,
    [double]$BudgetMB = $(if ($StartHidden) { 20 } else { 40 }),
    [double]$CpuBudgetPercent = $(if ($StartHidden) { 0.1 } else { 0.5 }),
    [ValidateRange(0, 1000000)]
    [int]$HandleBudget,
    [string]$OutputPath
)

$ErrorActionPreference = 'Stop'
function Get-PrivateWorkingSet([int]$Id) {
    $counter = '\Process V2(StandUp:{0})\Working Set - Private' -f $Id
    try {
        $sample = (Get-Counter -Counter $counter -ErrorAction Stop).CounterSamples[0]
        if ($sample.Status -ne 0) { throw "Invalid performance counter status $($sample.Status)." }
        return [double]$sample.CookedValue
    } catch {
        $fallback = Get-CimInstance Win32_PerfFormattedData_PerfProc_Process -Filter "IDProcess = $Id"
        if (!$fallback) { throw "Couldn't measure the private working set for PID $Id." }
        return [double]$fallback.WorkingSetPrivate
    }
}

$ownsProcess = $ProcessId -eq 0
if (!$ownsProcess) {
    $app = Get-Process -Id $ProcessId
    if ($app.ProcessName -ne 'StandUp') { throw "PID $ProcessId does not belong to StandUp." }
} else {
    $file = (Resolve-Path -LiteralPath $ExePath).Path
    if ($StartHidden) {
        $app = Start-Process -FilePath $file -ArgumentList '--autostart' -PassThru -WindowStyle Hidden
    } else {
        $app = Start-Process -FilePath $file -PassThru
    }
}

try {
    if ($app.WaitForExit($WarmupSeconds * 1000)) { throw 'StandUp exited before the measurement.' }
    $app.Refresh()
    $cpuBefore = $app.TotalProcessorTime.TotalSeconds
    $elapsed = [Diagnostics.Stopwatch]::StartNew()
    if ($app.WaitForExit($CpuSampleSeconds * 1000)) { throw 'StandUp exited during the measurement.' }
    $app.Refresh()
    $cpu = ($app.TotalProcessorTime.TotalSeconds - $cpuBefore) * 100 /
        ($elapsed.Elapsed.TotalSeconds * [Environment]::ProcessorCount)
    $memory = (Get-PrivateWorkingSet $app.Id) / 1MB

    $handles = $app.HandleCount
    $result = [pscustomobject]@{
        PrivateWorkingSetMiB = [Math]::Round($memory, 2)
        CpuPercent = [Math]::Round($cpu, 3)
        Handles = $handles
        WarmupSeconds = $WarmupSeconds
        CpuSampleSeconds = $CpuSampleSeconds
        MemoryBudgetMiB = $BudgetMB
        CpuBudgetPercent = $CpuBudgetPercent
        HandleBudget = if ($HandleBudget) { $HandleBudget } else { $null }
    }
    $json = $result | ConvertTo-Json
    if ($OutputPath) { Set-Content -LiteralPath $OutputPath -Value $json -Encoding utf8 }
    $json
    if ($memory -gt $BudgetMB -or $cpu -ge $CpuBudgetPercent -or
        ($HandleBudget -and $handles -gt $HandleBudget)) {
        throw 'StandUp exceeded a configured performance budget.'
    }
} finally {
    if ($ownsProcess -and !$app.HasExited) { $app.Kill() }
    $app.Dispose()
}
