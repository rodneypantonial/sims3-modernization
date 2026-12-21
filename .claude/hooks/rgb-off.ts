// Lights off at SessionStart/SubagentStart: AWCC/alienfx-gui relight the keys; night runs are in a dark room. TS3_LIGHTS=on skips.
import { spawn } from 'node:child_process';
import { existsSync } from 'node:fs';
import { join } from 'node:path';

const exe = join(process.env.LOCALAPPDATA ?? '', 'AlienFX Tools', 'alienfx-cli.exe');
try {
  if (process.platform === 'win32' && process.env.TS3_LIGHTS !== 'on' && existsSync(exe)) {
    spawn(exe, ['lowlevel', 'setall=0,0,0', 'setdim=0'], { detached: true, stdio: 'ignore', windowsHide: true }).on('error', () => {}).unref();
  }
} catch { /* never fail a session */ }
process.exit(0);
