namespace FrameFlow.Video.Application.Services.Videos
{
    public class UploadVideoOptions
    {
        public const string Secao = "Upload";
        public const long TamanhoMaximoPadraoBytes = 100L * 1024 * 1024;

        public long MaxFileSizeBytes { get; set; } = TamanhoMaximoPadraoBytes;
    }
}
