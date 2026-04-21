using Microsoft.EntityFrameworkCore;
using MVC.Models;

namespace MVC.Data
{
    public class ApplicationDbContextNoSQL : DbContext
    {
        public required IConfiguration Configuration { get; set; }

        public ApplicationDbContextNoSQL(DbContextOptions<ApplicationDbContextNoSQL> options, IConfiguration configuration) : base(options)
        {
            Configuration = configuration;
        }

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            var databaseName = Configuration["ApplicationConfiguration:CosmosDatabaseName"] ?? "ApplicationDB";
            optionsBuilder.UseCosmos(
                connectionString: Configuration.GetConnectionString("ApplicationDB") ?? Configuration.GetConnectionString("cosmos")!,
                databaseName: databaseName,
                cosmosOptionsAction: options =>
                {
                    options.ConnectionMode(Microsoft.Azure.Cosmos.ConnectionMode.Direct);
                    options.HttpClientFactory(() =>
                    {
                        var handler = new HttpClientHandler
                        {
                            ServerCertificateCustomValidationCallback =
                                HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
                        };
                        return new HttpClient(handler);
                    });
                });
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var postsContainer = Configuration["ApplicationConfiguration:CosmosPostsContainerName"] ?? "Posts";
            var commentsContainer = Configuration["ApplicationConfiguration:CosmosCommentsContainerName"] ?? "Comments";

            modelBuilder.Entity<Post>(entity =>
            {
                entity.ToContainer(postsContainer)
                      .HasNoDiscriminator()
                      .HasPartitionKey(x => x.Id)
                      .HasKey(x => x.Id);
                entity.Property(i => i.Id).ValueGeneratedOnAdd();
                entity.Property(e => e.Created).HasConversion<DateTime?>(v => v, v => v ?? DateTime.UtcNow);
                entity.Property(e => e.Category).HasConversion<Category?>(v => v, v => v ?? Category.Inconnue);
                entity.Property(e => e.IsDeleted).HasConversion<bool?>(v => v, v => v ?? false);
                entity.Property(e => e.Like).HasConversion<int?>(v => v, v => v ?? 0);
                entity.Property(e => e.Dislike).HasConversion<int?>(v => v, v => v ?? 0);
            });

            modelBuilder.Entity<Comment>(entity =>
            {
                entity.ToContainer(commentsContainer)
                      .HasNoDiscriminator()
                      .HasPartitionKey(x => x.PostId)
                      .HasKey(x => x.Id);
                entity.Property(i => i.Id).ValueGeneratedOnAdd();
                entity.Property(e => e.Created).HasConversion<DateTime?>(v => v, v => v ?? DateTime.UtcNow);
                entity.Property(e => e.IsDeleted).HasConversion<bool?>(v => v, v => v ?? false);
                entity.Property(e => e.Like).HasConversion<int?>(v => v, v => v ?? 0);
                entity.Property(e => e.Dislike).HasConversion<int?>(v => v, v => v ?? 0);
            });
        }

        public DbSet<Post> Posts { get; set; } = null!;
        public DbSet<Comment> Comments { get; set; } = null!;
    }
}