using FrameFlow.Video.Domain.Common.Entities;
using FrameFlow.Video.Domain.Exceptions;

namespace FrameFlow.Video.Domain.Aggregates.Videos
{
    public class Video : BaseDomain
    {
        public const int NomeOriginalMaxLength = 255;
        public const int ContentTypeMaxLength = 100;
        public const int StorageKeyMaxLength = 500;

        public Guid UsuarioUniqueCode { get; private set; }
        public string NomeOriginal { get; private set; } = string.Empty;
        public string ContentType { get; private set; } = string.Empty;
        public long TamanhoBytes { get; private set; }
        public string StorageKey { get; private set; } = string.Empty;
        public StatusVideo Status { get; private set; }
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
    }
}
