namespace AMZN.Shared.Limits;

public static class ImageUploadLimits
{
    // Keep the existing byte limits when showing sizes as MB.
    public const int BytesPerMegabyte = 1024 * 1024;

    private const int MaxFileMegabytes = 5;
    public const int MaxFileBytes = MaxFileMegabytes * BytesPerMegabyte;
    public static string MaxFileSizeLabel { get; } = $"{MaxFileMegabytes} MB";

    // Includes all files and multipart form data.
    public const int MaxRequestBytes = 25 * BytesPerMegabyte;
    public const int MaxGalleryImages = 10;
}
