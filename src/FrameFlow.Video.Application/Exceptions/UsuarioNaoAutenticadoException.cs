namespace FrameFlow.Video.Application.Exceptions
{
    public class UsuarioNaoAutenticadoException : Exception
    {
        public UsuarioNaoAutenticadoException()
            : base("Não foi possível identificar o usuário autenticado.") { }
    }
}
