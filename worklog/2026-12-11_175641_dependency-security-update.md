# WebGallery dependency security update

Logged at 17:56:41 ICT on December 11, 2026. The user requested dependency updates, build, redeployment on the Windows NAS, and Git publication. The user confirmed that no Six Labors license was available and asked to proceed with the other updates.

- Updated ASP.NET Core Identity EF Core and EF Core SQLite to 10.0.16 in `WebGallery.csproj`. Selected the SQLite provider configuration 3.0.5 and native SourceGear SQLite 3.55.0 explicitly. Updated the shared NAS FFmpeg and FFprobe binaries to 9.1, alongside the coordinated DvrWeb upgrade.
- The Windows-IIS and Linux-Docker publishes completed with SDK 10.0.405. GalleryIndexHarness passed initial indexing, cached reads, refresh, authorization, file changes and unavailable-root handling. The isolated provider probe loaded SQLite 3.55.0. The restore still reports six ImageSharp 3.1.12 advisories.
- Deployed the Windows NAS binary and manifest payload to the existing IIS application. The deployment verified the artifact hashes and preserved production assets, web.config, appsettings, database, and keys. The local HTTPS health endpoint returned 200. The offline backup is under `web-data/backups/dependency-security-20261211-175652`.
- ImageSharp and the separate ThumbService remain pending until a license key is available. The Linux bundle was built locally. This deployment targeted the Windows NAS. No browser test was performed.
