namespace WebGallery.Services;

public sealed class ThumbnailFailedPendingException : Exception
{
    public ThumbnailFailedPendingException() : base("Thumbnail failed previously. Use Retry failed in Management to try again.") { }
}
