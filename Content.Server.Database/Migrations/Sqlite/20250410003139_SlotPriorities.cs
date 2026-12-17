using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

//Funky add

namespace Content.Server.Database.Migrations.Sqlite
{
    /// <inheritdoc />
    public partial class SlotPriorities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_job_one_high_priority",
                table: "job");

            migrationBuilder.AddColumn<bool>(
                name: "enabled",
                table: "profile",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "job_preference",
                columns: table => new
                {
                    job_preference_id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    preference_id = table.Column<int>(type: "INTEGER", nullable: false),
                    job_name = table.Column<string>(type: "TEXT", nullable: false),
                    priority = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_job_preference", x => x.job_preference_id);
                    table.ForeignKey(
                        name: "FK_job_preference_preference_preference_id",
                        column: x => x.preference_id,
                        principalTable: "preference",
                        principalColumn: "preference_id",
                        onDelete: ReferentialAction.Cascade);
                });

            // QB start - Copy the selected slot before dropping the per-character priorities.
            migrationBuilder.Sql(SlotPrioritiesData.SelectProfile);
            migrationBuilder.Sql(SlotPrioritiesData.CopyToAccount);
            migrationBuilder.DropColumn(
                name: "priority",
                table: "job");
            // QB end

            migrationBuilder.CreateIndex(
                name: "IX_job_one_high_priority",
                table: "job_preference",
                column: "preference_id",
                unique: true,
                filter: "priority = 3");

            migrationBuilder.CreateIndex(
                name: "IX_job_preference_preference_id",
                table: "job_preference",
                column: "preference_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "priority",
                table: "job",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            // QB start - Restore matching priorities before removing the account table.
            migrationBuilder.Sql(SlotPrioritiesData.CopyToProfiles);
            migrationBuilder.DropTable(
                name: "job_preference");

            migrationBuilder.DropColumn(
                name: "enabled",
                table: "profile");
            // QB end

            migrationBuilder.CreateIndex(
                name: "IX_job_one_high_priority",
                table: "job",
                column: "profile_id",
                unique: true,
                filter: "priority = 3");
        }
    }
}
