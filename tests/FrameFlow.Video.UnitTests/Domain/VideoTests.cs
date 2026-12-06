using FrameFlow.Video.Domain.Aggregates.Videos;
using FrameFlow.Video.Domain.Exceptions;
using VideoEntity = FrameFlow.Video.Domain.Aggregates.Videos.Video;

namespace FrameFlow.Video.UnitTests.Domain
{
    public class VideoTests
    {
        private static readonly Guid UniqueCode = Guid.NewGuid();
        private static readonly Guid Usuario = Guid.NewGuid();
        private static readonly DateTime DataInicio = new(2026, 01, 10, 10, 00, 00, DateTimeKind.Utc);
        private static readonly DateTime DataFim = new(2026, 01, 10, 10, 05, 00, DateTimeKind.Utc);
        private static readonly string StorageKeyZipValida = $"{Usuario:D}/{UniqueCode:D}.zip";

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
            Assert.Null(video.StorageKeyZip);
            Assert.Null(video.TotalFrames);
            Assert.Null(video.TamanhoZipBytes);
            Assert.Null(video.DataInicioProcessamento);
            Assert.Null(video.DataFimProcessamento);
            Assert.Null(video.CodigoErro);
            Assert.Null(video.MensagemErro);
            Assert.True(video.DataCriacao >= antes);
            Assert.Equal(video.DataCriacao, video.DataAtualizacao);
        }

        [Fact]
        public void IniciarProcessamento_Pendente_AlteraParaProcessando()
        {
            var video = CriarValido();

            var resultado = video.IniciarProcessamento(DataInicio);

            Assert.Equal(ResultadoTransicaoStatusVideo.Alterado, resultado);
            Assert.Equal(StatusVideo.Processando, video.Status);
            Assert.Equal(DataInicio, video.DataInicioProcessamento);
            Assert.Equal(DataInicio, video.DataAtualizacao);
        }

        [Fact]
        public void ConcluirProcessamento_Processando_AlteraParaConcluidoEPersisteMetadados()
        {
            var video = CriarValido();
            video.IniciarProcessamento(DataInicio);

            var resultado = video.ConcluirProcessamento(StorageKeyZipValida, 120, 2048, DataFim);

            Assert.Equal(ResultadoTransicaoStatusVideo.Alterado, resultado);
            Assert.Equal(StatusVideo.Concluido, video.Status);
            Assert.Equal(StorageKeyZipValida, video.StorageKeyZip);
            Assert.Equal(120, video.TotalFrames);
            Assert.Equal(2048, video.TamanhoZipBytes);
            Assert.Equal(DataFim, video.DataFimProcessamento);
            Assert.Null(video.CodigoErro);
            Assert.Null(video.MensagemErro);
            Assert.Equal(DataFim, video.DataAtualizacao);
        }

        [Fact]
        public void FalharProcessamento_Processando_AlteraParaErroEPersisteMetadados()
        {
            var video = CriarValido();
            video.IniciarProcessamento(DataInicio);

            var resultado = video.FalharProcessamento("FF-001", "Falha ao extrair frames", DataFim);

            Assert.Equal(ResultadoTransicaoStatusVideo.Alterado, resultado);
            Assert.Equal(StatusVideo.Erro, video.Status);
            Assert.Equal("FF-001", video.CodigoErro);
            Assert.Equal("Falha ao extrair frames", video.MensagemErro);
            Assert.Equal(DataFim, video.DataFimProcessamento);
            Assert.Null(video.StorageKeyZip);
            Assert.Null(video.TotalFrames);
            Assert.Null(video.TamanhoZipBytes);
            Assert.Equal(DataFim, video.DataAtualizacao);
        }

        [Fact]
        public void ConcluirProcessamento_Pendente_ConcluiSemInventarInicio()
        {
            var video = CriarValido();

            var resultado = video.ConcluirProcessamento(StorageKeyZipValida, 10, 100, DataFim);

            Assert.Equal(ResultadoTransicaoStatusVideo.Alterado, resultado);
            Assert.Equal(StatusVideo.Concluido, video.Status);
            Assert.Null(video.DataInicioProcessamento);
            Assert.Equal(DataFim, video.DataFimProcessamento);
        }

