using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CWE.Migrations
{
    /// <inheritdoc />
    public partial class AddPageMargins : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PageMargins",
                table: "CVs",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PageMargins",
                table: "CVs");
        }
    }
}
