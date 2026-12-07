using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StockFisch.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddPartPhotoVersion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "PhotoVersion",
                table: "parts",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PhotoVersion",
                table: "parts");
        }
    }
}
