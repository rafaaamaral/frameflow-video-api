namespace FrameFlow.Video.Application.Services.Videos.DTOs
{
    public record ArquivoVideoModel(Stream Conteudo, string NomeOriginal, string ContentType, long TamanhoBytes);
}