        [Fact]
        public void FalharProcessamento_Pendente_FalhaSemInventarInicio()
        {
            var video = CriarValido();

            var resultado = video.FalharProcessamento("FF-002", "Falha terminal", DataFim);

            Assert.Equal(ResultadoTransicaoStatusVideo.Alterado, resultado);
            Assert.Equal(StatusVideo.Erro, video.Status);
            Assert.Null(video.DataInicioProcessamento);
            Assert.Equal(DataFim, video.DataFimProcessamento);
        }

        [Fact]
        public void IniciarProcessamento_Duplicado_IgnoraSemAtualizarDataAtualizacao()
        {
            var video = CriarValido();
            video.IniciarProcessamento(DataInicio);
            var dataAtualizacao = video.DataAtualizacao;

            var resultado = video.IniciarProcessamento(DataInicio.AddMinutes(2));

            Assert.Equal(ResultadoTransicaoStatusVideo.Ignorado, resultado);
            Assert.Equal(StatusVideo.Processando, video.Status);
            Assert.Equal(DataInicio, video.DataInicioProcessamento);
            Assert.Equal(dataAtualizacao, video.DataAtualizacao);
        }

        [Fact]
        public void IniciarProcessamento_AtrasadoAposConcluido_IgnoraSemRegredirStatus()
        {
            var video = CriarValido();
            video.ConcluirProcessamento(StorageKeyZipValida, 9, 99, DataFim);
            var dataAtualizacao = video.DataAtualizacao;

            var resultado = video.IniciarProcessamento(DataInicio);

            Assert.Equal(ResultadoTransicaoStatusVideo.Ignorado, resultado);
            Assert.Equal(StatusVideo.Concluido, video.Status);
            Assert.Equal(dataAtualizacao, video.DataAtualizacao);
        }

        [Fact]
        public void ConcluirProcessamento_Duplicado_IgnoraSemAtualizarDataAtualizacao()
        {
            var video = CriarValido();
            video.ConcluirProcessamento(StorageKeyZipValida, 10, 100, DataFim);
            var dataAtualizacao = video.DataAtualizacao;

            var resultado = video.ConcluirProcessamento(StorageKeyZipValida, 10, 100, DataFim);

            Assert.Equal(ResultadoTransicaoStatusVideo.Ignorado, resultado);
            Assert.Equal(dataAtualizacao, video.DataAtualizacao);
        }

        [Fact]
        public void FalharProcessamento_Duplicado_IgnoraSemAtualizarDataAtualizacao()
        {
            var video = CriarValido();
            video.FalharProcessamento("FF-010", "Erro definitivo", DataFim);
            var dataAtualizacao = video.DataAtualizacao;

            var resultado = video.FalharProcessamento("FF-010", "Erro definitivo", DataFim);

            Assert.Equal(ResultadoTransicaoStatusVideo.Ignorado, resultado);
            Assert.Equal(dataAtualizacao, video.DataAtualizacao);
        }

        [Fact]
        public void ConcluirProcessamento_Conflitante_RetornaConflitoEPreservaDados()
        {
            var video = CriarValido();
            video.ConcluirProcessamento(StorageKeyZipValida, 10, 100, DataFim);
            var dataAtualizacao = video.DataAtualizacao;

            var resultado = video.ConcluirProcessamento(StorageKeyZipValida, 11, 100, DataFim);

            Assert.Equal(ResultadoTransicaoStatusVideo.Conflito, resultado);
            Assert.Equal(StatusVideo.Concluido, video.Status);
            Assert.Equal(StorageKeyZipValida, video.StorageKeyZip);
            Assert.Equal(10, video.TotalFrames);
            Assert.Equal(100, video.TamanhoZipBytes);
            Assert.Equal(DataFim, video.DataFimProcessamento);
            Assert.Equal(dataAtualizacao, video.DataAtualizacao);
        }

