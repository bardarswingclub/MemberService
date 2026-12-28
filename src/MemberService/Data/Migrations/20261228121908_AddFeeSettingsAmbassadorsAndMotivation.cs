using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace MemberService.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddFeeSettingsAmbassadorsAndMotivation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "FeeSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    MembershipPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TrainingPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ClassesPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    SocialAmbassadorPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ExtraCoursePrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    SocialAmbassadorEnabled = table.Column<bool>(type: "bit", nullable: false),
                    SocialAmbassadorText = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    SocialAmbassadorTextEn = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FeeSettings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MotivationOptions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    TitleEn = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Order = table.Column<int>(type: "int", nullable: false),
                    Active = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MotivationOptions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SocialAmbassadors",
                columns: table => new
                {
                    SemesterId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    ChosenAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SocialAmbassadors", x => new { x.SemesterId, x.UserId });
                    table.ForeignKey(
                        name: "FK_SocialAmbassadors_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SocialAmbassadors_Semesters_SemesterId",
                        column: x => x.SemesterId,
                        principalTable: "Semesters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MotivationAnswers",
                columns: table => new
                {
                    UserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Year = table.Column<int>(type: "int", nullable: false),
                    OptionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AnsweredAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MotivationAnswers", x => new { x.UserId, x.Year, x.OptionId });
                    table.ForeignKey(
                        name: "FK_MotivationAnswers_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_MotivationAnswers_MotivationOptions_OptionId",
                        column: x => x.OptionId,
                        principalTable: "MotivationOptions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "FeeSettings",
                columns: new[] { "Id", "ClassesPrice", "ExtraCoursePrice", "MembershipPrice", "SocialAmbassadorEnabled", "SocialAmbassadorPrice", "SocialAmbassadorText", "SocialAmbassadorTextEn", "TrainingPrice" },
                values: new object[] { 1, 1200m, 0m, 300m, false, 0m, null, null, 600m });

            migrationBuilder.InsertData(
                table: "MotivationOptions",
                columns: new[] { "Id", "Active", "Order", "Title", "TitleEn" },
                values: new object[,]
                {
                    { new Guid("6d6f7469-7661-7469-6f6e-000000000001"), true, 1, "Bli bedre på sosialdansing", "Get better at social dancing" },
                    { new Guid("6d6f7469-7661-7469-6f6e-000000000002"), true, 2, "Møte og bli kjent med folk", "Meet and get to know people" },
                    { new Guid("6d6f7469-7661-7469-6f6e-000000000003"), true, 3, "Lære dansen", "Learn the dance" },
                    { new Guid("6d6f7469-7661-7469-6f6e-000000000004"), true, 4, "Få bedre teknikk", "Improve my technique" },
                    { new Guid("6d6f7469-7661-7469-6f6e-000000000005"), true, 5, "Danse sammen med partner eller venner", "Dance with my partner or friends" },
                    { new Guid("6d6f7469-7661-7469-6f6e-000000000006"), true, 6, "Forberede meg til workshop, camp, festival eller konkurranse", "Prepare for a workshop, camp, festival or competition" },
                    { new Guid("6d6f7469-7661-7469-6f6e-000000000007"), true, 7, "Trening og bevegelse", "Exercise and movement" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_MotivationAnswers_OptionId",
                table: "MotivationAnswers",
                column: "OptionId");

            migrationBuilder.CreateIndex(
                name: "IX_SocialAmbassadors_UserId",
                table: "SocialAmbassadors",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FeeSettings");

            migrationBuilder.DropTable(
                name: "MotivationAnswers");

            migrationBuilder.DropTable(
                name: "SocialAmbassadors");

            migrationBuilder.DropTable(
                name: "MotivationOptions");
        }
    }
}
