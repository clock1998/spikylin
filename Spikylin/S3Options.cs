namespace Spikylin
{
    public sealed class S3Options
    {
        public string Endpoint { get; set; } = "https://s3.spikylin.com";
        public string WebsiteEndpoint { get; set; } = "https://s3.spikylin.com";
        public string BucketName { get; set; } = string.Empty;
        public string Prefix { get; set; } = string.Empty;
        public string AccessId { get; set; } = string.Empty;
        public string AccessSecret { get; set; } = string.Empty;
    }
}
