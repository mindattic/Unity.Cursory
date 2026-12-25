<#
.SYNOPSIS
    Launches a playable Unity.Cursory for development, muted.
.DESCRIPTION
    Starts the deployed Unity.Cursory.exe (OutDir\Unity.Cursory.exe, building and deploying it with
    the root run.ps1 -Redeploy first when it is missing or -Build is given) with MINDATTIC_CLI_MUTED=1 and -muted,
    so a CLI or agent launching the game never plays sound. The mute is Unity.Shared's session mute: it
    lasts for this run only and never changes the player's saved settings.json (see SessionAudio.cs and
    Unity.Shared's README "Root override for tests and automation" section). Pass -Sound to launch with
    audio. Any other arguments go to the player (for example -screen-fullscreen 0). This is for manual
    and dev testing only; tools\unity.ps1 runs the batch-mode build and test passes.
.PARAMETER Build
    Rebuild and deploy the player with the root run.ps1 -Redeploy before launching.
.PARAMETER Sound
    Launch with audio (no MINDATTIC_CLI_MUTED, no -muted).
.PARAMETER Headless
    Launch with no window for scripted testing (UC-T51): runs the player through ..\Unity.Shared\tools\Start-Headless.ps1
    (--headless -batchmode -nographics, log to Logs\play.log), waits for its MINDATTIC_HEADLESS_READY line and returns.
    Off by default; the player's own -muted/MINDATTIC_CLI_MUTED handling is unaffected (headless mutes the session itself).
.PARAMETER Wait
    Wait for the player to exit and return its exit code.
.PARAMETER OutDir
    Where the player is deployed. Defaults to run.ps1's Release copy, <Release folder>\Unity.Cursory.
.EXAMPLE
    tools\play.ps1
    tools\play.ps1 -Build
    tools\play.ps1 -Sound
#>
param(
    [switch]$Build,
    [switch]$Sound,
    [switch]$Wait,
    [switch]$Headless,
    [string]$OutDir,
    [Parameter(ValueFromRemainingArguments = $true)][string[]]$PlayerArgs
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot   # tools\ -> repo root
if (-not $OutDir) {
    . (Join-Path $repoRoot '..\mindattic-agent-standard\shared\paths.ps1')
    $OutDir = Join-Path (Get-MindAtticRelease) 'Unity.Cursory'
}
$exe = Join-Path $OutDir 'Unity.Cursory.exe'
$log = Join-Path $repoRoot 'Logs/play.log'

if ($Build -or -not (Test-Path $exe)) {
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $repoRoot 'run.ps1') -Redeploy
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}
New-Item -ItemType Directory -Force (Split-Path $log) | Out-Null

if ($Headless) {
    # UC-T51: the shared launcher adds --headless -batchmode -nographics -logFile and waits for the ready line.
    $headlessArgs = @{ Exe = $exe; LogFile = $log; Wait = $true }
    $started = if ($PlayerArgs) { & (Join-Path $repoRoot '..\Unity.Shared\tools\Start-Headless.ps1') @headlessArgs @PlayerArgs }
    else { & (Join-Path $repoRoot '..\Unity.Shared\tools\Start-Headless.ps1') @headlessArgs }
    if ($LASTEXITCODE -or -not $Wait) { $started; exit $LASTEXITCODE }
    # -Wait: the launcher returned at the ready line; the caller wants the player's own exit code.
    $player = Get-Process -Id $started.ProcessId -ErrorAction Stop
    $null = $player.Handle   # without the handle held, ExitCode reads empty after the exit
    $player.WaitForExit()
    exit $player.ExitCode
}

$arguments = @('-logFile', "`"$log`"")
if (-not $Sound) { $arguments += '-muted' }
# Start-Process joins the arguments with spaces and quotes none of them.
if ($PlayerArgs) { $arguments += @($PlayerArgs | ForEach-Object { if ($_ -match '\s' -and $_ -notmatch '"') { '"' + ($_ -replace '(\\+)$', '$1$1') + '"' } else { $_ } }) }

# The child inherits this process's environment; set the mute only around the launch.
$previous = $env:MINDATTIC_CLI_MUTED
if ($Sound) { Remove-Item Env:MINDATTIC_CLI_MUTED -ErrorAction SilentlyContinue } else { $env:MINDATTIC_CLI_MUTED = '1' }
try {
    $process = Start-Process -FilePath $exe -ArgumentList $arguments -WorkingDirectory $OutDir -PassThru
} finally {
    if ($null -eq $previous) { Remove-Item Env:MINDATTIC_CLI_MUTED -ErrorAction SilentlyContinue } else { $env:MINDATTIC_CLI_MUTED = $previous }
}

Write-Host ("Launched Unity.Cursory (pid {0}, {1}); log {2}" -f $process.Id, $(if ($Sound) { 'with sound' } else { 'muted' }), $log)
if ($Wait) {
    $process.WaitForExit()
    exit $process.ExitCode
}
exit 0
