# Security Policy

## Supported Versions
| Version | Supported |
|---|---|
| 4.5.x | Yes |

## Reporting a Vulnerability
Please report security vulnerabilities responsibly via GitHub Security Advisories at https://github.com/hamzadenizyilmaz/ReelManager/security/advisories. Do not open public issues for unpatched vulnerabilities.

## Security Architecture Highlights
- No `.env` files; runtime secrets stored outside Git with restricted permissions.
- Web sessions use `HttpOnly`, `SameSite=Strict`, `Secure` cookies — never `localStorage`.
- Passwords hashed with PBKDF2-SHA512 (310,000 iterations, 32-byte salt), with transparent legacy bcrypt verification & rehash on migration.
- Refresh token rotation with family-wide reuse detection.
- Parameterized SQL exclusively via Dapper + ADO.NET; whitelisted sorting.
- SSRF validation on outbound URLs (webhooks, datasheets); spreadsheet formula-injection sanitization on CSV/XLSX exports.
- Electron Desktop hardened with `nodeIntegration: false`, `contextIsolation: true`, `sandbox: true`, allowlisted IPC, and OS `safeStorage`.
