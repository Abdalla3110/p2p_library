using DAL.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DAL.Data.Configurations;

public class ReviewComplaintConfiguration : IEntityTypeConfiguration<ReviewComplaint>
{
    public void Configure(EntityTypeBuilder<ReviewComplaint> entity)
    {
        entity.HasKey(e => e.ReviewComplaintId);
        entity.Property(e => e.Reason).HasMaxLength(100);
        entity.Property(e => e.Description).HasMaxLength(1000);
        entity.Property(e => e.LibrarianDecision).HasMaxLength(500);
        entity.Property(e => e.Status).HasConversion<string>().HasMaxLength(20).HasDefaultValue(ReviewComplaintStatusEnum.Pending);
        entity.Property(e => e.CreatedAt).HasDefaultValueSql("(sysutcdatetime())");
        entity.HasOne(d => d.Rating).WithMany(p => p.ReviewComplaints)
            .HasForeignKey(d => d.RatingId).OnDelete(DeleteBehavior.Cascade);
        entity.HasOne(d => d.ReporterUser).WithMany(p => p.ReviewComplaints)
            .HasForeignKey(d => d.ReporterUserId).OnDelete(DeleteBehavior.NoAction);
        entity.HasOne(d => d.DecidedByLibrarian).WithMany()
            .HasForeignKey(d => d.DecidedByLibrarianId).OnDelete(DeleteBehavior.SetNull);
    }
}
