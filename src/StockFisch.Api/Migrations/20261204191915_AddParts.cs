using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace StockFisch.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddParts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "parts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ArticleNumber = table.Column<string>(type: "text", nullable: false),
                    ArticleNumberKey = table.Column<string>(type: "text", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Photo = table.Column<byte[]>(type: "bytea", nullable: true),
                    PhotoContentType = table.Column<string>(type: "text", nullable: true),
                    PhotoWidth = table.Column<int>(type: "integer", nullable: true),
                    PhotoHeight = table.Column<int>(type: "integer", nullable: true),
                    Thumbnail = table.Column<byte[]>(type: "bytea", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_parts", x => x.Id);
                    table.CheckConstraint("CK_parts_photo_complete", "(\"Photo\" IS NULL AND \"PhotoContentType\" IS NULL AND \"PhotoWidth\" IS NULL AND \"PhotoHeight\" IS NULL AND \"Thumbnail\" IS NULL)\nOR (\"Photo\" IS NOT NULL AND \"PhotoContentType\" IS NOT NULL AND \"PhotoWidth\" IS NOT NULL AND \"PhotoHeight\" IS NOT NULL AND \"Thumbnail\" IS NOT NULL)");
                });

            migrationBuilder.CreateIndex(
                name: "IX_parts_ArticleNumberKey",
                table: "parts",
                column: "ArticleNumberKey",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "parts");
        }
    }
}
