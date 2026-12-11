namespace WebGallery.Models;

public sealed class AccountFolderShare
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public int RootId { get; set; }
    public UserRoot Root { get; set; } = null!;
    public required string RootPhysicalPath { get; set; }
    public required string FolderPath { get; set; }
    public required string FolderKey { get; set; }
    public required string RecipientId { get; set; }
    public ApplicationUser Recipient { get; set; } = null!;
    public bool CanEdit { get; set; }
}
