using System.Text;

namespace FrameFlow.Video.UnitTests.Application
{
    public static class ArquivosFake
    {
        public static byte[] Mp4(int tamanho = 64) => Montar(tamanho, "\0\0\0\u0018ftypisom");
        public static byte[] Mov(int tamanho = 64) => Montar(tamanho, "\0\0\0\u0014ftypqt  ");
        public static byte[] Avi(int tamanho = 64) => Montar(tamanho, "RIFF\0\0\0\0AVI ");

        public static byte[] Mkv(int tamanho = 64)
        {
            var dados = new byte[tamanho];
            dados[0] = 0x1A; dados[1] = 0x45; dados[2] = 0xDF; dados[3] = 0xA3;
            return dados;
        }

        public static byte[] Texto(int tamanho = 64) => Montar(tamanho, "isto nao e um video");

        private static byte[] Montar(int tamanho, string cabecalho)
        {
            var dados = new byte[Math.Max(tamanho, cabecalho.Length)];
            Encoding.Latin1.GetBytes(cabecalho).CopyTo(dados, 0);
            return dados;
        }
    }
}
