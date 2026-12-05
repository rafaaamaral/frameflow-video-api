namespace FrameFlow.Video.Application.Exceptions
{
    public class PublicacaoEventoException : Exception
    {
        public PublicacaoEventoException(string message, Exception? innerException = null)
            : base(message, innerException) { }
    }
}
