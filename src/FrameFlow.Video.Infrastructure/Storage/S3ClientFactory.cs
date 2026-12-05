using Amazon;
using Amazon.Runtime;
using Amazon.S3;

namespace FrameFlow.Video.Infrastructure.Storage
{
    public static class S3ClientFactory
    {
        public static IAmazonS3 Criar(StorageOptions options)
        {
            var config = new AmazonS3Config
            {
                Timeout = TimeSpan.FromSeconds(options.TimeoutSegundos),
                MaxErrorRetry = options.MaxTentativas            };

            if (!string.IsNullOrWhiteSpace(options.ServiceUrl))
            {
                config.ServiceURL = options.ServiceUrl;
                config.ForcePathStyle = options.ForcePathStyle;
                config.AuthenticationRegion = options.Region;
                config.RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED;
                config.ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED;
            }
            else
            {
                config.RegionEndpoint = RegionEndpoint.GetBySystemName(options.Region);
                config.ForcePathStyle = options.ForcePathStyle;
            }

            if (!string.IsNullOrWhiteSpace(options.AccessKey) && !string.IsNullOrWhiteSpace(options.SecretKey))
                return new AmazonS3Client(new BasicAWSCredentials(options.AccessKey, options.SecretKey), config);

            return new AmazonS3Client(config);
        }
    }
}
