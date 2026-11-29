using System.ComponentModel.DataAnnotations;

namespace Catalog.Api.Configuration
{
    // Sem valor padrao no appsettings.json base: cada ambiente informa o seu
    // bucket (Development: appsettings.Development.json/LocalStack; Staging:
    // env ProductConfig__AwsServiceS3Config__BucketName via docker-compose).
    // O [Required] + ValidateOnStart (DependencyInjection) derrubam a subida
    // quando a configuracao falta, em vez de falhar no primeiro upload.
    public sealed class AwsServiceS3Config
    {
        public const string SectionName = "ProductConfig:AwsServiceS3Config";

        [Required(ErrorMessage = "Configure ProductConfig:AwsServiceS3Config:BucketName (env ProductConfig__AwsServiceS3Config__BucketName).")]
        public string BucketName { get; init; } = string.Empty;
    }
}
