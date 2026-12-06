namespace FrameFlow.Video.Application.Exceptions
{
    public class VideoNaoEncontradoException : Exception
    {
        public VideoNaoEncontradoException() : base("Vídeo não encontrado.")
        {
        }
    }
}
