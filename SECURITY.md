# Security Policy

## Supported versions

| Version | Security updates |
|---|---|
| 4.5.x | Yes |
| Before 4.5 | No |

## Reporting a vulnerability

Do not report vulnerabilities in an issue, pull request or discussion. Report them privately on GitHub:

1. Open the **Security** tab of the repository.
2. Press **Report a vulnerability**.
3. Fill in the form and send it.

If the button is missing, contact the [project owner](https://github.com/hamzadenizyilmaz) without details and ask for a private channel.

Please include:

- The affected version and part (server, web interface, desktop application or command line)
- The kind of vulnerability and its possible effect
- Steps to reproduce it
- Example code, log lines or a proposed solution, if you have them

Do not send passwords, keys, connection strings or customer data.

## What happens next

1. The report is read and the vulnerability is reproduced.
2. A correction is prepared.
3. It is published in a new version and listed in [CHANGELOG.md](CHANGELOG.md).
4. If you wish, the release notes mention your name.

Please keep the details private until the correction is published.

## Scope

In scope:

- The server, web interface, desktop application and command line in this repository
- Sign-in, sessions, permissions and API keys
- Setup, backup, restore and database updates
- Webhooks, imports and exports

Out of scope:

- SQL Server, Windows, Docker and other products. Report those to their makers.
- Denial of service and social engineering
- Tests on servers or accounts of others without their permission

## Safe installation

| Subject | What to do |
|---|---|
| Connection | Publish the application over HTTPS only |
| Host names | List only your own addresses in `AllowedHosts` |
| Files | Limit read access to `appsettings.json`, `keys` and backups |
| Backups | Keep `keys` and database backups in different places |
| SQL Server | Do not open it to the internet. Use an account with limited rights instead of `sa` |
| Accounts | Turn on two-step verification for administrators |

## Leaked credentials

If a database password, API key or webhook secret appeared in a commit, screenshot or message:

1. Change the password in SQL Server, or revoke the key in the panel.
2. Enter the new value in the application.
3. Look through the audit log for operations you do not recognise.

Deleting it from the repository is not enough. It stays visible in older commits.

<details>
<summary><b>Security design</b></summary>

<br>

- **Sessions.** Web clients hold a signed token in an `HttpOnly`, `SameSite=Strict` cookie, `Secure` over HTTPS. It ends after 480 minutes without use. Every request checks that the session is active, so sign-out, role change and deactivation take effect at once. Changing requests need the `X-ReelManager-Client` header (CSRF).
- **Other clients** use a 20-minute access token and a rotating refresh token. Reuse of an old refresh token ends the whole family.
- **Passwords** use PBKDF2-SHA512 with 310,000 iterations. Older bcrypt hashes are replaced at the next sign-in. Failed passwords and failed second-factor codes lock the account.
- **Two-step verification** with TOTP. Codes and recovery codes work once.
- **Permissions** are checked on the server for every route. API keys carry only the scopes their owner holds and stop working with the owner.
- **SQL** uses parameters. Dynamic identifiers come from fixed lists.
- **Webhooks** go only to public addresses. The address is checked again when the connection opens, so DNS rebinding does not help. Redirects are not followed. Requests are signed with a time stamp.
- **Files.** Spreadsheet formulas are neutralised in exports. Uploads are limited in size. Settings, keys, backups and logs are not served.
- **Desktop.** Isolated, sandboxed renderer, a fixed list of IPC channels, no navigation, encrypted storage of the server address, normal certificate checks.
- **Audit log** of changes, refused operations and downloads with an error code. Secrets are never written to logs or returned by the API.

</details>
