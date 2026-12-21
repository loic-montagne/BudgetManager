using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BudgetManager.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTransactionOrderInCategory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Order",
                table: "Transactions",
                type: "int",
                nullable: true);

            // Use the default UI language for the initial order. GUID text preserves .NET's tie-break ordering.
            migrationBuilder.Sql("""
                EXEC(N'
                    WITH RankedTransactions AS (
                        SELECT [Id], ROW_NUMBER() OVER (
                            PARTITION BY [BudgetId], [CategoryId]
                            ORDER BY [Name] COLLATE French_100_CS_AS,
                                     CONVERT(char(36), [Id]) COLLATE Latin1_General_100_BIN2
                        ) - 1 AS [Position]
                        FROM [Transactions]
                    )
                    UPDATE [Transactions]
                    SET [Order] = [RankedTransactions].[Position]
                    FROM [Transactions]
                    INNER JOIN [RankedTransactions] ON [Transactions].[Id] = [RankedTransactions].[Id];
                ');
                """);

            migrationBuilder.AlterColumn<int>(
                name: "Order",
                table: "Transactions",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Order",
                table: "Transactions");
        }
    }
}
