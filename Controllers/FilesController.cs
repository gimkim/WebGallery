using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebGallery.Data;
using WebGallery.Models;
using WebGallery.Services;

namespace WebGallery.Controllers;

[Authorize]
[AutoValidateAntiforgeryToken]
[ResponseCache(NoStore=true, Location=ResponseCacheLocation.None)]
public sealed class FilesController(GalleryDbContext db, UserManager<ApplicationUser> users, UploadSessions uploads,
    GalleryIndexService index, ThumbnailService thumbnails, AccountFolderShares accountShares) : Controller
{
    public record FolderRequest(string Path, string Name);
    public record StartRequest(string Path, string RelativePath, long Size);
    public record MoveRequest(string Destination, string[] Paths);
    private async Task<UserRoot> Root() => await db.UserRoots.AsNoTracking().SingleOrDefaultAsync(x => x.OwnerUserId == users.GetUserId(User))
        ?? throw new InvalidOperationException("No root folder is configured for this account.");
    private string Owner => users.GetUserId(User)!;
    private string? ShareId => Request.Query.TryGetValue("shareId", out var value) ? value.ToString() : null;
    private sealed record WriteScope(UserRoot Root, AccountFolderShare? Share)
    {
        public string Boundary => Share?.FolderPath ?? FileSystemService.RootMarker(Root.Id);
        public string Resolve(string path, bool directory = true) => Share is null
            ? WritePaths.Resolve(Root, path, directory)
            : AccountFolderShares.Resolve(Share, path, directory);
    }
    private async Task<WriteScope> Scope(string? shareId)
    {
        if (shareId is null) return new WriteScope(await Root(), null);
        var share = await accountShares.FindAsync(shareId, Owner);
        if (share is not { CanEdit: true }) throw new UnauthorizedAccessException();
        WritePaths.Resolve(share.Root, share.FolderPath);
        return new WriteScope(share.Root, share);
    }
    private async Task<WriteScope> UploadScope(UploadSessions.Session session)
    {
        var scope = await Scope(session.ShareId);
        if (scope.Root.Id != session.RootId || !FileSystemService.PathsEqual(scope.Root.PhysicalPath, session.RootPath))
            throw new InvalidOperationException("The destination root changed. Restart the upload.");
        scope.Resolve(session.Destination);
        return scope;
    }
    private void Refresh(UserRoot root, string path) => index.Refresh(root.Id,
        path.Length == FileSystemService.RootMarker(root.Id).Length ? "" : path[(FileSystemService.RootMarker(root.Id).Length+1)..], true);
    private async Task<IActionResult> Run(Func<Task<object>> action)
    {
        try { return Json(await action()); }
        catch (UnauthorizedAccessException) { return StatusCode(403, new { error="Access denied. Check the application's write permissions and root folder settings." }); }
        catch (KeyNotFoundException e) { return NotFound(new { error=e.Message }); }
        catch (DirectoryNotFoundException) { return NotFound(new { error="The folder no longer exists or is unavailable." }); }
        catch (IOException) { return Conflict(new { error="File operation failed: a name may already exist, the file may be in use, or storage may be unavailable/full." }); }
        catch (InvalidOperationException e) { return BadRequest(new { error=e.Message }); }
        catch (ArgumentException) { return BadRequest(new { error="Invalid file or folder path." }); }
    }
    [HttpGet]
    public Task<IActionResult> Folders(string? path) => Run(async () => {
        var scope = await Scope(ShareId);
        path = string.IsNullOrEmpty(path) ? scope.Boundary : path;
        var physical = scope.Resolve(path);
        var children=new DirectoryInfo(physical).EnumerateDirectories().Where(d=>!FileSystemService.IsIgnoredFileSystemEntry(d.FullName) && !FileSystemService.IsReparsePoint(d.FullName))
            .OrderBy(d=>d.Name).Select(d=>new { name=d.Name,path=path+"/"+d.Name,key=GalleryIndexService.Key(path+"/"+d.Name) }).ToArray();
        var rootName = scope.Boundary == FileSystemService.RootMarker(scope.Root.Id)
            ? scope.Root.Name : scope.Boundary.Split('/')[^1];
        return new { root=scope.Boundary,rootName,rootKey=GalleryIndexService.Key(scope.Boundary),path,children };
    });
    [HttpPost]
    public Task<IActionResult> CreateFolder([FromBody] FolderRequest request) => Run(async () => {
        await uploads.Mutations.WaitAsync(HttpContext.RequestAborted);
        try {
            var scope = await Scope(ShareId);
            var root = scope.Root;
            var parent = scope.Resolve(request.Path);
            var path=Path.Combine(parent,WritePaths.Name(request.Name));
            if (Directory.Exists(path) || System.IO.File.Exists(path)) throw new IOException();
            Directory.CreateDirectory(path); Refresh(root,request.Path); return new { path=request.Path+"/"+request.Name };
        } finally { uploads.Mutations.Release(); }
    });
    [HttpPost]
    public Task<IActionResult> EnsureUploadFolder([FromBody] FolderRequest request) => Run(async () => {
        await uploads.Mutations.WaitAsync(HttpContext.RequestAborted);
        try {
            var scope = await Scope(ShareId);
            var root = scope.Root;
            scope.Resolve(request.Path);
            var logical=request.Path+"/"+WritePaths.Name(request.Name);
            var physical=scope.Resolve(logical,false);
            if(System.IO.File.Exists(physical))throw new IOException();
            Directory.CreateDirectory(physical);Refresh(root,request.Path);return new { path=logical };
        } finally { uploads.Mutations.Release(); }
    });
    [HttpPost]
    public Task<IActionResult> Start([FromBody] StartRequest request) => Run(async () => {
        var scope = await Scope(ShareId);
        scope.Resolve(request.Path);
        var relative=WritePaths.Relative(request.RelativePath);
        var target=scope.Resolve(request.Path+"/"+relative,false);
        if (System.IO.File.Exists(target) || Directory.Exists(target)) throw new IOException();
        var session=uploads.Start(Owner,scope.Root,request.Path,relative,request.Size,scope.Share?.Id);
        return new { id=session.Id,offset=0,chunkSize=UploadSessions.ChunkSize };
    });
    [HttpGet]
    public Task<IActionResult> Status(string id) => Run(async () => {
        var s=uploads.Get(Owner,id);await s.Gate.WaitAsync(HttpContext.RequestAborted);
        try {
            if (s.ShareId is null) await Root();
            else await UploadScope(s);
            return new { offset=s.Offset,complete=s.Complete,cancelled=s.Cancelled };
        } finally { s.Gate.Release(); }
    });
    [HttpPost]
    [RequestSizeLimit(UploadSessions.ChunkSize)]
    public Task<IActionResult> Chunk(string id, long offset) => Run(async () => {
        var s=uploads.Get(Owner,id);await s.Gate.WaitAsync(HttpContext.RequestAborted);
        try {
            if (s.Cancelled || s.Complete) throw new InvalidOperationException("This upload is no longer accepting data.");
            if (s.ShareId is not null) await UploadScope(s);
            if (offset!=s.Offset) return new { offset=s.Offset };
            if (Request.ContentLength is not long count || count<1 || count>UploadSessions.ChunkSize || offset+count>s.Size)
                throw new InvalidOperationException("Invalid upload segment size.");
            await using var file=new FileStream(s.Temp,FileMode.Open,FileAccess.Write,FileShare.None,65536,true);
            file.Position=offset;var buffer=new byte[65536];long received=0;
            try {
                while (received<count) {
                    var read=await Request.Body.ReadAsync(buffer.AsMemory(0,(int)Math.Min(buffer.Length,count-received)),HttpContext.RequestAborted);
                    if(read==0) throw new IOException();
                    await file.WriteAsync(buffer.AsMemory(0,read),HttpContext.RequestAborted);received+=read;
                }
                await file.FlushAsync(HttpContext.RequestAborted);s.Offset+=received;s.Updated=DateTime.UtcNow;
            } catch { file.SetLength(offset);throw; }
            return new { offset=s.Offset };
        } finally { s.Gate.Release(); }
    });
    [HttpPost]
    public Task<IActionResult> Complete(string id) => Run(async () => {
        var s=uploads.Get(Owner,id);await s.Gate.WaitAsync(HttpContext.RequestAborted);
        try {
            if (s.Complete && s.ShareId is null) return new { complete=true,path=s.Destination+"/"+s.Relative };
            if (s.Cancelled || s.Offset!=s.Size) throw new InvalidOperationException("Upload is cancelled or incomplete.");
            UserRoot root;
            var logical=s.Destination+"/"+s.Relative;string target;
            await uploads.Mutations.WaitAsync(HttpContext.RequestAborted);
            try {
                var scope = await UploadScope(s);
                root = scope.Root;
                if (s.Complete) return new { complete=true,path=logical };
                target=scope.Resolve(logical,false);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                scope.Resolve(FileSystemService.GetParent(logical)!);
                // Stage on the destination filesystem; only the final rename exposes the file.
                var stage=Path.Combine(Path.GetDirectoryName(target)!,UploadSessions.PublishName(s.Id));
                await System.IO.File.WriteAllTextAsync(UploadSessions.JournalPath(s),System.Text.Json.JsonSerializer.Serialize(
                    new UploadSessions.PublishJournal(s.Id,root.OwnerUserId,root.Id,root.PhysicalPath,FileSystemService.GetParent(logical)!)),HttpContext.RequestAborted);
                try {
                    await using (var input=System.IO.File.OpenRead(s.Temp))
                    await using (var output=new FileStream(stage,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,true))
                        await input.CopyToAsync(output,HttpContext.RequestAborted);
                    var assigned=await UploadScope(s);
                    assigned.Resolve(FileSystemService.GetParent(logical)!);
                    System.IO.File.Move(stage,target,false);s.Complete=true;s.Updated=DateTime.UtcNow;
                } finally {
                    if(System.IO.File.Exists(stage)) System.IO.File.Delete(stage);
                    if(System.IO.File.Exists(UploadSessions.JournalPath(s)))System.IO.File.Delete(UploadSessions.JournalPath(s));
                }
                System.IO.File.Delete(s.Temp);
            } finally { uploads.Mutations.Release(); }
            Refresh(root,s.Destination);Refresh(root,FileSystemService.GetParent(logical)!);
            string? warning=null;
            if(FileSystemService.HasThumbnail(Path.GetExtension(target))) {
                try { await thumbnails.GetOrCreateAsync(root.OwnerUserId,target,ThumbnailPriority.Normal,CancellationToken.None); }
                catch { warning="Upload saved, but the thumbnail could not be created. It will retry when viewed."; }
            }
            return new { complete=true,path=logical,warning };
        } finally { s.Gate.Release(); }
    });
    [HttpPost]
    public Task<IActionResult> Cancel(string id) => Run(async () => {
        var s=uploads.Get(Owner,id);await s.Gate.WaitAsync(HttpContext.RequestAborted);
        try { if(!s.Complete) { s.Cancelled=true;if(System.IO.File.Exists(s.Temp))System.IO.File.Delete(s.Temp); }return new { cancelled=!s.Complete,complete=s.Complete }; }
        finally { s.Gate.Release(); }
    });
    [HttpPost]
    public Task<IActionResult> Move([FromBody] MoveRequest request) => Run(async () => {
        if(request.Paths is not { Length: >0 and <=1000 }) throw new InvalidOperationException("Select 1–1000 items.");
        await uploads.Mutations.WaitAsync(HttpContext.RequestAborted);
        try {
            var scope = await Scope(ShareId);
            var root = scope.Root;
            var target = scope.Resolve(request.Destination);
            var operations=request.Paths.Distinct(FileSystemService.PathComparer).Select(path=>{
                var from=scope.Resolve(path,false);
                var directory=Directory.Exists(from);
                if(!directory && !System.IO.File.Exists(from)) throw new InvalidOperationException("The source item no longer exists.");
                if(FileSystemService.PathsEqual(path,scope.Boundary))
                    throw new InvalidOperationException("The root of this view cannot be moved.");
                if(directory && FileSystemService.IsWithinShareScope(path,request.Destination))
                    throw new InvalidOperationException("A folder cannot be moved into itself or one of its descendants.");
                if(directory && uploads.HasActiveUploadInside(root.Id,path))
                    throw new InvalidOperationException("This folder has active uploads. Finish or cancel them before moving it.");
                var name=WritePaths.Name(Path.GetFileName(from));var to=Path.Combine(target,name);
                if(FileSystemService.PathsEqual(from,to) || System.IO.File.Exists(to) || Directory.Exists(to)) throw new IOException();
                return (path,from,to,directory);
            }).ToList();
            if(operations.Any(a=>a.directory && operations.Any(b=>a.path!=b.path && FileSystemService.IsWithinShareScope(a.path,b.path))))
                throw new InvalidOperationException("Do not move a folder and its contents in the same batch.");
            if(operations.Select(x=>x.to).Distinct(FileSystemService.PathComparer).Count()!=operations.Count) throw new IOException();
            var moved=new List<string>();string? error=null;
            foreach(var op in operations) {
                try {
                    scope.Resolve(op.path,false);scope.Resolve(request.Destination);
                    if(op.directory)Directory.Move(op.from,op.to);else System.IO.File.Move(op.from,op.to,false);
                    moved.Add(op.path);
                }
                catch(IOException) { error="Some files could not be moved (in use, name conflict or storage error). Completed moves were retained.";break; }
                catch(UnauthorizedAccessException) { error="Some files could not be moved: permission denied. Completed moves were retained.";break; }
            }
            foreach(var parent in moved.Select(x=>FileSystemService.GetParent(x)!).Append(request.Destination).Distinct())Refresh(root,parent);
            return new { moved,error };
        } finally { uploads.Mutations.Release(); }
    });
}
