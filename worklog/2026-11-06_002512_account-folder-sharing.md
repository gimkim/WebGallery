# Account folder sharing

## Request and behavior

On 2026-11-06 at 00:25 Asia/Bangkok, added sharing for one or more selected folders to an existing Gallery account. The owner opens Share → Share folders with users, picks up to 100 folders from the tree, and selects Read-only or Edit. Shared Folders shows received grants and grants the owner sent. The owner can remove access there, or select the same folder and recipient again to update its permission.

Read-only grants support browsing and downloads. Edit adds the existing create-folder, upload, and move tools within each granted folder. Grants follow a logical folder path inside the pinned configured root. Ownership and public link management stay with the owner. A recipient can use Shared Folders without a personal gallery root.

## Implementation

- AccountFolderShare, AccountFolderShares, GalleryDbContext, DatabaseInitializer, and Program add persistent recipient-bound grants and idempotent SQLite setup.
- SharedFoldersController, SharedFoldersViewModels, Views/SharedFolders, and account-folder-picker.js implement the recipient selector, expandable folder picker, and incoming/outgoing views.
- GalleryController, GalleryViewModels, the gallery and layout views, and spa-router.js add the account-scoped browser and media routes. Account requests check current recipient and path scope, use no-store, and skip saved SPA snapshots.
- FilesController, UploadSessions, and file-operations.js apply the current grant to create, upload, and move. Upload sessions recheck the grant and root during transfer and publication. Existing writes remain antiforgery-protected.
- AGENTS.md records the grant and authorization rules. tests/account-folder-share-browser.cjs exercises the feature against a fresh isolated app on port 5307.

## Validation and delivery

Release build, JavaScript syntax checks, and git diff whitespace checks passed. The build reported existing ImageSharp package audit warnings. Headless Edge with three signed-in fixture accounts and an anonymous context verified multi-folder selection, discovery in Shared Folders, scoped downloads, account and traversal rejection, Read-only write rejection, Edit folder creation through the UI, scoped moves and upload publication through the file endpoints, denial after permission downgrade during an upload, and denial after revocation.

Source changes are local. Production deployment, production ACL behavior, and live NAS browser validation remain pending.
