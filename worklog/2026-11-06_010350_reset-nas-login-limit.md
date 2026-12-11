# Reset Windows NAS login limit

On 2026-11-06 at 01:03 Asia/Bangkok, reset the Gallery login limit at the user's request.

- Confirmed the deployed SQLite data source and found one active account lockout. The app keeps username and IP throttling in memory, while ASP.NET Identity stores account lockouts and failure counts in SQLite.
- Used a short IIS maintenance window, waited for the database to close, and backed up the SQLite state to `web-data\backups\20261106-010321-login-reset`. A targeted transaction cleared the active lockout and reset the failed count for the one affected row. Removed the maintenance file to bring the app back with fresh in-memory counters.
- Confirmed zero remaining active lockouts or enabled-account failure counters. The pinned HTTPS health endpoint returned ok and the login page returned 200. A signed-in attempt was not performed.
- This entry is the only source-tree change for the maintenance session.
