namespace FrameFlow.Video.Application.Exceptions
{
    public class VideoNaoConcluidoException : Exception
    {
        public VideoNaoConcluidoException() : base("O vídeo ainda não foi concluído para download.")
        {
        }
    }
}
