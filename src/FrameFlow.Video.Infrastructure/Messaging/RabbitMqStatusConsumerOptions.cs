namespace FrameFlow.Video.Infrastructure.Messaging
{
    public sealed class RabbitMqStatusConsumerOptions
    {
        public const string Secao = "RabbitMq:StatusConsumer";

        public bool Enabled { get; set; }
        public string Queue { get; set; } = "frameflow.video.status";
        public ushort PrefetchCount { get; set; } = 1;
        public int RetryIntervalSeconds { get; set; } = 5;
    }
}
