using FrameFlow.Video.Application.Exceptions;
using Moq;
using System.Net;
using System.Net.Http.Headers;
using VideoEntity = FrameFlow.Video.Domain.Aggregates.Videos.Video;

namespace FrameFlow.Video.IntegrationTests
{
    public class VideosDownloadEndpointTests : IClassFixture<ApiFactory>
    {
        private readonly ApiFactory _factory;
        private readonly HttpClient _client;
        private readonly Guid _usuarioA = Guid.NewGuid();
        private readonly Guid _usuarioB = Guid.NewGuid();

        public VideosDownloadEndpointTests(ApiFactory factory)
        {
            _factory = factory;
            _factory.Reiniciar();
            _client = factory.CreateClient();
        }

        [Fact]
        public async Task DownloadZip_Concluido_Retorna200ComZipENomeSeguro()
        {
            var uniqueCode = Guid.NewGuid();
            var video = CriarVideoConcluido(uniqueCode, _usuarioA);
            var bytesZip = new byte[] { 0x50, 0x4B, 0x03, 0x04, 0x20, 0x21 };

            _factory.Repositorio.Setup(r => r.ObterParaConsultaPorUniqueCodesAsync(uniqueCode, _usuarioA, It.IsAny<CancellationToken>()))
                .ReturnsAsync(video);
            _factory.Storage.Setup(s => s.ObterLeituraZipProcessadoAsync(video.StorageKeyZip!, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new MemoryStream(bytesZip));

            var resposta = await Get($"/api/videos/{uniqueCode}/download", _usuarioA);
            var conteudo = await resposta.Content.ReadAsByteArrayAsync();

            Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
            Assert.Equal("application/zip", resposta.Content.Headers.ContentType?.MediaType);
            Assert.NotNull(resposta.Content.Headers.ContentDisposition);
            Assert.Equal($"{uniqueCode:D}.zip", resposta.Content.Headers.ContentDisposition!.FileNameStar ?? resposta.Content.Headers.ContentDisposition.FileName?.Trim('"'));
            Assert.Equal(bytesZip, conteudo);
        }

        [Fact]
        public async Task DownloadZip_SemToken_Retorna401()
        {
            var resposta = await GetSemToken($"/api/videos/{Guid.NewGuid()}/download");

            Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
            _factory.Repositorio.Verify(r => r.ObterParaConsultaPorUniqueCodesAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task DownloadZip_InexistenteOuOutroUsuario_Retorna404()
        {
            var uniqueCode = Guid.NewGuid();
            _factory.Repositorio.Setup(r => r.ObterParaConsultaPorUniqueCodesAsync(uniqueCode, It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((VideoEntity?)null);

            var resposta = await Get($"/api/videos/{uniqueCode}/download", _usuarioA);

            Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
        }

        [Fact]
        public async Task DownloadZip_StatusNaoConcluido_Retorna409()
        {
            var uniqueCode = Guid.NewGuid();
            var video = CriarVideoPendente(uniqueCode, _usuarioA);
            _factory.Repositorio.Setup(r => r.ObterParaConsultaPorUniqueCodesAsync(uniqueCode, _usuarioA, It.IsAny<CancellationToken>()))
                .ReturnsAsync(video);

            var resposta = await Get($"/api/videos/{uniqueCode}/download", _usuarioA);

            Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
            _factory.Storage.Verify(s => s.ObterLeituraZipProcessadoAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task DownloadZip_FalhaArmazenamento_Retorna503()
        {
            var uniqueCode = Guid.NewGuid();
            var video = CriarVideoConcluido(uniqueCode, _usuarioA);
            _factory.Repositorio.Setup(r => r.ObterParaConsultaPorUniqueCodesAsync(uniqueCode, _usuarioA, It.IsAny<CancellationToken>()))
                .ReturnsAsync(video);
            _factory.Storage.Setup(s => s.ObterLeituraZipProcessadoAsync(video.StorageKeyZip!, It.IsAny<CancellationToken>()))
                .ThrowsAsync(new ArmazenamentoException("falha", new HttpRequestException("indisponivel")));

            var resposta = await Get($"/api/videos/{uniqueCode}/download", _usuarioA);

            Assert.Equal(HttpStatusCode.ServiceUnavailable, resposta.StatusCode);
        }

        [Fact]
        public async Task DownloadZip_IsolamentoEntreUsuarios_Retorna404ParaOutroProprietario()
        {
            var uniqueCode = Guid.NewGuid();
            var video = CriarVideoConcluido(uniqueCode, _usuarioA);

            _factory.Repositorio.Setup(r => r.ObterParaConsultaPorUniqueCodesAsync(uniqueCode, It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
                .Returns<Guid, Guid, CancellationToken>((_, usuario, _) =>
                    Task.FromResult<VideoEntity?>(usuario == _usuarioA ? video : null));
            _factory.Storage.Setup(s => s.ObterLeituraZipProcessadoAsync(video.StorageKeyZip!, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new MemoryStream([1, 2, 3]));

            var respostaOutro = await Get($"/api/videos/{uniqueCode}/download", _usuarioB);
            var respostaOwner = await Get($"/api/videos/{uniqueCode}/download", _usuarioA);

            Assert.Equal(HttpStatusCode.NotFound, respostaOutro.StatusCode);
            Assert.Equal(HttpStatusCode.OK, respostaOwner.StatusCode);
        }

        private async Task<HttpResponseMessage> Get(string path, Guid usuario)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ApiFactory.CriarToken(usuario.ToString()));
            return await _client.SendAsync(request);
        }

        private async Task<HttpResponseMessage> GetSemToken(string path)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            return await _client.SendAsync(request);
        }

        private static VideoEntity CriarVideoPendente(Guid uniqueCode, Guid usuarioCode)
        {
            return VideoEntity.Criar(uniqueCode, usuarioCode, "video.mp4", "video/mp4", 1024, $"{usuarioCode:D}/{uniqueCode:D}.mp4");
        }

        private static VideoEntity CriarVideoConcluido(Guid uniqueCode, Guid usuarioCode)
        {
            var video = CriarVideoPendente(uniqueCode, usuarioCode);
            video.ConcluirProcessamento($"{usuarioCode:D}/{uniqueCode:D}.zip", 10, 2048, DateTime.UtcNow.AddMinutes(-1));
            return video;
        }
    }
}
