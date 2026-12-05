using FrameFlow.Video.Domain.Aggregates.Videos;
using FrameFlow.Video.Domain.Exceptions;
using VideoEntity = FrameFlow.Video.Domain.Aggregates.Videos.Video;

namespace FrameFlow.Video.UnitTests.Domain
{
    public class VideoTests
    {
        private static readonly Guid UniqueCode = Guid.NewGuid();
        private static readonly Guid Usuario = Guid.NewGuid();

        private static VideoEntity CriarValido() =>
            VideoEntity.Criar(UniqueCode, Usuario, "video.mp4", "video/mp4", 1024, $"{Usuario}/{UniqueCode}.mp4");

        [Fact]
        public void Criar_DadosValidos_PreencheAgregadoComStatusPendente()
        {
            var antes = DateTime.UtcNow;

            var video = CriarValido();

            Assert.Equal(UniqueCode, video.UniqueCode);
            Assert.Equal(Usuario, video.UsuarioUniqueCode);
            Assert.Equal("video.mp4", video.NomeOriginal);
            Assert.Equal("video/mp4", video.ContentType);
            Assert.Equal(1024, video.TamanhoBytes);
            Assert.Equal($"{Usuario}/{UniqueCode}.mp4", video.StorageKey);
            Assert.Equal(StatusVideo.Pendente, video.Status);
            Assert.True(video.DataCriacao >= antes);
            Assert.Equal(video.DataCriacao, video.DataAtualizacao);
        }

        [Fact]
        public void StatusVideo_PossuiValoresEstaveis()
        {
            Assert.Equal(1, (int)StatusVideo.Pendente);
            Assert.Equal(2, (int)StatusVideo.Processando);
            Assert.Equal(3, (int)StatusVideo.Concluido);
            Assert.Equal(4, (int)StatusVideo.Erro);
        }

        [Fact]
        public void Criar_UniqueCodeVazio_LancaDomainException() =>
            Assert.Throws<DomainException>(() =>
                VideoEntity.Criar(Guid.Empty, Usuario, "v.mp4", "video/mp4", 1, "k"));

        [Fact]
        public void Criar_UsuarioVazio_LancaDomainException() =>
            Assert.Throws<DomainException>(() =>
                VideoEntity.Criar(UniqueCode, Guid.Empty, "v.mp4", "video/mp4", 1, "k"));

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public void Criar_NomeInvalido_LancaDomainException(string nome) =>
            Assert.Throws<DomainException>(() =>
                VideoEntity.Criar(UniqueCode, Usuario, nome, "video/mp4", 1, "k"));

        [Fact]
        public void Criar_NomeMuitoLongo_LancaDomainException() =>
            Assert.Throws<DomainException>(() =>
                VideoEntity.Criar(UniqueCode, Usuario, new string('a', 256), "video/mp4", 1, "k"));

        [Theory]
        [InlineData("")]
        [InlineData(" ")]
        public void Criar_ContentTypeInvalido_LancaDomainException(string contentType) =>
            Assert.Throws<DomainException>(() =>
                VideoEntity.Criar(UniqueCode, Usuario, "v.mp4", contentType, 1, "k"));

        [Fact]
        public void Criar_ContentTypeMuitoLongo_LancaDomainException() =>
            Assert.Throws<DomainException>(() =>
                VideoEntity.Criar(UniqueCode, Usuario, "v.mp4", new string('a', 101), 1, "k"));

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public void Criar_TamanhoInvalido_LancaDomainException(long tamanho) =>
            Assert.Throws<DomainException>(() =>
                VideoEntity.Criar(UniqueCode, Usuario, "v.mp4", "video/mp4", tamanho, "k"));

        [Theory]
        [InlineData("")]
        [InlineData(" ")]
        public void Criar_StorageKeyInvalida_LancaDomainException(string chave) =>
            Assert.Throws<DomainException>(() =>
                VideoEntity.Criar(UniqueCode, Usuario, "v.mp4", "video/mp4", 1, chave));

        [Fact]
        public void Criar_StorageKeyMuitoLonga_LancaDomainException() =>
            Assert.Throws<DomainException>(() =>
                VideoEntity.Criar(UniqueCode, Usuario, "v.mp4", "video/mp4", 1, new string('a', 501)));
    }
}