        [Fact]
        public void FalharProcessamento_ConflitanteAposConcluido_RetornaConflitoEPreservaDados()
        {
            var video = CriarValido();
            video.ConcluirProcessamento(StorageKeyZipValida, 8, 80, DataFim);
            var dataAtualizacao = video.DataAtualizacao;

            var resultado = video.FalharProcessamento("FF-011", "Evento conflitante", DataFim.AddMinutes(1));

            Assert.Equal(ResultadoTransicaoStatusVideo.Conflito, resultado);
            Assert.Equal(StatusVideo.Concluido, video.Status);
            Assert.Equal(StorageKeyZipValida, video.StorageKeyZip);
            Assert.Equal(8, video.TotalFrames);
            Assert.Equal(80, video.TamanhoZipBytes);
            Assert.Equal(dataAtualizacao, video.DataAtualizacao);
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

        [Theory]
        [InlineData("")]
        [InlineData(" ")]
        [InlineData("invalida.zip")]
        [InlineData("11111111-1111-1111-1111-111111111111/22222222-2222-2222-2222-222222222222.zip")]
        public void ConcluirProcessamento_StorageKeyZipInvalida_LancaDomainException(string storageKeyZip) =>
            Assert.Throws<DomainException>(() =>
                CriarValido().ConcluirProcessamento(storageKeyZip, 1, 1, DataFim));

        [Fact]
        public void ConcluirProcessamento_StorageKeyZipComCapitalizacaoDiferente_LancaDomainException()
        {
            var storageKeyCapitalizacaoDiferente = StorageKeyZipValida.ToUpperInvariant();

            Assert.Throws<DomainException>(() =>
                CriarValido().ConcluirProcessamento(storageKeyCapitalizacaoDiferente, 1, 1, DataFim));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public void ConcluirProcessamento_TotalFramesInvalido_LancaDomainException(int totalFrames) =>
            Assert.Throws<DomainException>(() =>
                CriarValido().ConcluirProcessamento(StorageKeyZipValida, totalFrames, 1, DataFim));

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public void ConcluirProcessamento_TamanhoZipInvalido_LancaDomainException(long tamanhoZipBytes) =>
            Assert.Throws<DomainException>(() =>
                CriarValido().ConcluirProcessamento(StorageKeyZipValida, 1, tamanhoZipBytes, DataFim));

        [Theory]
        [InlineData("", "erro")]
        [InlineData(" ", "erro")]
        [InlineData("COD", "")]
        [InlineData("COD", " ")]
        public void FalharProcessamento_CodigoOuMensagemInvalidos_LancaDomainException(string codigoErro, string mensagemErro) =>
            Assert.Throws<DomainException>(() =>
                CriarValido().FalharProcessamento(codigoErro, mensagemErro, DataFim));

        [Fact]
        public void FalharProcessamento_CodigoMuitoLongo_LancaDomainException() =>
            Assert.Throws<DomainException>(() =>
                CriarValido().FalharProcessamento(new string('a', VideoEntity.CodigoErroMaxLength + 1), "erro", DataFim));

        [Fact]
        public void FalharProcessamento_MensagemMuitoLonga_LancaDomainException() =>
            Assert.Throws<DomainException>(() =>
                CriarValido().FalharProcessamento("COD", new string('a', VideoEntity.MensagemErroMaxLength + 1), DataFim));

        [Fact]
        public void IniciarProcessamento_DataNaoUtc_LancaDomainException() =>
            Assert.Throws<DomainException>(() =>
                CriarValido().IniciarProcessamento(new DateTime(2026, 01, 10, 10, 00, 00, DateTimeKind.Local)));

        [Fact]
        public void ConcluirProcessamento_DataNaoUtc_LancaDomainException() =>
            Assert.Throws<DomainException>(() =>
                CriarValido().ConcluirProcessamento(StorageKeyZipValida, 1, 1, new DateTime(2026, 01, 10, 10, 00, 00, DateTimeKind.Unspecified)));

        [Fact]
        public void FalharProcessamento_DataNaoUtc_LancaDomainException() =>
            Assert.Throws<DomainException>(() =>
                CriarValido().FalharProcessamento("COD", "erro", new DateTime(2026, 01, 10, 10, 00, 00, DateTimeKind.Local)));

        [Fact]
        public void Finalizacao_AnteriorAoInicioConhecido_LancaDomainException()
        {
            var video = CriarValido();
            video.IniciarProcessamento(DataFim);

            Assert.Throws<DomainException>(() =>
                video.ConcluirProcessamento(StorageKeyZipValida, 1, 1, DataInicio));
        }
    }
}
