namespace Spikylin.Features.Shared
{
    public static class Helper
    {
        private const string OriginalPrefix = "gallery/";
        private const string ThumbnailPrefix = "gallery-thumbnail/";
        private static readonly string[] ImageExtensions = { ".avif", ".gif", ".jpeg", ".jpg", ".png", ".webp" };
        public static Uri BuildUri(string baseurl, string key)
        {
            var endpoint = baseurl.TrimEnd('/');
            var escapedKey = string.Join('/', key.Split('/').Select(Uri.EscapeDataString));
            return new Uri($"{endpoint}/{escapedKey}", UriKind.Absolute);
        }
        public static bool IsImage(string key) => ImageExtensions.Contains(Path.GetExtension(key), StringComparer.OrdinalIgnoreCase);

        public static string BuildThumbnailKey(string sourceKey)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(sourceKey);
            if (!sourceKey.StartsWith(OriginalPrefix, StringComparison.Ordinal))
            {
                throw new ArgumentException($"Source key must start with '{OriginalPrefix}'.", nameof(sourceKey));
            }

            var relativeKey = sourceKey[OriginalPrefix.Length..];
            var extension = Path.GetExtension(relativeKey);
            if (string.IsNullOrEmpty(relativeKey) || string.IsNullOrEmpty(extension))
            {
                throw new ArgumentException("Source key must include a file name and extension.", nameof(sourceKey));
            }

            return $"{ThumbnailPrefix}{relativeKey[..^extension.Length]}.webp";
        }
    }
}
