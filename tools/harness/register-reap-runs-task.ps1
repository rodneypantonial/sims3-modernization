# Registers the hourly stale-run reaper (tools/harness/reap-watchers.ts --runs --kill: selftest-all / gate-check / build-fixes / one-liners /
# git hooks / monitor loops of gone or merged worktrees, silent logs, runaway CPU) as a Windows scheduled task. PowerShell because Task Scheduler
# registration is Windows-only (the job itself is TypeScript; on Linux/macOS run `node tools/harness/reap-watchers.ts --runs --kill` from cron hourly).
#   powershell -NoProfile -File tools/harness/register-reap-runs-task.ps1 [-Root <main checkout>] [-Unregister]
# Same mechanism as register-cleanup-task.ps1 (conhost --headless, main checkout's script, StartWhenAvailable, IgnoreNew).
param([string]$Root = '', [switch]$Unregister)
$name = 'TS3 Reap Stale Runs'
if ($Unregister) { Unregister-ScheduledTask -TaskName $name -Confirm:$false; "removed $name"; return }
$root = if ($Root) { (Resolve-Path $Root).Path } else { (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path }
$node = (Get-Command node).Source
$action = New-ScheduledTaskAction -Execute "$env:WINDIR/System32/conhost.exe" -Argument "--headless `"$node`" --no-warnings tools/harness/reap-watchers.ts --runs --kill" -WorkingDirectory $root
$trigger = New-ScheduledTaskTrigger -Once -At (Get-Date).Date -RepetitionInterval (New-TimeSpan -Hours 1)
$settings = New-ScheduledTaskSettingsSet -StartWhenAvailable -MultipleInstances IgnoreNew -ExecutionTimeLimit (New-TimeSpan -Minutes 10)
Register-ScheduledTask -TaskName $name -Action $action -Trigger $trigger -Settings $settings -Description 'Hourly reap of stale agent runs (docs/409)' -Force | Out-Null
"registered '$name': hourly, cwd $root"
