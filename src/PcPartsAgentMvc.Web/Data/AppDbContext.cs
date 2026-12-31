using Microsoft.EntityFrameworkCore;
using PcPartsAgentMvc.Web.Domain;

namespace PcPartsAgentMvc.Web.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<ComputerPart> ComputerParts => Set<ComputerPart>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderDetail> OrderDetails => Set<OrderDetail>();
    public DbSet<ChatSession> ChatSessions => Set<ChatSession>();
    public DbSet<ChatTurn> ChatTurns => Set<ChatTurn>();
    public DbSet<PolicyChunk> PolicyChunks => Set<PolicyChunk>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasPostgresExtension("vector");

        modelBuilder.Entity<ComputerPart>(entity =>
        {
            entity.HasIndex(item => item.Sku).IsUnique();
            entity.Property(item => item.UnitPrice).HasColumnType("numeric(18,2)");
        });

        modelBuilder.Entity<Order>(entity =>
        {
            entity.HasIndex(order => order.OrderNo).IsUnique();
            entity.Property(order => order.TotalAmount).HasColumnType("numeric(18,2)");
            entity.Property(order => order.DiscountAmount).HasColumnType("numeric(18,2)");
            entity.Property(order => order.VatAmount).HasColumnType("numeric(18,2)");
            entity.Property(order => order.NetAmount).HasColumnType("numeric(18,2)");
        });

        modelBuilder.Entity<OrderDetail>(entity =>
        {
            entity.Property(detail => detail.UnitPriceSnapshot).HasColumnType("numeric(18,2)");
            entity.Property(detail => detail.LineTotal).HasColumnType("numeric(18,2)");
            entity.HasOne(detail => detail.Order).WithMany(order => order.Details).HasForeignKey(detail => detail.OrderId);
            entity.HasOne(detail => detail.ComputerPart).WithMany().HasForeignKey(detail => detail.ComputerPartId);
        });

        modelBuilder.Entity<ChatSession>(entity =>
        {
            entity.HasIndex(session => session.SessionKey).IsUnique();
            entity.HasIndex(session => session.UpdatedAtUtc);
            entity.Property(session => session.Title).HasMaxLength(120).HasDefaultValue("New Chat");
            entity.Property(session => session.UpdatedAtUtc).HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.Property(session => session.StateJson).HasColumnType("jsonb").HasDefaultValueSql("'{}'::jsonb");
        });
        modelBuilder.Entity<ChatTurn>(entity =>
        {
            entity.HasIndex(turn => new { turn.ChatSessionId, turn.CreatedAtUtc, turn.Id });
            entity.Property(turn => turn.SourceTag).HasMaxLength(32).HasDefaultValue("Internal");
            entity.HasOne(turn => turn.ChatSession).WithMany(session => session.Turns).HasForeignKey(turn => turn.ChatSessionId);
        });
        modelBuilder.Entity<PolicyChunk>(entity =>
        {
            entity.Property(chunk => chunk.Embedding).HasColumnType("vector(384)");
            entity.HasIndex(chunk => new { chunk.PdfHash, chunk.ChunkIndex }).IsUnique();
        });
    }
}
