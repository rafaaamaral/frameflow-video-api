using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using System.Text;

namespace FrameFlow.Video.Api.DependencyInjection
{
    public static class JwtAuthenticationRegistration
    {
        private const int TamanhoMinimoChaveBytes = 32;

        public static IServiceCollection AddJwtAuthentication(this IServiceCollection services, IConfiguration configuration)
        {
            var jwtSettings = configuration.GetSection("Jwt");

            var secretKey = jwtSettings["SecretKey"];
            if (string.IsNullOrWhiteSpace(secretKey) || Encoding.UTF8.GetByteCount(secretKey) < TamanhoMinimoChaveBytes)
                throw new InvalidOperationException("A configuração Jwt:SecretKey é obrigatória e deve ter pelo menos 256 bits (32 bytes).");

            var issuer = jwtSettings["Issuer"];
            var audience = jwtSettings["Audience"];

            services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                .AddJwtBearer(options =>
                {
                    options.MapInboundClaims = false;

                    options.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuerSigningKey = true,
                        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secretKey)),
                        ValidateIssuer = true,
                        ValidIssuer = issuer,
                        ValidateAudience = true,
                        ValidAudience = audience,
                        ValidateLifetime = true,
                        RequireExpirationTime = true,
                        ClockSkew = TimeSpan.Zero,
                        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                        NameClaimType = JwtRegisteredClaimNames.Sub
                    };

                    options.Events = new JwtBearerEvents
                    {
                        OnTokenValidated = context =>
                        {
                            var sub = context.Principal?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
                            if (!Guid.TryParse(sub, out var usuario) || usuario == Guid.Empty)
                                context.Fail("Claim sub ausente ou inválida.");

                            return Task.CompletedTask;
                        }
                    };
                });

            services.AddHttpContextAccessor();
            services.AddAuthorization();

            return services;
        }
    }
}
