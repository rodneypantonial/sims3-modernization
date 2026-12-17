# Install (idempotent) or remove (-Uninstall) the scheduled task that runs tools/ci/pr3-watch.ts --once every 30 min.
# Windows-only on purpose: Task Scheduler. No admin needed (current user, limited run level).
# The script is copied to a stable folder so branch checkouts cannot change it; state and log stay in the main repo.
param([switch]$Uninstall, [string]$RepoRoot, [string]$Dest = 'C:\ts3ci\pr3-watch', [string]$TaskName = 'ts3-pr3-watch')
$ErrorActionPreference = 'Stop'
if ($Uninstall) {
  Unregister-ScheduledTask -TaskName $TaskName -Confirm:$false -ErrorAction SilentlyContinue
  Remove-Item $Dest -Recurse -Force -ErrorAction SilentlyContinue
  "removed task $TaskName and $Dest (state and log in probe-out/ci are kept)"; return
}
if (-not $RepoRoot) { $RepoRoot = Split-Path (git -C $PSScriptRoot rev-parse --path-format=absolute --git-common-dir) }
$RepoRoot = (Resolve-Path $RepoRoot).Path
if (-not [Environment]::GetEnvironmentVariable('PERSONAL_GITHUB_TOKEN', 'User')) { throw 'PERSONAL_GITHUB_TOKEN is not a user env var' }
$node = (Get-Command node).Source
New-Item -ItemType Directory -Force $Dest | Out-Null
Copy-Item (Join-Path $PSScriptRoot 'pr3-watch.ts') (Join-Path $Dest 'pr3-watch.ts') -Force
$state = Join-Path $RepoRoot 'probe-out\ci\pr3-watch-state.json'
$log = Join-Path $RepoRoot 'probe-out\ci\pr3-watch.log'
# conhost --headless: no console window flash.
$arg = "--headless `"$node`" `"$Dest\pr3-watch.ts`" --once --toast --state `"$state`" --log `"$log`""
$action = New-ScheduledTaskAction -Execute "$env:SystemRoot\System32\conhost.exe" -Argument $arg -WorkingDirectory $Dest
$trigger = New-ScheduledTaskTrigger -AtLogOn -User "$env:USERDOMAIN\$env:USERNAME"
$trigger.Repetition = (New-ScheduledTaskTrigger -Once -At (Get-Date) -RepetitionInterval (New-TimeSpan -Minutes 30)).Repetition
$settings = New-ScheduledTaskSettingsSet -MultipleInstances IgnoreNew -StartWhenAvailable -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit (New-TimeSpan -Minutes 5)
$principal = New-ScheduledTaskPrincipal -UserId "$env:USERDOMAIN\$env:USERNAME" -LogonType Interactive
Register-ScheduledTask -TaskName $TaskName -Action $action -Trigger $trigger -Settings $settings -Principal $principal -Force | Out-Null
"installed task $TaskName; log $log"
