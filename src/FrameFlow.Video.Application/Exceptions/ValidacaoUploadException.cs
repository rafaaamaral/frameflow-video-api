namespace FrameFlow.Video.Application.Exceptions
{
    public abstract class ValidacaoUploadException : Exception
    {
        protected ValidacaoUploadException(string message) : base(message) { }
    }

    public class ArquivoInvalidoException : ValidacaoUploadException
    {
        public ArquivoInvalidoException(string message) : base(message) { }
    }

    public class ArquivoExcedeLimiteException : ValidacaoUploadException
    {
        public ArquivoExcedeLimiteException(long limiteBytes)
            : base($"O arquivo excede o tamanho máximo permitido de {limiteBytes} bytes.") { }
    }

    public class FormatoNaoSuportadoException : ValidacaoUploadException
    {
        public FormatoNaoSuportadoException(string message) : base(message) { }
    }
}
