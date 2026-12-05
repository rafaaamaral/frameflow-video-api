using FrameFlow.Video.Application.Interfaces.Repositories;
using FrameFlow.Video.Application.Interfaces.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Moq;
using System.Text;

namespace FrameFlow.Video.IntegrationTests
{
    public class ApiFactory : WebApplicationFactory<Program>
    {
        public const string SecretKey = "chave-de-teste-com-pelo-menos-32-bytes!!";
        public const string Issuer = "FrameFlow.Auth";
        public const string Audience = "FrameFlow";
        public const long LimiteBytes = 2048;

        static ApiFactory()
        {
            // A configuração JWT é lida durante o registro dos serviços; variáveis de ambiente garantem que estejam disponíveis.
            Environment.SetEnvironmentVariable("Jwt__SecretKey", SecretKey);
            Environment.SetEnvironmentVariable("Upload__MaxFileSizeBytes", LimiteBytes.ToString());
            Environment.SetEnvironmentVariable("ConnectionStrings__DefaultConnection", "Host=localhost;Database=teste;Username=teste;Password=teste");
        }

        public Mock<IVideoRepository> Repositorio { get; } = new();
        public Mock<IStorageService> Storage { get; } = new();
        public Mock<IEventPublisher> Publisher { get; } = new();

        public void Reiniciar()
        {
            Repositorio.Reset();
            Storage.Reset();
            Publisher.Reset();
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IVideoRepository>();
                services.RemoveAll<IStorageService>();
                services.AddSingleton(Repositorio.Object);
                services.AddSingleton(Storage.Object);
                services.RemoveAll<IEventPublisher>();
                services.AddSingleton(Publisher.Object);
            });
        }

        public static string CriarToken(
            string? sub,
            DateTime? expira = null,
            string secret = SecretKey,
            string issuer = Issuer,
            string audience = Audience)
        {
            var agora = DateTime.UtcNow;
            var claims = new Dictionary<string, object>();
            if (sub is not null)
                claims["sub"] = sub;

            var descriptor = new SecurityTokenDescriptor
            {
                Issuer = issuer,
                Audience = audience,
                Claims = claims,
                NotBefore = expira is not null ? expira.Value.AddHours(-1) : agora.AddMinutes(-1),
                Expires = expira ?? agora.AddMinutes(30),
                SigningCredentials = new SigningCredentials(
                    new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)), SecurityAlgorithms.HmacSha256)
            };

            return new JsonWebTokenHandler().CreateToken(descriptor);
        }
    }
}
