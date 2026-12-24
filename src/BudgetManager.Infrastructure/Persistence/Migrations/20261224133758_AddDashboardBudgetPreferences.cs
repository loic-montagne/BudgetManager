using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BudgetManager.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDashboardBudgetPreferences : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DashboardBudgetPreferences",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BudgetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DisplayOrder = table.Column<int>(type: "int", nullable: true),
                    VisibleWidgets = table.Column<int>(type: "int", nullable: false),
                    IsCollapsed = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DashboardBudgetPreferences", x => new { x.UserId, x.BudgetId });
                    table.ForeignKey(
                        name: "FK_DashboardBudgetPreferences_BudgetAccesses_UserId_BudgetId",
                        columns: x => new { x.UserId, x.BudgetId },
                        principalTable: "BudgetAccesses",
                        principalColumns: new[] { "UserId", "BudgetId" },
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DashboardBudgetPreferences");
        }
    }
}
