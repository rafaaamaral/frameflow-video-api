using FrameFlow.Video.Application.Exceptions;
using FrameFlow.Video.Application.Services.Videos.DTOs;
using System.Text;

namespace FrameFlow.Video.Application.Services.Videos
{
    internal static class ValidadorArquivoVideo
    {
        private const int BytesAssinatura = 12;

        private static readonly Dictionary<string, string[]> ContentTypesPorExtensao = new(StringComparer.OrdinalIgnoreCase)
        {
            [".mp4"] = ["video/mp4"],
            [".mov"] = ["video/quicktime"],
            [".avi"] = ["video/x-msvideo", "video/avi", "video/msvideo"],
            [".mkv"] = ["video/x-matroska", "video/matroska"]
        };

        private static readonly string[] AtomosMov = ["ftyp", "moov", "mdat", "wide", "free", "skip"];

        public static async Task<string> ValidarAsync(
            ArquivoVideoModel? arquivo,
            string nomeSanitizado,
            long limiteBytes,
            CancellationToken cancellationToken)
        {
            if (arquivo is null || arquivo.Conteudo is null)
                throw new ArquivoInvalidoException("O arquivo é obrigatório.");

            if (arquivo.TamanhoBytes <= 0)
                throw new ArquivoInvalidoException("O arquivo não pode ser vazio.");

            if (arquivo.TamanhoBytes > limiteBytes)
                throw new ArquivoExcedeLimiteException(limiteBytes);

            if (string.IsNullOrWhiteSpace(nomeSanitizado))
                throw new ArquivoInvalidoException("O nome do arquivo é inválido.");

            var extensao = Path.GetExtension(nomeSanitizado).ToLowerInvariant();
            if (!ContentTypesPorExtensao.TryGetValue(extensao, out var contentTypesPermitidos))
                throw new FormatoNaoSuportadoException("Formato de arquivo não suportado. Formatos permitidos: MP4, MOV, AVI e MKV.");

            var contentType = NormalizarContentType(arquivo.ContentType);
            if (!contentTypesPermitidos.Contains(contentType))
                throw new FormatoNaoSuportadoException("O tipo do arquivo é incompatível com a extensão informada.");

            if (!arquivo.Conteudo.CanRead || !arquivo.Conteudo.CanSeek)
                throw new ArquivoInvalidoException("O conteúdo do arquivo não pôde ser lido.");

            var cabecalho = new byte[BytesAssinatura];
            arquivo.Conteudo.Position = 0;
            var lidos = await arquivo.Conteudo.ReadAtLeastAsync(cabecalho, BytesAssinatura, throwOnEndOfStream: false, cancellationToken);
            arquivo.Conteudo.Position = 0;

            if (!AssinaturaCompativel(extensao, cabecalho.AsSpan(0, lidos)))
                throw new ArquivoInvalidoException("O conteúdo do arquivo é incompatível com o formato declarado.");

            return extensao;
        }

        public static string NormalizarContentType(string? contentType) =>
            (contentType ?? string.Empty).Split(';')[0].Trim().ToLowerInvariant();

        private static bool AssinaturaCompativel(string extensao, ReadOnlySpan<byte> cabecalho)
        {
            if (cabecalho.Length < BytesAssinatura)
                return false;

            return extensao switch
            {
                ".mp4" => Texto(cabecalho, 4, 4) == "ftyp",
                ".mov" => AtomosMov.Contains(Texto(cabecalho, 4, 4)),
                ".avi" => Texto(cabecalho, 0, 4) == "RIFF" && Texto(cabecalho, 8, 4) == "AVI ",
                ".mkv" => cabecalho[0] == 0x1A && cabecalho[1] == 0x45 && cabecalho[2] == 0xDF && cabecalho[3] == 0xA3,
                _ => false
            };
        }

        private static string Texto(ReadOnlySpan<byte> bytes, int inicio, int tamanho) =>
            Encoding.ASCII.GetString(bytes.Slice(inicio, tamanho));
    }
}
