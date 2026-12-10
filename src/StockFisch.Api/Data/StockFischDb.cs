using Microsoft.EntityFrameworkCore;

namespace StockFisch.Api.Data;

public class StockFischDb(DbContextOptions<StockFischDb> options) : DbContext(options)
{
    public DbSet<Part> Parts => Set<Part>();
    public DbSet<Place> Places => Set<Place>();
    public DbSet<PartCount> PartCounts => Set<PartCount>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Part>(part =>
        {
            part.ToTable("parts");
            part.HasKey(p => p.Id);
            part.Property(p => p.Id).UseIdentityByDefaultColumn();
            // Text columns without a length limit: the limits count user-perceived characters, not code points.
            part.Property(p => p.ArticleNumber).HasColumnType("text").IsRequired();
            part.Property(p => p.ArticleNumberKey).HasColumnType("text").IsRequired();
            part.Property(p => p.Name).HasColumnType("text").IsRequired();
            part.Property(p => p.Photo).HasColumnType("bytea");
            part.Property(p => p.PhotoContentType).HasColumnType("text");
            part.Property(p => p.Thumbnail).HasColumnType("bytea");
            part.HasIndex(p => p.ArticleNumberKey).IsUnique();
            // The photo fields are either all set or all null.
            part.ToTable(t => t.HasCheckConstraint(
                "CK_parts_photo_complete",
                """
                ("Photo" IS NULL AND "PhotoContentType" IS NULL AND "PhotoWidth" IS NULL AND "PhotoHeight" IS NULL AND "Thumbnail" IS NULL)
                OR ("Photo" IS NOT NULL AND "PhotoContentType" IS NOT NULL AND "PhotoWidth" IS NOT NULL AND "PhotoHeight" IS NOT NULL AND "Thumbnail" IS NOT NULL)
                """));
        });

        modelBuilder.Entity<Place>(place =>
        {
            place.ToTable("places");
            place.HasKey(p => p.Id);
            place.Property(p => p.Id).UseIdentityByDefaultColumn();
            place.Property(p => p.Name).HasColumnType("text").IsRequired();
            place.Property(p => p.NameKey).HasColumnType("text").IsRequired();
            place.HasIndex(p => p.NameKey).IsUnique();
        });

        modelBuilder.Entity<PartCount>(count =>
        {
            count.ToTable("part_counts", t => t.HasCheckConstraint(
                "CK_part_counts_count", "\"Count\" BETWEEN 1 AND 1000000"));
            count.HasKey(c => new { c.PartId, c.PlaceId });
            count.HasIndex(c => c.PlaceId);
            // Deleting a part deletes its counts; a place that still holds counts cannot be deleted.
            count.HasOne<Part>().WithMany().HasForeignKey(c => c.PartId).OnDelete(DeleteBehavior.Cascade);
            count.HasOne<Place>().WithMany().HasForeignKey(c => c.PlaceId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
