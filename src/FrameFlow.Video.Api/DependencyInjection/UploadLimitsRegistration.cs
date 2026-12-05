using FrameFlow.Video.Application.Services.Videos;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Options;

namespace FrameFlow.Video.Api.DependencyInjection
{
    public static class UploadLimitsRegistration
    {
        private const long OverheadMultipartBytes = 1024 * 1024;

        public static IServiceCollection AddUploadLimits(this IServiceCollection services, IConfiguration configuration)
        {
            services.Configure<UploadVideoOptions>(configuration.GetSection(UploadVideoOptions.Secao));

            services.AddOptions<FormOptions>()
                .Configure<IOptions<UploadVideoOptions>>((form, upload) =>
                {
                    form.MultipartBodyLengthLimit = LimiteRequisicao(upload.Value);
                });

            services.AddOptions<KestrelServerOptions>()
                .Configure<IOptions<UploadVideoOptions>>((kestrel, upload) =>
                {
                    kestrel.Limits.MaxRequestBodySize = LimiteRequisicao(upload.Value);
                });

            return services;
        }

        private static long LimiteRequisicao(UploadVideoOptions options)
        {
            var limiteArquivo = options.MaxFileSizeBytes > 0 ? options.MaxFileSizeBytes : UploadVideoOptions.TamanhoMaximoPadraoBytes;
            return limiteArquivo + OverheadMultipartBytes;
        }
    }
}
