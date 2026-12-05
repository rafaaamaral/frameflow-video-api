using System.Text;

namespace FrameFlow.Video.Application.Services.Videos
{
    internal static class NomeArquivoSanitizer
    {
        private const string CaracteresInvalidos = "<>:\"/\\|?*";
        private const int TamanhoMaximo = 255;

        public static string Sanitizar(string? nome)
        {
            if (string.IsNullOrWhiteSpace(nome))
                return string.Empty;

            var normalizado = nome.Replace('\\', '/');
            normalizado = normalizado[(normalizado.LastIndexOf('/') + 1)..];

            var sb = new StringBuilder(normalizado.Length);
            foreach (var c in normalizado)
            {
                if (char.IsControl(c) || CaracteresInvalidos.Contains(c))
                    continue;
                sb.Append(c);
            }

            var resultado = sb.ToString().Trim().Trim('.').Trim();

            if (resultado.Length > TamanhoMaximo)
            {
                var extensao = Path.GetExtension(resultado);
                if (extensao.Length >= TamanhoMaximo)
                    extensao = string.Empty;
                resultado = resultado[..(TamanhoMaximo - extensao.Length)] + extensao;
            }

            return resultado;
        }
    }
}
