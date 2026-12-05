using FrameFlow.Video.Infrastructure.Persistence.Configuration;
using Microsoft.EntityFrameworkCore;
using VideoEntity = FrameFlow.Video.Domain.Aggregates.Videos.Video;

namespace FrameFlow.Video.Infrastructure.Persistence.Context
{
    public class AppDbContext : DbContext
    {
        public DbSet<VideoEntity> Videos { get; set; }

        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
        {
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.ApplyConfiguration(new VideoConfiguration());
        }
    }
}
