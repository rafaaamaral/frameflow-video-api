namespace FrameFlow.Video.Application.Events
{
    public record ProcessamentoVideoSolicitado(
        Guid EventId,
        int EventVersion,
        Guid VideoUniqueCode,
        Guid UsuarioUniqueCode,
        string StorageKey,
        string NomeOriginal,
        DateTime DataOcorrencia)
    {
        public const int VersaoAtual = 1;
    }
}
