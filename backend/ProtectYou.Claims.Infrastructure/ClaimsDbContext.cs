using Microsoft.EntityFrameworkCore;
using ProtectYou.Claims.Domain;

namespace ProtectYou.Claims.Infrastructure;

public sealed class ClaimsDbContext(DbContextOptions<ClaimsDbContext> options) : DbContext(options)
{
    public DbSet<Claim> Claims => Set<Claim>();
    public DbSet<Policy> Policies => Set<Policy>();
    public DbSet<ClaimEvent> History => Set<ClaimEvent>();
    public DbSet<ClaimDocument> Documents => Set<ClaimDocument>();
    public DbSet<RepairerMessage> Messages => Set<RepairerMessage>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.Entity<Claimant>(entity =>
        {
            entity.Property(item => item.FullName).HasMaxLength(120);
            entity.Property(item => item.Email).HasMaxLength(254);
            entity.Property(item => item.Phone).HasMaxLength(32);
        });
        builder.Entity<Policy>(entity =>
        {
            entity.HasIndex(item => item.Number).IsUnique();
            entity.Property(item => item.Number).HasMaxLength(30);
            entity.Property(item => item.MarketCode).HasMaxLength(2).IsFixedLength();
            entity.Property(item => item.Type).HasConversion<string>().HasMaxLength(16);
            entity.Property(item => item.CoverageLimit).HasPrecision(18, 2);
            entity.HasOne(item => item.Claimant).WithMany().OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<Claim>(entity =>
        {
            entity.ToTable(table => table.HasCheckConstraint("CK_Claims_Amounts",
                "[ClaimedAmount] > 0 AND [ApprovedAmount] >= 0 AND [ApprovedAmount] <= [ClaimedAmount] " +
                "AND [PaidAmount] >= 0 AND [PaidAmount] <= [ApprovedAmount]"));
            entity.Property(item => item.Id).ValueGeneratedNever();
            entity.HasIndex(item => item.Number).IsUnique();
            entity.HasIndex(item => new { item.UpdatedAt, item.Id });
            entity.Property(item => item.Number).HasMaxLength(30);
            entity.Property(item => item.Title).HasMaxLength(120);
            entity.Property(item => item.Description).HasMaxLength(2500);
            entity.Property(item => item.Repairer).HasMaxLength(120);
            entity.Property(item => item.Status).HasConversion<string>().HasMaxLength(24);
            entity.Property(item => item.Priority).HasConversion<string>().HasMaxLength(12);
            entity.Property(item => item.ClaimedAmount).HasPrecision(18, 2);
            entity.Property(item => item.ApprovedAmount).HasPrecision(18, 2);
            entity.Property(item => item.PaidAmount).HasPrecision(18, 2);
            entity.Property(item => item.RowVersion).IsRowVersion();
            entity.Ignore(item => item.Outstanding);
            entity.HasOne(item => item.Policy).WithMany().OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(item => item.History).WithOne().HasForeignKey(item => item.ClaimId);
            entity.HasMany(item => item.Documents).WithOne().HasForeignKey(item => item.ClaimId);
            entity.HasMany(item => item.Messages).WithOne().HasForeignKey(item => item.ClaimId);
        });
        builder.Entity<ClaimEvent>(entity =>
        {
            entity.HasIndex(item => new { item.ClaimId, item.Id });
            entity.Property(item => item.FromStatus).HasConversion<string>().HasMaxLength(24);
            entity.Property(item => item.ToStatus).HasConversion<string>().HasMaxLength(24);
            entity.Property(item => item.Kind).HasMaxLength(20);
            entity.Property(item => item.Title).HasMaxLength(100);
            entity.Property(item => item.Remarks).HasMaxLength(1000);
            entity.Property(item => item.ChangedBy).HasMaxLength(120);
            entity.Property(item => item.Amount).HasPrecision(18, 2);
        });
        builder.Entity<ClaimDocument>(entity =>
        {
            entity.Property(item => item.Name).HasMaxLength(160);
            entity.Property(item => item.ContentType).HasMaxLength(64);
        });
        builder.Entity<RepairerMessage>(entity =>
        {
            entity.Property(item => item.Recipient).HasMaxLength(120);
            entity.Property(item => item.Subject).HasMaxLength(120);
            entity.Property(item => item.Body).HasMaxLength(2000);
        });
    }
}
