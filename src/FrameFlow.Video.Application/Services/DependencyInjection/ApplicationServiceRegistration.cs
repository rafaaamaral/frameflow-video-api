using FrameFlow.Video.Application.Interfaces.Services;
using FrameFlow.Video.Application.Services.Videos;
using Microsoft.Extensions.DependencyInjection;
using System.Diagnostics.CodeAnalysis;

namespace FrameFlow.Video.Application.Services.DependencyInjection
{
    [ExcludeFromCodeCoverage]
    public static class ApplicationServiceRegistration
    {
        public static IServiceCollection AddApplicationService(this IServiceCollection services)
        {
            services.AddScoped<IVideoService, VideoService>();
            services.AddScoped<IProcessamentoVideoEventService, ProcessamentoVideoEventService>();

            return services;
        }
    }
}
