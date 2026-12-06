using FrameFlow.Video.Domain.Common.Entities;
using FrameFlow.Video.Domain.Exceptions;

namespace FrameFlow.Video.Domain.Aggregates.Videos
{
    public class Video : BaseDomain
    {
        public const int NomeOriginalMaxLength = 255;
        public const int ContentTypeMaxLength = 100;
        public const int StorageKeyMaxLength = 500;
        public const int CodigoErroMaxLength = 100;
        public const int MensagemErroMaxLength = 1000;

        public Guid UsuarioUniqueCode { get; private set; }
        public string NomeOriginal { get; private set; } = string.Empty;
        public string ContentType { get; private set; } = string.Empty;
        public long TamanhoBytes { get; private set; }
        public string StorageKey { get; private set; } = string.Empty;
        public string? StorageKeyZip { get; private set; }
        public int? TotalFrames { get; private set; }
        public long? TamanhoZipBytes { get; private set; }
        public StatusVideo Status { get; private set; }
        public DateTime? DataInicioProcessamento { get; private set; }
        public DateTime? DataFimProcessamento { get; private set; }
        public string? CodigoErro { get; private set; }
        public string? MensagemErro { get; private set; }
        public DateTime DataCriacao { get; private set; }
        public DateTime DataAtualizacao { get; private set; }

        private Video() { }

        public static Video Criar(
            Guid uniqueCode,
            Guid usuarioUniqueCode,
            string nomeOriginal,
            string contentType,
            long tamanhoBytes,
            string storageKey)
        {
            if (uniqueCode == Guid.Empty)
                throw new DomainException("O código único do vídeo é obrigatório.");

            if (usuarioUniqueCode == Guid.Empty)
                throw new DomainException("O proprietário do vídeo é obrigatório.");

            if (string.IsNullOrWhiteSpace(nomeOriginal))
                throw new DomainException("O nome original do vídeo é obrigatório.");

            if (nomeOriginal.Length > NomeOriginalMaxLength)
                throw new DomainException($"O nome original do vídeo deve ter no máximo {NomeOriginalMaxLength} caracteres.");

            if (string.IsNullOrWhiteSpace(contentType))
                throw new DomainException("O tipo do arquivo é obrigatório.");

            if (contentType.Length > ContentTypeMaxLength)
                throw new DomainException($"O tipo do arquivo deve ter no máximo {ContentTypeMaxLength} caracteres.");

            if (tamanhoBytes <= 0)
                throw new DomainException("O tamanho do vídeo deve ser maior que zero.");

            if (string.IsNullOrWhiteSpace(storageKey))
                throw new DomainException("A chave de armazenamento é obrigatória.");

            if (storageKey.Length > StorageKeyMaxLength)
                throw new DomainException($"A chave de armazenamento deve ter no máximo {StorageKeyMaxLength} caracteres.");

            var agora = DateTime.UtcNow;

            return new Video
            {
                UniqueCode = uniqueCode,
                UsuarioUniqueCode = usuarioUniqueCode,
                NomeOriginal = nomeOriginal,
                ContentType = contentType,
                TamanhoBytes = tamanhoBytes,
                StorageKey = storageKey,
                Status = StatusVideo.Pendente,
                DataCriacao = agora,
                DataAtualizacao = agora
            };
        }

        public ResultadoTransicaoStatusVideo IniciarProcessamento(DateTime dataOcorrencia)
        {
            ValidarDataUtc(dataOcorrencia, "A data de início do processamento");

            if (Status is StatusVideo.Concluido or StatusVideo.Erro)
                return ResultadoTransicaoStatusVideo.Ignorado;

            if (Status == StatusVideo.Processando)
                return ResultadoTransicaoStatusVideo.Ignorado;

            Status = StatusVideo.Processando;
            DataInicioProcessamento = dataOcorrencia;
            DataAtualizacao = dataOcorrencia;

            return ResultadoTransicaoStatusVideo.Alterado;
        }

