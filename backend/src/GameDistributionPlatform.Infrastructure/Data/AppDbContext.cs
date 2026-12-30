using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace GameDistributionPlatform.Infrastructure.Data;

public class AppDbContext : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Game> Games => Set<Game>();
    public DbSet<GameReview> GameReviews => Set<GameReview>();
    public DbSet<AiKnowledgeChunk> AiKnowledgeChunks => Set<AiKnowledgeChunk>();
    public DbSet<GameCategory> GameCategories => Set<GameCategory>();
    public DbSet<GameMedia> GameMedia => Set<GameMedia>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<UserLibrary> UserLibraries => Set<UserLibrary>();
    public DbSet<UserWishlist> UserWishlists => Set<UserWishlist>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<Wallet> Wallets => Set<Wallet>();
    public DbSet<WalletTopupRequest> WalletTopupRequests => Set<WalletTopupRequest>();
    public DbSet<VnPayTopup> VnPayTopups => Set<VnPayTopup>();
    public DbSet<WalletTransaction> WalletTransactions => Set<WalletTransaction>();
    public DbSet<WalletOperation> WalletOperations => Set<WalletOperation>();
    public DbSet<SupportConversation> SupportConversations => Set<SupportConversation>();
    public DbSet<SupportMessage> SupportMessages => Set<SupportMessage>();
    public DbSet<PasswordResetOtp> PasswordResetOtps => Set<PasswordResetOtp>();
    public DbSet<RefundRequest> RefundRequests => Set<RefundRequest>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Cấu hình thuộc tính cho ApplicationUser
        modelBuilder.Entity<ApplicationUser>(b =>
        {
            b.Property(u => u.DisplayName).HasMaxLength(100);

            b.HasIndex(u => u.NormalizedEmail)
                .HasDatabaseName("EmailIndex")
                .IsUnique()
                .HasFilter("[NormalizedEmail] IS NOT NULL");
        });

        // Áp dụng tất cả các cấu hình IEntityTypeConfiguration trong assembly này
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        if (Database.IsSqlServer())
        {
            var wallet = modelBuilder.Entity<Wallet>();
            wallet.Property(row => row.RowVersion).IsRowVersion();
            wallet.Property(row => row.Currency).UseCollation("Latin1_General_100_BIN2");
            modelBuilder.Entity<WalletOperation>().Property(row => row.RequestHash).HasColumnType("binary(32)");
        }
    }
}
