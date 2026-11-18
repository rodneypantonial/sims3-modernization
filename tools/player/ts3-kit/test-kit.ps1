# Sandbox test of TS3Kit.ps1 (Windows PowerShell 5.1): fake game and user folders under %TEMP%, never the real install,
# never the real game (the "game" is a stub exe under another process name). Windows only, like the kit itself.
#   powershell -NoProfile -ExecutionPolicy Bypass -File test-kit.ps1 -Kit <assembled kit folder with the payload files>
param([Parameter(Mandatory = $true)][string]$Kit, [switch]$Keep)
$ErrorActionPreference = 'Stop'
$ps1 = Join-Path $Kit 'tools\TS3Kit.ps1'
$sb = Join-Path ([System.IO.Path]::GetTempPath()) "ts3kit-sandbox-$PID"
$fails = 0
function Check([bool]$c, [string]$what) { if ($c) { Write-Host "  ok   $what" } else { Write-Host "  FAIL $what" -ForegroundColor Red; $script:fails++ } }
function Run([string[]]$a) { $o = & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $ps1 @a -ProcNames TS3KitStub 2>&1 | Out-String; $script:code = $LASTEXITCODE; return $o }
function Tree([string]$root, [string]$skip = '^$') { (Get-ChildItem -LiteralPath $root -Recurse -File -Force | Where-Object { $_.FullName.Substring($root.Length) -notmatch $skip } | Sort-Object FullName | ForEach-Object { "$($_.FullName.Substring($root.Length))|$($_.Length)|$($_.LastWriteTimeUtc.Ticks)|$((Get-FileHash -LiteralPath $_.FullName).Hash)" }) -join "`n" }
function FakeExe([string]$path, [uint32]$ts, [uint32]$soi) {
  $b = New-Object byte[] 4096; $b[0] = 0x4D; $b[1] = 0x5A; $b[0x3C] = 0x80; $b[0x80] = 0x50; $b[0x81] = 0x45
  [BitConverter]::GetBytes($ts).CopyTo($b, 0x88); [BitConverter]::GetBytes([uint16]0x0122).CopyTo($b, 0x96); [BitConverter]::GetBytes($soi).CopyTo($b, 0x80 + 24 + 56)
  [System.IO.File]::WriteAllBytes($path, $b)
}
function Unzip([string]$zip) { $d = "$zip-x"; Add-Type -AssemblyName System.IO.Compression.FileSystem; [System.IO.Compression.ZipFile]::ExtractToDirectory($zip, $d); return $d }
function NewGame([string]$root, [uint32]$ts, [uint32]$soi) {
  $bin = Join-Path $root 'Game\Bin'; [void](New-Item -ItemType Directory -Force -Path $bin)
  FakeExe (Join-Path $bin 'TS3W.exe') $ts $soi
  Set-Content -LiteralPath (Join-Path $bin 'dinput8.dll') -Value 'loader'
  Set-Content -LiteralPath (Join-Path $bin 'Sims3SettingsSetter.asi') -Value 's3ss'
  Set-Content -LiteralPath (Join-Path $bin 'ts3native.ini') -Value "[Old]`r`nMine=1"
  return $bin
}
try {
  $game = Join-Path $sb 'Game Copy\The Sims 3'; $bin = NewGame $game 0x52D872DA 0xE5B000
  $user = Join-Path $sb 'Docs\Electronic Arts\The Sims 3'
  [void](New-Item -ItemType Directory -Force -Path (Join-Path $user 'S3SS'), (Join-Path $user 'Saves\Town.sims3'), (Join-Path $user 'Mods\Packages'))
  $opt = Join-Path $user 'Options.ini'
  Set-Content -LiteralPath $opt -Value "[options]`r`nfullscreen = 1`r`nshadowquality = 3`r`ntexturequality = 3`r`ntreequality = 4`r`nlastdevice = 0;10de;1080;65535"
  Set-Content -LiteralPath (Join-Path $user 'DeviceConfig.log') -Value "User:            $env:USERNAME`r`nComputer:        $env:COMPUTERNAME`r`n=== Graphics device info ===`r`nNumber:          0`r`nName (driver):   Intel(R) UHD Graphics 630`r`nName (database): Intel(R) UHD Graphics 630 [Found: 1, Matched: 0]`r`nChipset:         Vendor: 8086, Device: 3e9b, Board: 00000000, Chipset: 0000`r`nDriver version:  101`r`nTexture memory:  512MB"
  $toml0 = "[patches.Mimalloc]`r`nenabled = false`r`n`r`n[qol.ui]`r`ndisable_overlay = true`r`n"
  [System.IO.File]::WriteAllText((Join-Path $user 'S3SS\S3SS.toml'), $toml0)
  Set-Content -LiteralPath (Join-Path $user 'Saves\Town.sims3\Town.nhd') -Value 'save data'
  Set-Content -LiteralPath (Join-Path $user 'Mods\Resource.cfg') -Value 'Priority 500'
  Set-Content -LiteralPath (Join-Path $user 'Mods\Packages\a.package') -Value 'pkg'
  Set-Content -LiteralPath (Join-Path $user "ScriptError_$($env:COMPUTERNAME)__11-18-2026.xml") -Value "<x>$env:USERPROFILE\Documents</x>"
  $out = Join-Path $sb 'out'; [void](New-Item -ItemType Directory -Force -Path $out)
  $t0 = Tree $sb

  Write-Host 'Diag (given folders only)'
  $o = Run @('-Mode', 'Diag', '-NoSystem', '-GameDir', $game, '-UserDir', $user, '-OutDir', $out)
  $zip = @(Get-ChildItem -LiteralPath $out -Filter 'TS3Diag-*.zip')
  Check ($zip.Count -eq 1 -and $code -eq 0) 'one zip written'
  $x = Unzip $zip[0].FullName
  $j = Get-Content -LiteralPath (Join-Path $x 'report.json') -Raw | ConvertFrom-Json
  Check ($j.games[0].edition -eq 'retail 1.67' -and $j.games[0].exes[0].largeAddressAware) 'exe read as retail 1.67, LAA'
  Check ($j.findings[0].id -eq 'lastdevice-mismatch' -and $j.verdict -match 'lastdevice|graphics device') 'verdict: lastdevice mismatch'
  Check ($j.userFolders[0].saves[0].name -eq 'Town.sims3' -and -not (Get-ChildItem -LiteralPath $x -Recurse -Filter '*.nhd')) 'saves listed, not copied'
  Check ((Test-Path -LiteralPath (Join-Path $x 'files\user1\Options.ini')) -and (Test-Path -LiteralPath (Join-Path $x 'files\user1\S3SS\S3SS.toml')) -and (Test-Path -LiteralPath (Join-Path $x 'files\game1-bin\ts3native.ini'))) 'settings files copied'
  $leak = @(Get-ChildItem -LiteralPath $x -Recurse -File | Where-Object { $_.Name -match [regex]::Escape($env:COMPUTERNAME) -or (Select-String -LiteralPath $_.FullName -Pattern ([regex]::Escape($env:USERNAME)), ([regex]::Escape($env:COMPUTERNAME)) -Quiet) })
  Check ($leak.Count -eq 0) "no user name / computer name in the zip ($($leak.Name -join ', '))"
  Check (($o -split "`n" | Where-Object { $_ -notmatch '^Report written' }) -join '' -notmatch [regex]::Escape($env:USERNAME)) 'no user name on the console (the zip path line aside)'
  Remove-Item -LiteralPath $x -Recurse -Force; Remove-Item -LiteralPath $zip[0].FullName -Force
  Check ((Tree $sb) -eq $t0) 'diag changed nothing in the sandbox'

  Write-Host 'Install'
  $exe0 = (Get-FileHash -LiteralPath (Join-Path $bin 'TS3W.exe')).Hash; $opt0 = (Get-FileHash -LiteralPath $opt).Hash
  $o = Run @('-Mode', 'Install', '-NoSystem', '-Yes', '-S3SS', '-GameDir', $game, '-UserDir', $user)
  Check ($code -eq 0 -and $o -match 'Installed') 'install ok'; if ($code) { Write-Host $o }
  Check ((Get-FileHash -LiteralPath (Join-Path $bin 'ts3native.asi')).Hash -eq (Get-FileHash -LiteralPath (Join-Path $Kit 'payload\ts3native-retail167.asi')).Hash) 'asi equals the payload'
  Check ((Get-FileHash -LiteralPath (Join-Path $bin 'ts3native.ini')).Hash -eq (Get-FileHash -LiteralPath (Join-Path $Kit 'payload\ts3native.ini')).Hash) 'ini equals the payload'
  $toml = [System.IO.File]::ReadAllText((Join-Path $user 'S3SS\S3SS.toml'))
  Check ($toml -match '(?s)\[patches\.Mimalloc\]\r\nenabled = true.*\[qol\.ui\]\r\ndisable_overlay = true.*frameRateLimit = 60') 'S3SS.toml merged, user key kept'
  Check ((Get-FileHash -LiteralPath (Join-Path $bin 'TS3W.exe')).Hash -eq $exe0 -and (Get-FileHash -LiteralPath $opt).Hash -eq $opt0) 'TS3W.exe and Options.ini untouched'
  $bk = @(Get-ChildItem -LiteralPath (Join-Path $user 'TS3Kit-Backup') -Directory)
  Check ($bk.Count -eq 1 -and (Get-Content -LiteralPath (Join-Path $bk[0].FullName '2-ts3native.ini') -Raw) -match 'Mine=1' -and (Test-Path -LiteralPath (Join-Path $bk[0].FullName 'Options.ini.safety-copy'))) 'backup holds the old ini and an Options.ini copy'
  $o = Run @('-Mode', 'Install', '-NoSystem', '-Yes', '-S3SS', '-GameDir', $game, '-UserDir', $user)
  Check ($o -match 'Nothing to do' -and @(Get-ChildItem -LiteralPath (Join-Path $user 'TS3Kit-Backup') -Directory).Count -eq 1) 'second install: nothing to do, no new backup'

  Write-Host 'Uninstall'
  $o = Run @('-Mode', 'Uninstall', '-NoSystem', '-Yes', '-GameDir', $game, '-UserDir', $user)
  Check ($code -eq 0 -and -not (Test-Path -LiteralPath (Join-Path $bin 'ts3native.asi'))) 'asi removed'
  Check ((Get-Content -LiteralPath (Join-Path $bin 'ts3native.ini') -Raw) -match 'Mine=1' -and [System.IO.File]::ReadAllText((Join-Path $user 'S3SS\S3SS.toml')) -eq $toml0) 'old ini and S3SS.toml back'
  Check ((Tree $sb 'TS3Kit-Backup|\\ts3native\.ini$|S3SS\.toml$').Replace("`r", '') -eq (($t0 -split "`n" | Where-Object { $_ -notmatch '\\ts3native\.ini\||S3SS\.toml\|' }) -join "`n")) 'everything else as before the install'
  $o = Run @('-Mode', 'Uninstall', '-NoSystem', '-Yes', '-GameDir', $game, '-UserDir', $user)
  Check ($o -match 'Nothing to undo') 'second uninstall: nothing to undo'

  Write-Host 'Install refused on a Steam exe'
  $steam = Join-Path $sb 'Steam\The Sims 3'; $sbin = NewGame $steam 0x52DEC247 0xE5A000; $ts = Tree $steam
  $o = Run @('-Mode', 'Install', '-NoSystem', '-Yes', '-GameDir', $steam, '-UserDir', $user)
  Check ($code -ne 0 -and $o -match 'retail / disc 1.67 exe only' -and (Tree $steam) -eq $ts) 'refused, nothing changed'

  Write-Host 'Launch and capture (stub game under another process name)'
  $stub = Join-Path $bin 'TS3KitStub.exe'
  Add-Type -OutputAssembly $stub -OutputType ConsoleApplication -TypeDefinition @'
using System; using System.IO; using System.Threading;
public static class Stub { public static void Main() {
  string u = Environment.GetEnvironmentVariable("TS3KIT_STUB_USER");
  File.WriteAllText("ts3native.log", "release: stub\r\nhost build: stub\r\n");
  Thread.Sleep(6000);
  File.WriteAllText(Path.Combine(u, "Options.ini"), "[options]\r\nfullscreen = 0\r\nshadowquality = 1\r\ntexturequality = 1\r\ntreequality = 1\r\nlastdevice = 0;8086;3e9b;101\r\n");
  Thread.Sleep(2000);
} }
'@
  $env:TS3KIT_STUB_USER = $user
  $o = Run @('-Mode', 'Capture', '-NoSystem', '-Launch', 'Direct', '-DirectExe', 'TS3KitStub.exe', '-InfoAfterSec', '2', '-CaptureMaxSec', '90', '-GameDir', $game, '-UserDir', $user, '-OutDir', $out)
  $zip = @(Get-ChildItem -LiteralPath $out -Filter 'TS3Diag-*.zip')
  Check ($zip.Count -eq 1 -and $code -eq 0) 'capture zip written'
  if ($zip.Count -eq 1) {
    $x = Unzip $zip[0].FullName
    $j = Get-Content -LiteralPath (Join-Path $x 'report.json') -Raw | ConvertFrom-Json
    $oc = @($j.session.fileChanges | Where-Object { $_.file -like '*Options.ini' })
    Check ($oc.Count -eq 1 -and $oc[0].state -eq 'changed' -and $oc[0].keyChangeCount -eq 5) 'Options.ini seen as changed, 5 settings'
    Check ($j.findings[0].id -eq 'session-reset-observed') 'verdict: reset seen during the session'
    Check (-not $j.session.collectedWhileRunning -and @($j.session.process.modules).Count -gt 3 -and $j.session.process.token -match 'elevated=') 'waited for exit; modules and token read'
    Check ((Test-Path -LiteralPath (Join-Path $x 'session\after\game-bin\ts3native.log')) -and (Test-Path -LiteralPath (Join-Path $x 'session\before\user1\Options.ini')) -and (Test-Path -LiteralPath (Join-Path $x 'session\after\user1\Options.ini'))) 'session folder: before / after copies and the new log'
    $leak = @(Get-ChildItem -LiteralPath $x -Recurse -File | Where-Object { Select-String -LiteralPath $_.FullName -Pattern ([regex]::Escape($env:USERNAME)), ([regex]::Escape($env:COMPUTERNAME)) -Quiet })
    Check ($leak.Count -eq 0) "no user name / computer name in the capture zip ($($leak.Name -join ', '))"
  } else { Write-Host $o }
} finally {
  if (-not $Keep -and $sb -like '*ts3kit-sandbox-*' -and (Test-Path -LiteralPath $sb)) { Remove-Item -LiteralPath $sb -Recurse -Force }
}
if ($fails) { Write-Host "test-kit: $fails FAIL" -ForegroundColor Red; exit 1 } else { Write-Host 'test-kit: 0 FAIL' }
