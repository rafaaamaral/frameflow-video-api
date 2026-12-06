namespace FrameFlow.Video.Application.Services.Videos.DTOs
{
    public record VideoDownloadModel(
        Stream Conteudo,
        string ContentType,
        string NomeArquivo);
}
