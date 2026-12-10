using DAL.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DAL.Data.Configurations;

public class DamageReportCommentConfiguration : IEntityTypeConfiguration<DamageReportComment>
{
    public void Configure(EntityTypeBuilder<DamageReportComment> entity)
    {
        entity.HasKey(e => e.DamageReportCommentId);
        entity.Property(e => e.Body).HasMaxLength(2000);
        entity.Property(e => e.CreatedAt).HasDefaultValueSql("(sysutcdatetime())");
        entity.HasOne(d => d.DamageReport).WithMany(p => p.Comments)
            .HasForeignKey(d => d.DamageReportId).OnDelete(DeleteBehavior.Cascade);
        entity.HasOne(d => d.User).WithMany(p => p.DamageReportComments)
            .HasForeignKey(d => d.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
