#Requires -RunAsAdministrator
<#
.SYNOPSIS
    Updates the installed Security Monitor programs from the latest code on GitHub.
.DESCRIPTION
    Pulls main, runs the tests and publishes into a temporary folder while everything
    is still running. Only then it stops, replaces and starts the chosen programs.
.EXAMPLE
    .\deploy\windows\update.ps1
.EXAMPLE
    .\deploy\windows\update.ps1 -Only Host
#>
param(
    # All three by default: a change in Contracts needs both sides of a pipe.
    [ValidateSet('Host', 'Api', 'Agent')]
    [string[]] $Only = @('Host', 'Api', 'Agent')
)

$ErrorActionPreference = 'Stop'

$Programs = @{
    Host  = @{ Project = 'src\Hosts\SecurityMonitor.Host.Windows';  InstallDir = 'C:\Program Files\SecurityMonitor';      Process = 'SecurityMonitor.Host.Windows' }
    Api   = @{ Project = 'src\Hosts\SecurityMonitor.Api';           InstallDir = 'C:\Program Files\SecurityMonitorApi';   Process = 'SecurityMonitor.Api' }
    Agent = @{ Project = 'src\Hosts\SecurityMonitor.Agent.Windows'; InstallDir = 'C:\Program Files\SecurityMonitorAgent'; Process = 'SecurityMonitor.Agent.Windows' }
}
$AgentTaskPath = '\SecurityMonitor\'
$AgentTaskName = 'SecurityMonitor Agent'

function Write-Step($Text) { Write-Host "==> $Text" -ForegroundColor Cyan }

# git and dotnet do not throw on failure; they only set $LASTEXITCODE.
function Assert-Success($What) {
    if ($LASTEXITCODE -ne 0) { throw "$What failed (exit code $LASTEXITCODE)." }
}

# Stop-Service returns when the service reports Stopped, but its process may still be closing
# and holding its files (the DLLs, the log), so wait until the process is really gone.
function Wait-ProcessExit($Name) {
    Get-Process -Name $Name -ErrorAction SilentlyContinue | Wait-Process -Timeout 30
}

# Windows starts a service again when its process ends with an error: after 5 seconds the
# first two times, then after a minute, and the count starts over after a day.
# failureflag 1 also counts a stop with an error exit code, which is how the services exit
# when an update removes the .NET runtime they run on.
function Set-ServiceRecovery($Name) {
    sc.exe failure $Name reset= 86400 actions= restart/5000/restart/5000/restart/60000 | Out-Null
    Assert-Success "Setting the recovery of $Name"
    sc.exe failureflag $Name 1 | Out-Null
    Assert-Success "Setting the failure flag of $Name"
}

# Work from the repository root, wherever the script was started from.
Set-Location (Join-Path $PSScriptRoot '..\..')

Write-Step 'Checking the repository'
$branch = git rev-parse --abbrev-ref HEAD
Assert-Success 'git'
if ($branch -ne 'main') { throw "Switch to main first (now on $branch)." }
if (git status --porcelain) { throw 'Commit or stash your changes first: only committed code is deployed.' }

Write-Step 'Pulling the latest code'
git pull --ff-only
Assert-Success 'git pull'

Write-Step 'Running the tests'
dotnet test SecurityMonitor.slnx -c Release --nologo --verbosity minimal
Assert-Success 'The tests'

# Publishing takes the longest, so it happens while everything is still running.
$publishRoot = Join-Path $env:TEMP 'SecurityMonitor.Publish'
if (Test-Path $publishRoot) { Remove-Item $publishRoot -Recurse -Force }

foreach ($name in $Only) {
    Write-Step "Publishing $name"
    dotnet publish $Programs[$name].Project -c Release -r win-x64 --self-contained false -o (Join-Path $publishRoot $name) --nologo --verbosity quiet
    Assert-Success "Publishing $name"
}

# Set on every run, so an existing installation gets it with its next update.
Write-Step 'Setting the service recovery'
Set-ServiceRecovery SecurityMonitor
Set-ServiceRecovery SecurityMonitorApi

$updateHost  = $Only -contains 'Host'
$updateApi   = $Only -contains 'Api'
$updateAgent = $Only -contains 'Agent'

# From here on programs are stopped, so whatever happens, they must be started again.
try {
    Write-Step 'Stopping'
    # The API depends on the monitoring service, so it stops first and starts last.
    if ($updateHost -or $updateApi) {
        Stop-Service SecurityMonitorApi
        Wait-ProcessExit $Programs.Api.Process
    }
    if ($updateHost) {
        Stop-Service SecurityMonitor
        Wait-ProcessExit $Programs.Host.Process
    }
    if ($updateAgent) {
        # Without this, the task's repetition starts the agent again within a minute.
        Disable-ScheduledTask -TaskPath $AgentTaskPath -TaskName $AgentTaskName | Out-Null
        Get-Process -Name $Programs.Agent.Process -ErrorAction SilentlyContinue | Stop-Process -Force
        Wait-ProcessExit $Programs.Agent.Process
    }

    foreach ($name in $Only) {
        Write-Step "Installing $name to $($Programs[$name].InstallDir)"
        Copy-Item (Join-Path $publishRoot "$name\*") $Programs[$name].InstallDir -Recurse -Force
    }
}
finally {
    Write-Step 'Starting'
    if ($updateHost) { Start-Service SecurityMonitor }
    if ($updateHost -or $updateApi) { Start-Service SecurityMonitorApi }
    if ($updateAgent) {
        Enable-ScheduledTask -TaskPath $AgentTaskPath -TaskName $AgentTaskName | Out-Null
        Start-ScheduledTask -TaskPath $AgentTaskPath -TaskName $AgentTaskName
    }
}

# The agent needs a few seconds to connect to the monitoring service.
Start-Sleep -Seconds 10

Write-Step 'Checking the programs'
$missing = @($Programs.Values |
    Where-Object { -not (Get-Process -Name $_.Process -ErrorAction SilentlyContinue) } |
    ForEach-Object { $_.Process })

# A restart while the log was still open continues in diagnostics-<date>_001.log, which sorts after it.
$logs = Join-Path $env:ProgramData 'SecurityMonitor\Logs'
$log = Get-ChildItem $logs -Filter ('diagnostics-{0:yyyyMMdd}*.log' -f (Get-Date)) | Sort-Object Name | Select-Object -Last 1
if ($log) { Get-Content $log.FullName -Tail 12 }

if ($missing) { throw "Not running: $($missing -join ', ')" }
Write-Step 'Done. All three programs are running.'