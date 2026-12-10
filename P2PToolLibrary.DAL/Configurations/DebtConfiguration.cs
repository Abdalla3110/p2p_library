using DAL.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DAL.Data.Configurations;

public class DebtConfiguration : IEntityTypeConfiguration<Debt>
{
    public void Configure(EntityTypeBuilder<Debt> entity)
    {
        entity.HasKey(e => e.DebtId);
        entity.Property(e => e.Amount).HasColumnType("decimal(18, 2)");
        entity.Property(e => e.Reason).HasConversion<string>().HasMaxLength(20);
        entity.Property(e => e.Status).HasConversion<string>().HasMaxLength(20).HasDefaultValue(DebtStatusEnum.Active);
        entity.Property(e => e.CreatedAt).HasDefaultValueSql("(sysutcdatetime())");
        entity.HasOne(d => d.User).WithMany(p => p.Debts)
            .HasForeignKey(d => d.UserId).OnDelete(DeleteBehavior.Cascade);
        entity.HasOne(d => d.Booking).WithMany(p => p.Debts)
            .HasForeignKey(d => d.BookingId).OnDelete(DeleteBehavior.SetNull);
    }
}
