using Amazon.S3;
using FrameFlow.Video.Application.Common.Interfaces;
using FrameFlow.Video.Application.Interfaces.Repositories;
using FrameFlow.Video.Application.Interfaces.Services;
using FrameFlow.Video.Infrastructure.Messaging;
using FrameFlow.Video.Infrastructure.Persistence.Context;
using FrameFlow.Video.Infrastructure.Persistence.Repositories;
using FrameFlow.Video.Infrastructure.Services;
using FrameFlow.Video.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace FrameFlow.Video.Infrastructure.DependencyInjection
{
    public static class InfrastructureServiceRegistration
    {
        public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
        {
            services.AddDbContext<AppDbContext>(options =>
                options.UseNpgsql(config.GetConnectionString("DefaultConnection")));

            services.Configure<StorageOptions>(config.GetSection(StorageOptions.Secao));
            services.AddSingleton<IAmazonS3>(sp => S3ClientFactory.Criar(sp.GetRequiredService<IOptions<StorageOptions>>().Value));

            services.Configure<RabbitMqOptions>(config.GetSection(RabbitMqOptions.Secao));
            var statusConsumerSection = config.GetSection(RabbitMqStatusConsumerOptions.Secao);
            services.Configure<RabbitMqStatusConsumerOptions>(statusConsumerSection);
            services.AddSingleton<IEventPublisher, RabbitMqEventPublisher>();

            if (statusConsumerSection.GetValue<bool>(nameof(RabbitMqStatusConsumerOptions.Enabled)))
                services.AddHostedService<RabbitMqVideoStatusConsumer>();

            services.AddScoped<IVideoRepository, VideoRepository>();
            services.AddScoped<IStorageService, S3StorageService>();
            services.AddScoped<IUsuarioLogadoService, UsuarioLogadoService>();

            return services;
        }
    }
}
