import { app } from 'electron';
import { spawn, execFile, ChildProcess } from 'node:child_process';
import fs from 'node:fs';
import net from 'node:net';
import path from 'node:path';
import { promisify } from 'node:util';

const execFileAsync = promisify(execFile);

let localBackendProc: ChildProcess | null = null;
let localBackendUrl: string | null = null;

export interface SqlServerDetectionResult {
  platform: string;
  detected: boolean;
  instances: string[];
  localDbAvailable: boolean;
  recommendation: string;
}

export async function detectLocalSqlServer(): Promise<SqlServerDetectionResult> {
  const instances: string[] = [];
  let localDbAvailable = false;

  if (process.platform === 'win32') {
    try {
      const { stdout } = await execFileAsync('sqllocaldb', ['info'], { timeout: 5000, windowsHide: true });
      const lines = stdout.split(/\r?\n/).map((l) => l.trim()).filter(Boolean);
      if (lines.length > 0) {
        localDbAvailable = true;
        for (const name of lines) {
          instances.push(`(localdb)\\${name}`);
        }
      }
    } catch {
      // SqlLocalDB CLI not present
    }

    try {
      const { stdout } = await execFileAsync(
        'powershell',
        ['-NoProfile', '-Command', "Get-Service 'MSSQL*' -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Name"],
        { timeout: 5000, windowsHide: true }
      );
      for (const svc of stdout.split(/\r?\n/).map((l) => l.trim()).filter(Boolean)) {
        if (svc === 'MSSQLSERVER') instances.push('localhost (Default Instance)');
        else if (svc.startsWith('MSSQL$')) instances.push(`localhost\\${svc.substring(6)}`);
      }
    } catch {
      // Service query unavailable
    }

    const detected = instances.length > 0;
    return {
      platform: 'win32',
      detected,
      instances,
      localDbAvailable,
      recommendation: detected
        ? 'Local Microsoft SQL Server instance detected. Start Local Mode and select your instance in the Setup Wizard.'
        : 'No local Microsoft SQL Server or LocalDB instance was detected. Install SQL Server Express / LocalDB or use Remote Server Mode.'
    };
  }

  return {
    platform: process.platform,
    detected: false,
    instances: [],
    localDbAvailable: false,
    recommendation:
      'Microsoft SQL Server LocalDB is Windows-only. On Linux/macOS, connect to a remote ReelManager server or configure a reachable Microsoft SQL Server instance.'
  };
}

function findFreePort(startPort = 5180): Promise<number> {
  return new Promise((resolve) => {
    const server = net.createServer();
    server.unref();
    server.on('error', () => resolve(findFreePort(startPort + 1)));
    server.listen(startPort, '127.0.0.1', () => {
      const addr = server.address();
      const port = typeof addr === 'object' && addr ? addr.port : startPort;
      server.close(() => resolve(port));
    });
  });
}

export async function startLocalBackend(): Promise<{ ok: boolean; url?: string; error?: string }> {
  if (localBackendProc && localBackendUrl) {
    return { ok: true, url: localBackendUrl };
  }

  const exeName = process.platform === 'win32' ? 'ReelManager.exe' : 'ReelManager';
  const packagedExe = path.join(process.resourcesPath, 'backend', exeName);
  const devRoot = path.resolve(__dirname, '../../../../ReelManager/ReelManager');
  const devDll = path.join(devRoot, 'bin/Release/net10.0/ReelManager.dll');
  const devDebugDll = path.join(devRoot, 'bin/Debug/net10.0/ReelManager.dll');

  const port = await findFreePort(5180);
  const url = `http://127.0.0.1:${port}`; // Strictly loopback-only

  const workingDir = path.join(app.getPath('userData'), 'local-backend');
  fs.mkdirSync(workingDir, { recursive: true });

  if (fs.existsSync(packagedExe)) {
    const targetSettings = path.join(workingDir, 'appsettings.json');
    const sourceSettings = path.join(process.resourcesPath, 'backend', 'appsettings.json');
    if (!fs.existsSync(targetSettings) && fs.existsSync(sourceSettings)) {
      fs.copyFileSync(sourceSettings, targetSettings);
    }
    localBackendProc = spawn(packagedExe, ['serve', '--urls', url, '--contentRoot', workingDir], {
      cwd: workingDir,
      stdio: 'ignore',
      windowsHide: true
    });
  } else if (fs.existsSync(devDll) || fs.existsSync(devDebugDll)) {
    const dll = fs.existsSync(devDll) ? devDll : devDebugDll;
    localBackendProc = spawn('dotnet', [dll, 'serve', '--urls', url], {
      cwd: devRoot,
      stdio: 'ignore',
      windowsHide: true
    });
  } else {
    return { ok: false, error: 'ReelManager .NET 10 backend binary not found.' };
  }

  localBackendUrl = url;
  localBackendProc.on('exit', () => {
    localBackendProc = null;
    localBackendUrl = null;
  });

  for (let i = 0; i < 40; i++) {
    try {
      const resp = await fetch(`${url}/api/system/health`);
      if (resp.ok) return { ok: true, url };
    } catch {
      // Wait for startup
    }
    await new Promise((r) => setTimeout(r, 500));
  }

  return { ok: false, error: 'Local backend did not respond to health check in time.' };
}

export function stopLocalBackend(): void {
  if (localBackendProc) {
    localBackendProc.kill();
    localBackendProc = null;
    localBackendUrl = null;
  }
}
