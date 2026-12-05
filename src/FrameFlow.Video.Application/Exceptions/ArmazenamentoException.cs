namespace FrameFlow.Video.Application.Exceptions
{
    public class ArmazenamentoException : Exception
    {
        public ArmazenamentoException(string message, Exception? innerException = null)
            : base(message, innerException) { }
    }
}
