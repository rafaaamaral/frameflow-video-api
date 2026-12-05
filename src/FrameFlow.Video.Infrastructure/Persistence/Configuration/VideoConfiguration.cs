using FrameFlow.Video.Domain.Aggregates.Videos;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VideoEntity = FrameFlow.Video.Domain.Aggregates.Videos.Video;

namespace FrameFlow.Video.Infrastructure.Persistence.Configuration
{
    public class VideoConfiguration : IEntityTypeConfiguration<VideoEntity>
    {
        public void Configure(EntityTypeBuilder<VideoEntity> builder)
        {
            builder.ToTable("Video");

            builder.HasKey(v => v.Id);
            builder.Property(v => v.Id).IsRequired().UseIdentityAlwaysColumn();
            builder.Property(v => v.UniqueCode).IsRequired();
            builder.Property(v => v.UsuarioUniqueCode).IsRequired();
            builder.Property(v => v.NomeOriginal).IsRequired().HasMaxLength(VideoEntity.NomeOriginalMaxLength);
            builder.Property(v => v.ContentType).IsRequired().HasMaxLength(VideoEntity.ContentTypeMaxLength);
            builder.Property(v => v.TamanhoBytes).IsRequired();
            builder.Property(v => v.StorageKey).IsRequired().HasMaxLength(VideoEntity.StorageKeyMaxLength);
            builder.Property(v => v.Status).IsRequired().HasConversion<int>();
            builder.Property(v => v.DataCriacao).IsRequired();
            builder.Property(v => v.DataAtualizacao).IsRequired();

            builder.HasIndex(v => v.UniqueCode).IsUnique();
            builder.HasIndex(v => v.UsuarioUniqueCode);
            builder.HasIndex(v => new { v.UsuarioUniqueCode, v.Status });
        }
    }
}
