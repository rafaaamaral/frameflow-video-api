namespace FrameFlow.Video.Application.Services.Videos.DTOs
{
    public record VideoCriadoModel(
        Guid UniqueCode,
        string NomeOriginal,
        string ContentType,
        long TamanhoBytes,
        string Status,
        DateTime DataCriacao);
}
