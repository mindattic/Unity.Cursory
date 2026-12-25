<#
.SYNOPSIS
    Deploy Cursory's dedicated server: a thin call to Unity.Multiplayer's `mp-host game` (UM-T58).

.DESCRIPTION
    Server only: the Windows client is deployed by the root run.ps1 / run.bat (the shared run menu) to
    <Release folder>\Unity.Cursory (one flat Release copy). A server deploy request runs this script (see AGENTS.md); everything it
    does is generic `mp-host game`, which finds
    Unity 6000.4.3f1 from ProjectSettings/ProjectVersion.txt, builds the server package from Main.unity (the first
    Build Settings scene) with the library's batch build, and runs the mp-host pipeline. Defaults (server name
    'cursory', image mindattic/unity-cursory) are in mp-host.json. Any other mp-host game option passes through, e.g.
    --public-address 203.0.113.5, --rendezvous-url ..., --upnp, --development. See docs/hosting.md.

.EXAMPLE
    tools/host.ps1 -DryRun
    tools/host.ps1 -Profile GenericVps --public-address 203.0.113.5
    tools/host.ps1 -Profile RunPod --rendezvous-url http://203.0.113.5:8080
    tools/host.ps1 -Profile Local
    tools/host.ps1 -Profile Local -Down
#>
[CmdletBinding(PositionalBinding = $false)]
param(
    # GenericVps (default), RunPod, Local, or any other mp-host profile.
    [Alias('Profile')]
    [string]$HostingProfile = 'GenericVps',

    # Narrate every step; nothing is built, pushed or started.
    [switch]$DryRun,

    # Reuse the package already in Builds/ServerPackage instead of running Unity.
    [switch]$SkipBuild,

    # Local only: stop the local server.
    [switch]$Down,

    # Further mp-host game options, passed through as given.
    [Parameter(ValueFromRemainingArguments = $true)]
    [string[]]$MpHostArgs
)

$ErrorActionPreference = 'Stop'
$repoDir = Split-Path -Parent $PSScriptRoot   # tools\ -> repo root

$verb = if ($Down) { 'down' } elseif ($HostingProfile -eq 'Local') { 'local' } else { 'deploy' }
$arguments = @('game', $verb, '--project', $repoDir)
# A -Profile named with -Down goes through too: mp-host refuses a hosted one ('down' stops only the Local server).
if ($verb -eq 'deploy' -or ($Down -and $PSBoundParameters.ContainsKey('HostingProfile'))) { $arguments += @('--profile', $HostingProfile) }
if ($DryRun) { $arguments += '--dry-run' }
if ($SkipBuild -and -not $Down) { $arguments += '--skip-build' }
if ($MpHostArgs) { $arguments += $MpHostArgs }

# mp-host: $env:MP_HOST, else the installed tool (Unity.Multiplayer's tools/install-mp-host.ps1), else a dotnet run of
# the Unity.Multiplayer checkout beside this repo.
[string[]]$command = if ($env:MP_HOST) { @($env:MP_HOST) }
    elseif (Get-Command mp-host -ErrorAction SilentlyContinue) { @('mp-host') }
    else { @('dotnet', 'run', '--project', (Join-Path $repoDir '../Unity.Multiplayer/src/Hosting.Cli/Hosting.Cli.csproj'), '-c', 'Release', '--') }

$exe = $command[0]
$prefix = @($command | Select-Object -Skip 1)
& $exe @prefix @arguments
exit $LASTEXITCODE
