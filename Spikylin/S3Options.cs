using System.ComponentModel.DataAnnotations;

namespace Spikylin
{
    public sealed class S3Options
    {
        [Required, Url]
        public string Endpoint { get; set; } = "https://s3.spikylin.com";

        [Required, Url]
        public string WebsiteEndpoint { get; set; } = "https://static.spikylin.com";

        [Required]
        public string BucketName { get; set; } = string.Empty;

        [Required]
        public string AccessId { get; set; } = string.Empty;

        [Required]
        public string AccessSecret { get; set; } = string.Empty;
    }
}
