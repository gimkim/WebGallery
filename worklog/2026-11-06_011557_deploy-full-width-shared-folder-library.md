# Deploy the full-width Shared Folders gallery

On 2026-11-06 at 01:15 Asia/Bangkok, deployed the full-width received-folder gallery, including its search, sort, permission filter, density, and Grid/List controls, to Windows NAS.

- Published Windows-IIS and checked required files and runtime-state exclusions. Publish reported existing ImageSharp audit warnings.
- The deployment script backed up, copied, and hash-verified the application while preserving NAS-specific config. Backup is under `web-data\backups\20261106-011531-index-deploy`.
- Pinned HTTPS returned healthy status, and Shared Folders returned a 302 redirect for an unauthenticated request. The live stylesheet, site script, and SPA router matched the published bytes.
- The preceding worklog records the authenticated local Edge test. Live checks in this session covered HTTPS, the sign-in gate, and served assets. This entry is the only source-tree edit for this deployment.
