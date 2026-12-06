namespace FrameFlow.Video.Application.Interfaces.Services
{
    public interface IStorageService
    {
        Task EnviarAsync(string storageKey, Stream conteudo, string contentType, CancellationToken cancellationToken);
        Task ExcluirAsync(string storageKey, CancellationToken cancellationToken);
        Task<Stream> ObterLeituraZipProcessadoAsync(string storageKeyZip, CancellationToken cancellationToken);
    }
}
