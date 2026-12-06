namespace FrameFlow.Video.Application.Services.Videos.DTOs
{
    public record VideoConsultaModel(
        Guid UniqueCode,
        string NomeOriginal,
        string ContentType,
        long TamanhoBytes,
        string Status,
        DateTime DataCriacao,
        DateTime DataAtualizacao,
        DateTime? DataInicioProcessamento,
        DateTime? DataFimProcessamento,
        int? TotalFrames,
        long? TamanhoZipBytes,
        string? CodigoErro,
        string? MensagemErro);
}
