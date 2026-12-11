using WebGallery.Models;

namespace WebGallery.ViewModels;

public sealed record SharedFoldersViewModel(
    IReadOnlyList<AccountFolderShare> Incoming, IReadOnlyList<AccountFolderShare> Outgoing, bool CanShare);

public sealed record CreateAccountFolderShareViewModel(
    string InitialPath, IReadOnlyList<ApplicationUser> Recipients);
