using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebGallery.Data;
using WebGallery.Models;
using WebGallery.Services;
using WebGallery.ViewModels;

namespace WebGallery.Controllers;

[Authorize]
[AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class SharedFoldersController(GalleryDbContext db, UserManager<ApplicationUser> users,
    UploadSessions uploads) : Controller
{
    public async Task<IActionResult> Index()
    {
        var actor = users.GetUserId(User);
        var shares = await db.AccountFolderShares.AsNoTracking()
            .Where(x => x.RecipientId == actor || x.Root.OwnerUserId == actor)
            .Include(x => x.Root).ThenInclude(x => x.Owner)
            .Include(x => x.Recipient)
            .OrderBy(x => x.FolderPath)
            .ToListAsync();
        return View(new SharedFoldersViewModel(
            shares.Where(x => x.RecipientId == actor && AccountFolderShares.IsCurrentRoot(x)).ToList(),
            shares.Where(x => x.Root.OwnerUserId == actor).ToList(),
            await db.UserRoots.AnyAsync(x => x.OwnerUserId == actor)));
    }

    [HttpGet]
    public async Task<IActionResult> Create(string? path)
    {
        var actor = users.GetUserId(User);
        var root = await db.UserRoots.AsNoTracking().SingleOrDefaultAsync(x => x.OwnerUserId == actor);
        if (root is null) return NotFound();
        var marker = FileSystemService.RootMarker(root.Id);
        path = string.IsNullOrEmpty(path) ? marker : path;
        var recipients = await db.Users.AsNoTracking().Where(x => x.Id != actor).OrderBy(x => x.UserName).ToListAsync();
        return View(new CreateAccountFolderShareViewModel(path, recipients));
    }

    [HttpGet]
    public async Task<IActionResult> Existing(string recipientId)
    {
        var actor = users.GetUserId(User);
        var grants = await db.AccountFolderShares.AsNoTracking()
            .Where(x => x.Root.OwnerUserId == actor && x.RecipientId == recipientId)
            .Select(x => new { x.FolderKey, x.CanEdit, x.RootPhysicalPath, CurrentRoot = x.Root.PhysicalPath })
            .ToListAsync();
        return Json(grants
            .Where(x => FileSystemService.PathsEqual(x.RootPhysicalPath, x.CurrentRoot))
            .Select(x => new { key = x.FolderKey, x.CanEdit }));
    }

    [HttpPost]
    [RequestFormLimits(ValueCountLimit = int.MaxValue)]
    public async Task<IActionResult> Create(string? path, string? recipientId, string? permission, string[] folders)
    {
        var actor = users.GetUserId(User);
        if (string.IsNullOrEmpty(recipientId) || actor == recipientId || permission is not ("read" or "edit")
            || folders is not { Length: > 0 }) {
            TempData["Error"] = "Choose an account, a permission, and at least one folder.";
            return RedirectToAction(nameof(Create), new { path });
        }

        await uploads.Mutations.WaitAsync(HttpContext.RequestAborted);
        try {
            var root = await db.UserRoots.AsNoTracking().SingleOrDefaultAsync(x => x.OwnerUserId == actor);
            if (root is null || !await db.Users.AnyAsync(x => x.Id == recipientId)) return NotFound();
            var selected = folders.Distinct(FileSystemService.PathComparer).ToArray();
            foreach (var folder in selected) WritePaths.Resolve(root, folder);

            var existing = await db.AccountFolderShares
                .Where(x => x.RootId == root.Id && x.RecipientId == recipientId)
                .ToDictionaryAsync(x => x.FolderKey);
            var added = 0;
            foreach (var folder in selected) {
                var key = GalleryIndexService.Key(folder);
                if (!existing.TryGetValue(key, out var share)) {
                    share = new AccountFolderShare {
                        RootId = root.Id, RecipientId = recipientId, FolderPath = folder,
                        FolderKey = key, RootPhysicalPath = root.PhysicalPath
                    };
                    db.AccountFolderShares.Add(share);
                } else if (FileSystemService.PathsEqual(share.RootPhysicalPath, root.PhysicalPath)) {
                    continue;
                }
                share.RootPhysicalPath = root.PhysicalPath;
                share.FolderPath = folder;
                share.CanEdit = permission == "edit";
                added++;
            }
            await db.SaveChangesAsync();
            TempData["Success"] = added > 0 ? $"Shared {added} folder(s)." : "These folders are already shared with this account.";
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException) {
            TempData["Error"] = "One or more folders are unavailable or outside your shareable gallery.";
            return RedirectToAction(nameof(Create), new { path });
        }
        finally { uploads.Mutations.Release(); }
    }

    [HttpPost]
    public async Task<IActionResult> ChangePermission(string id, string? permission)
    {
        if (permission is not ("read" or "edit")) return BadRequest();
        await uploads.Mutations.WaitAsync(HttpContext.RequestAborted);
        try {
            var actor = users.GetUserId(User);
            var share = await db.AccountFolderShares.Include(x => x.Root)
                .SingleOrDefaultAsync(x => x.Id == id && x.Root.OwnerUserId == actor);
            if (share is null || !AccountFolderShares.IsCurrentRoot(share)) return NotFound();
            share.CanEdit = permission == "edit";
            await db.SaveChangesAsync();
            TempData["Success"] = "Folder permission updated.";
            return RedirectToAction(nameof(Index));
        }
        finally { uploads.Mutations.Release(); }
    }

    [HttpPost]
    public async Task<IActionResult> Revoke(string id)
    {
        await uploads.Mutations.WaitAsync(HttpContext.RequestAborted);
        try {
            var actor = users.GetUserId(User);
            var removed = await db.AccountFolderShares.Where(x => x.Id == id && x.Root.OwnerUserId == actor).ExecuteDeleteAsync();
            if (removed == 0) return NotFound();
            TempData["Success"] = "Folder access removed.";
            return RedirectToAction(nameof(Index));
        }
        finally { uploads.Mutations.Release(); }
    }
}
