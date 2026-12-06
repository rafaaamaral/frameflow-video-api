namespace FrameFlow.Video.Infrastructure.Storage
{
    public class StorageOptions
    {
        public const string Secao = "Storage";

        public string? ServiceUrl { get; set; }
        public string Region { get; set; } = "us-east-1";
        public string? AccessKey { get; set; }
        public string? SecretKey { get; set; }
        public bool ForcePathStyle { get; set; }
        public string OriginalBucket { get; set; } = string.Empty;
        public string BucketProcessado { get; set; } = string.Empty;
        public int TimeoutSegundos { get; set; } = 60;
        public int MaxTentativas { get; set; } = 2;
    }
}