        public ResultadoTransicaoStatusVideo ConcluirProcessamento(
            string storageKeyZip,
            int totalFrames,
            long tamanhoZipBytes,
            DateTime dataOcorrencia)
        {
            ValidarDadosConclusao(storageKeyZip, totalFrames, tamanhoZipBytes, dataOcorrencia);

            if (Status == StatusVideo.Concluido)
            {
                var ehDuplicado =
                    string.Equals(StorageKeyZip, storageKeyZip, StringComparison.Ordinal) &&
                    TotalFrames == totalFrames &&
                    TamanhoZipBytes == tamanhoZipBytes &&
                    DataFimProcessamento == dataOcorrencia;

                return ehDuplicado
                    ? ResultadoTransicaoStatusVideo.Ignorado
                    : ResultadoTransicaoStatusVideo.Conflito;
            }

            if (Status == StatusVideo.Erro)
                return ResultadoTransicaoStatusVideo.Conflito;

            ValidarDataFinalNaoAnteriorAoInicio(dataOcorrencia);

            Status = StatusVideo.Concluido;
            StorageKeyZip = storageKeyZip;
            TotalFrames = totalFrames;
            TamanhoZipBytes = tamanhoZipBytes;
            DataFimProcessamento = dataOcorrencia;
            CodigoErro = null;
            MensagemErro = null;
            DataAtualizacao = dataOcorrencia;

            return ResultadoTransicaoStatusVideo.Alterado;
        }

        public ResultadoTransicaoStatusVideo FalharProcessamento(
            string codigoErro,
            string mensagemErro,
            DateTime dataOcorrencia)
        {
            ValidarDadosFalha(codigoErro, mensagemErro, dataOcorrencia);

            if (Status == StatusVideo.Erro)
            {
                var ehDuplicado =
                    string.Equals(CodigoErro, codigoErro, StringComparison.Ordinal) &&
                    string.Equals(MensagemErro, mensagemErro, StringComparison.Ordinal) &&
                    DataFimProcessamento == dataOcorrencia;

                return ehDuplicado
                    ? ResultadoTransicaoStatusVideo.Ignorado
                    : ResultadoTransicaoStatusVideo.Conflito;
            }

            if (Status == StatusVideo.Concluido)
                return ResultadoTransicaoStatusVideo.Conflito;

            ValidarDataFinalNaoAnteriorAoInicio(dataOcorrencia);

            Status = StatusVideo.Erro;
            CodigoErro = codigoErro;
            MensagemErro = mensagemErro;
            DataFimProcessamento = dataOcorrencia;
            StorageKeyZip = null;
            TotalFrames = null;
            TamanhoZipBytes = null;
            DataAtualizacao = dataOcorrencia;

            return ResultadoTransicaoStatusVideo.Alterado;
        }

        private void ValidarDadosConclusao(string storageKeyZip, int totalFrames, long tamanhoZipBytes, DateTime dataOcorrencia)
        {
            if (string.IsNullOrWhiteSpace(storageKeyZip))
                throw new DomainException("A chave de armazenamento do arquivo ZIP é obrigatória.");

            if (storageKeyZip.Length > StorageKeyMaxLength)
                throw new DomainException($"A chave de armazenamento do arquivo ZIP deve ter no máximo {StorageKeyMaxLength} caracteres.");

            var storageKeyEsperada = $"{UsuarioUniqueCode:D}/{UniqueCode:D}.zip";
            if (!string.Equals(storageKeyZip, storageKeyEsperada, StringComparison.Ordinal))
                throw new DomainException("A chave de armazenamento do arquivo ZIP está em formato inválido.");

            if (totalFrames <= 0)
                throw new DomainException("A quantidade total de frames deve ser maior que zero.");

            if (tamanhoZipBytes <= 0)
                throw new DomainException("O tamanho do arquivo ZIP deve ser maior que zero.");

            ValidarDataUtc(dataOcorrencia, "A data de conclusão do processamento");
        }

        private static void ValidarDadosFalha(string codigoErro, string mensagemErro, DateTime dataOcorrencia)
        {
            if (string.IsNullOrWhiteSpace(codigoErro))
                throw new DomainException("O código de erro é obrigatório.");

            if (codigoErro.Length > CodigoErroMaxLength)
                throw new DomainException($"O código de erro deve ter no máximo {CodigoErroMaxLength} caracteres.");

            if (string.IsNullOrWhiteSpace(mensagemErro))
                throw new DomainException("A mensagem de erro é obrigatória.");

            if (mensagemErro.Length > MensagemErroMaxLength)
                throw new DomainException($"A mensagem de erro deve ter no máximo {MensagemErroMaxLength} caracteres.");

            ValidarDataUtc(dataOcorrencia, "A data de falha do processamento");
        }

        private static void ValidarDataUtc(DateTime dataOcorrencia, string nomeCampo)
        {
            if (dataOcorrencia.Kind != DateTimeKind.Utc)
                throw new DomainException($"{nomeCampo} deve estar em UTC.");
        }

        private void ValidarDataFinalNaoAnteriorAoInicio(DateTime dataOcorrencia)
        {
            if (DataInicioProcessamento.HasValue && dataOcorrencia < DataInicioProcessamento.Value)
                throw new DomainException("A data de finalização do processamento não pode ser anterior ao início do processamento.");
        }
    }
}
