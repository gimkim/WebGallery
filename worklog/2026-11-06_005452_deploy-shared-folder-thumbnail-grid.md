# Deploy shared folder thumbnail grid

On 2026-11-06 at 00:54 Asia/Bangkok, deployed the Shared with me thumbnail grid to Windows NAS.

- Published the Windows-IIS profile and checked for required assets and excluded runtime state. Publish reported existing ImageSharp package audit warnings.
- The deployment script copied and hash-verified the application while preserving NAS config. The backup is under `web-data\backups\20261106-005424-index-deploy`.
- Pinned HTTPS returned healthy status. Shared Folders returned 302 to unauthenticated requests and the account thumbnail request returned 404. The live stylesheet and site script matched the publish output byte-for-byte.
- Signed-in grid and cover behavior were verified in the preceding local Edge session. Production verification in this session covered HTTP and assets.
- This worklog is the only source-tree edit for this deployment session.
