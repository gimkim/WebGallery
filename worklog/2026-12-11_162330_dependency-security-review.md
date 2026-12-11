# Dependency security review

2026-12-11 16:23:30 +07:00. Recorded the read-only dependency audit. NuGet flagged ImageSharp 3.1.12 in the web project and ThumbService, including CVE-2026-106116 and CVE-2026-106118. Candidate ImageSharp 3.2.1 requires checking the build-time licensing rules. Identity EF Core should move to 10.0.16 for CVE-2026-136581. Also track the shared ASP.NET Core servicing update and the separately bundled native SQLite version.

Recheck the exact runtime and deployed binaries during remediation. No dependency upgrade, build, exploit reproduction, or deployment was performed for this review.
