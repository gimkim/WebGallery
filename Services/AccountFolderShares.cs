using Microsoft.EntityFrameworkCore;
using WebGallery.Data;
using WebGallery.Models;

namespace WebGallery.Services;

public sealed class AccountFolderShares(GalleryDbContext db)
{
    public async Task<AccountFolderShare?> FindAsync(string? id, string? recipientId)
    {
        if (!Guid.TryParseExact(id, "N", out _) || string.IsNullOrEmpty(recipientId)) return null;
        var share = await db.AccountFolderShares.AsNoTracking()
            .Include(x => x.Root).ThenInclude(x => x.Owner)
            .SingleOrDefaultAsync(x => x.Id == id && x.RecipientId == recipientId);
        return share is not null && IsCurrentRoot(share) ? share : null;
    }

    public static bool IsCurrentRoot(AccountFolderShare share) =>
        FileSystemService.PathsEqual(share.Root.PhysicalPath, share.RootPhysicalPath);

    public static string Resolve(AccountFolderShare share, string path, bool directory = true)
    {
        if (!FileSystemService.IsWithinShareScope(share.FolderPath, path))
            throw new UnauthorizedAccessException("The path is outside the shared folder.");
        return WritePaths.Resolve(share.Root, path, directory);
    }
}
