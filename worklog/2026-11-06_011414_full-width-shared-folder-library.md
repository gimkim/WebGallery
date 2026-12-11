# Full-width Shared Folders gallery

On 2026-11-06 at 01:14 Asia/Bangkok, addressed the report that received folder cards were squeezed into the right-hand column. The shared list previously inherited the two-column access panel layout.

Shared with me now spans the main content area. It opens with four larger desktop cards per row and adapts to smaller screens. The sticky toolbar supports live search by folder or owner, permission filtering, ascending/descending name and owner sort, Grid/List, and density controls. View, sort, and density preferences are saved separately from Photos. Shared by me appears below the received gallery.

Changed Views/SharedFolders/Index.cshtml, wwwroot/css/site.css, wwwroot/js/site.js, and wwwroot/js/spa-router.js. Reused the Gallery filter, density and thumbnail handlers. The received list stays outside the SPA snapshot cache. Updated AGENTS.md and the existing account share browser regression.

Release build, JavaScript syntax, and whitespace checks passed. The build reported existing ImageSharp audit warnings. Headless Edge with 1,102 received folders verified full-width layout at 1434px with four cards at least 230px wide, no grid overflow at 390px, search by folder and owner, permission filtering and reset, descending sort, density adjustment, List view, and real cover loading. Existing account access and revocation tests also passed. These checks used an isolated local app. NAS deployment remains pending.
