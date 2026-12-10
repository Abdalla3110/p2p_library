using DAL.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DAL.Data.Configurations;

public class KycDocumentConfiguration : IEntityTypeConfiguration<KycDocument>
{
    public void Configure(EntityTypeBuilder<KycDocument> entity)
    {
        entity.HasKey(e => e.KycDocumentId);
        entity.Property(e => e.Status).HasConversion<string>().HasMaxLength(20);
        entity.Property(e => e.IdCardFrontPath).HasMaxLength(300);
        entity.Property(e => e.IdCardBackPath).HasMaxLength(300);
        entity.Property(e => e.SelfiePath).HasMaxLength(300);
        entity.Property(e => e.RejectionReason).HasMaxLength(500);
        entity.Property(e => e.CreatedAt).HasDefaultValueSql("(sysutcdatetime())");
        entity.HasOne(d => d.User).WithMany(p => p.KycDocuments)
            .HasForeignKey(d => d.UserId).OnDelete(DeleteBehavior.Cascade);
        entity.HasOne(d => d.ReviewedByLibrarian).WithMany()
            .HasForeignKey(d => d.ReviewedByLibrarianId).OnDelete(DeleteBehavior.NoAction);
    }
}
