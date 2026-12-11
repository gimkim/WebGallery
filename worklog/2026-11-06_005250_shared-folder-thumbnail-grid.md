# Shared folder thumbnail grid

On 2026-11-06 at 00:52 Asia/Bangkok, changed Shared with me from text rows to a responsive grid. Each card opens the shared folder and displays the folder name, sharing account, and permission. The card shows one direct-child cover when available and a folder icon otherwise.

GalleryController, FileSystemService, and the Shared Folders view use the existing thumbnail pipeline with a recipient-scoped cover request. The request validates both the folder and cover file. site.js treats an empty cover response as a completed placeholder. site.css adds responsive tracks and cover styling. AGENTS.md records the design, and tests/account-folder-share-browser.cjs now includes cover validation.

Release build, JavaScript syntax, and whitespace checks passed. The build reported existing ImageSharp audit warnings. Headless Edge verified the 1,102-folder grid, decoded a real fixture thumbnail, checked the folder icon fallback, and verified the cover URL returned 404 for another account and after revocation. The existing sharing and scoped editing checks also passed.

The test used an isolated local app. NAS deployment and signed-in verification on the NAS are pending.
