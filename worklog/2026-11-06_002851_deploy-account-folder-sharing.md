# Deploy account folder sharing to Windows NAS

On 2026-11-06 at 00:28 Asia/Bangkok, deployed the Shared Folders release requested in the preceding session.

- Published with Windows-IIS and verified that the output contains the application, IIS config, and folder picker script. Checked the output for development settings, credentials, database files, and packaged archives. Publish reported the existing ImageSharp audit warnings.
- Copied and hash-verified the application at `\\Gimkim-nas\c\Users\tatsa\web\imagegallery` using the established deployment script. The NAS-specific appsettings.json and web.config hashes matched their pre-deploy values. The script backed up the app and persistent state under `web-data\backups\20261106-002813-index-deploy`.
- Verified HTTPS with the production hostname pinned to the NAS IP. Health returned ok, Shared Folders redirected an anonymous request to login, and the login page returned 200. The served account-folder-picker.js and spa-router.js bytes matched the publish output.
- The previous session covers signed-in three-account browser validation on a local fixture. This deployment session verified live HTTPS and the sign-in gate. Signed-in use of Shared Folders on the NAS was not exercised.
- Source changes for this deployment session consist of this worklog entry.
