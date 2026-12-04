using Microsoft.EntityFrameworkCore;

namespace StockFisch.Api.Data;

public class StockFischDb(DbContextOptions<StockFischDb> options) : DbContext(options)
{
    public DbSet<Part> Parts => Set<Part>();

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
    }
}
