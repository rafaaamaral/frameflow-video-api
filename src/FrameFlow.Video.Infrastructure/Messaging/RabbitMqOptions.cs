namespace FrameFlow.Video.Infrastructure.Messaging
{
    public class RabbitMqOptions
    {
        public const string Secao = "RabbitMq";

        public string HostName { get; set; } = "localhost";
        public int Port { get; set; } = 5672;
        public string VirtualHost { get; set; } = "frameflow";
        public string? UserName { get; set; }
        public string? Password { get; set; }
        public string Exchange { get; set; } = "frameflow.events";
        public string Queue { get; set; } = "frameflow.video.processing";
        public string RoutingKey { get; set; } = "video.processamento.solicitado";
        public int TimeoutSeconds { get; set; } = 10;
    }
}
