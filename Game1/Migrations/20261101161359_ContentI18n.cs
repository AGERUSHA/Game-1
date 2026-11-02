using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Game1.Migrations
{
    /// <inheritdoc />
    public partial class ContentI18n : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "I18n",
                table: "Questions",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "I18n",
                table: "Modules",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "I18n",
                table: "Materials",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "I18n",
                table: "Lessons",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "I18n",
                table: "Courses",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "I18n",
                table: "Questions");

            migrationBuilder.DropColumn(
                name: "I18n",
                table: "Modules");

            migrationBuilder.DropColumn(
                name: "I18n",
                table: "Materials");

            migrationBuilder.DropColumn(
                name: "I18n",
                table: "Lessons");

            migrationBuilder.DropColumn(
                name: "I18n",
                table: "Courses");
        }
    }
}
