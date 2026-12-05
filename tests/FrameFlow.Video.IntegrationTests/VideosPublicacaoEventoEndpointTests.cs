using FrameFlow.Video.Application.Events;
using FrameFlow.Video.Application.Exceptions;
using Moq;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using VideoEntity = FrameFlow.Video.Domain.Aggregates.Videos.Video;

namespace FrameFlow.Video.IntegrationTests
{
    public class VideosPublicacaoEventoEndpointTests : IClassFixture<ApiFactory>
    {
        private readonly ApiFactory _factory;
        private readonly HttpClient _client;
        private readonly Guid _usuario = Guid.NewGuid();

        public VideosPublicacaoEventoEndpointTests(ApiFactory factory)
        {
            _factory = factory;
            _factory.Reiniciar();
            _client = factory.CreateClient();
        }

        private async Task<HttpResponseMessage> EnviarMp4()
        {
            var dados = new byte[64];
            Encoding.ASCII.GetBytes("ftyp").CopyTo(dados, 4);
            Encoding.ASCII.GetBytes("isom").CopyTo(dados, 8);

            var conteudo = new ByteArrayContent(dados);
            conteudo.Headers.ContentType = MediaTypeHeaderValue.Parse("video/mp4");
            using var form = new MultipartFormDataContent { { conteudo, "file", "video.mp4" } };
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/videos") { Content = form };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ApiFactory.CriarToken(_usuario.ToString()));
            return await _client.SendAsync(request);
        }

        [Fact]
        public async Task Upload_Valido_Retorna201EPublicaEvento()
        {
            ProcessamentoVideoSolicitado? evento = null;
            _factory.Publisher.Setup(p => p.PublishAsync(It.IsAny<ProcessamentoVideoSolicitado>(), It.IsAny<CancellationToken>()))
                .Callback<ProcessamentoVideoSolicitado, CancellationToken>((e, _) => evento = e)
                .Returns(Task.CompletedTask);

            var resposta = await EnviarMp4();
            using var json = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());

            Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
            _factory.Publisher.Verify(p => p.PublishAsync(It.IsAny<ProcessamentoVideoSolicitado>(), It.IsAny<CancellationToken>()), Times.Once);
            Assert.NotNull(evento);
            Assert.Equal(json.RootElement.GetProperty("uniqueCode").GetGuid(), evento!.VideoUniqueCode);
            Assert.Equal(_usuario, evento.UsuarioUniqueCode);
            Assert.StartsWith($"{_usuario}/", evento.StorageKey);
        }

        [Fact]
        public async Task Upload_FalhaNoPublisher_Retorna503ComProblemDetailsSemDetalhesInternos()
        {
            _factory.Publisher.Setup(p => p.PublishAsync(It.IsAny<ProcessamentoVideoSolicitado>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new PublicacaoEventoException("detalhe interno", new InvalidOperationException("amqp://rabbit-interno:5672 recusou")));

            var resposta = await EnviarMp4();
            var corpo = await resposta.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.ServiceUnavailable, resposta.StatusCode);
            using var json = JsonDocument.Parse(corpo);
            Assert.Equal(503, json.RootElement.GetProperty("status").GetInt32());
            Assert.True(json.RootElement.TryGetProperty("title", out _));
            Assert.True(json.RootElement.TryGetProperty("detail", out _));
            Assert.DoesNotContain("rabbit-interno", corpo);
            Assert.DoesNotContain("amqp", corpo);
            Assert.DoesNotContain("detalhe interno", corpo);
            Assert.DoesNotContain("InvalidOperationException", corpo);
            Assert.DoesNotContain("   at ", corpo);
        }

        [Fact]
        public async Task Upload_FalhaNoPublisher_PreservaDadosENaoCompensaNoS3()
        {
            _factory.Publisher.Setup(p => p.PublishAsync(It.IsAny<ProcessamentoVideoSolicitado>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("broker fora"));

            var resposta = await EnviarMp4();

            Assert.Equal(HttpStatusCode.ServiceUnavailable, resposta.StatusCode);
            _factory.Storage.Verify(s => s.EnviarAsync(It.IsAny<string>(), It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
            _factory.Repositorio.Verify(r => r.AdicionarAsync(It.IsAny<VideoEntity>(), It.IsAny<CancellationToken>()), Times.Once);
            _factory.Storage.Verify(s => s.ExcluirAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        }
    }
}
