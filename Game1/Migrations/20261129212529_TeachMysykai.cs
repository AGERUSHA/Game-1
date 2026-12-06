using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Game1.Migrations
{
    /// <inheritdoc />
    public partial class TeachMysykai : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "KittenKnowledges",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    CourseId = table.Column<int>(type: "int", nullable: false),
                    Topic = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    PKnow = table.Column<double>(type: "float", nullable: false),
                    Explanations = table.Column<int>(type: "int", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KittenKnowledges", x => x.Id);
                    table.ForeignKey(
                        name: "FK_KittenKnowledges_Courses_CourseId",
                        column: x => x.CourseId,
                        principalTable: "Courses",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_KittenKnowledges_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Misconceptions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CourseId = table.Column<int>(type: "int", nullable: false),
                    Topic = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Text = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Lang = table.Column<string>(type: "nvarchar(5)", maxLength: 5, nullable: false),
                    Source = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CreatedById = table.Column<int>(type: "int", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Misconceptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Misconceptions_Courses_CourseId",
                        column: x => x.CourseId,
                        principalTable: "Courses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TeachSessions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    CourseId = table.Column<int>(type: "int", nullable: false),
                    Topics = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false),
                    Lang = table.Column<string>(type: "nvarchar(5)", maxLength: 5, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Exam = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ExamCorrect = table.Column<int>(type: "int", nullable: false),
                    ExamTotal = table.Column<int>(type: "int", nullable: false),
                    Stars = table.Column<int>(type: "int", nullable: false),
                    Xp = table.Column<int>(type: "int", nullable: false),
                    StartedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    FinishedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TeachSessions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TeachSessions_Courses_CourseId",
                        column: x => x.CourseId,
                        principalTable: "Courses",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TeachSessions_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TeachTurns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SessionId = table.Column<int>(type: "int", nullable: false),
                    Topic = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Who = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Text = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    Label = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    Confidence = table.Column<double>(type: "float", nullable: true),
                    LabelSource = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    TeacherLabel = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    LabeledById = table.Column<int>(type: "int", nullable: true),
                    LabeledAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PKnowBefore = table.Column<double>(type: "float", nullable: true),
                    PKnowAfter = table.Column<double>(type: "float", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TeachTurns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TeachTurns_TeachSessions_SessionId",
                        column: x => x.SessionId,
                        principalTable: "TeachSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_KittenKnowledges_CourseId",
                table: "KittenKnowledges",
                column: "CourseId");

            migrationBuilder.CreateIndex(
                name: "IX_KittenKnowledges_UserId_CourseId_Topic",
                table: "KittenKnowledges",
                columns: new[] { "UserId", "CourseId", "Topic" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Misconceptions_CourseId_Topic",
                table: "Misconceptions",
                columns: new[] { "CourseId", "Topic" });

            migrationBuilder.CreateIndex(
                name: "IX_TeachSessions_CourseId",
                table: "TeachSessions",
                column: "CourseId");

            migrationBuilder.CreateIndex(
                name: "IX_TeachSessions_UserId_StartedAt",
                table: "TeachSessions",
                columns: new[] { "UserId", "StartedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_TeachTurns_SessionId",
                table: "TeachTurns",
                column: "SessionId");

            migrationBuilder.CreateIndex(
                name: "IX_TeachTurns_TeacherLabel_Who",
                table: "TeachTurns",
                columns: new[] { "TeacherLabel", "Who" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "KittenKnowledges");

            migrationBuilder.DropTable(
                name: "Misconceptions");

            migrationBuilder.DropTable(
                name: "TeachTurns");

            migrationBuilder.DropTable(
                name: "TeachSessions");
        }
    }
}
