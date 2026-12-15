using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameDistributionPlatform.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddVnPayWalletTopups : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_WalletTransactions_SourceAndBalance",
                schema: "dbo",
                table: "WalletTransactions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_WalletOperations_Type",
                schema: "dbo",
                table: "WalletOperations");

            migrationBuilder.AddColumn<Guid>(
                name: "VnPayTopupId",
                schema: "dbo",
                table: "WalletTransactions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "VnPayTopups",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WalletId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "varchar(3)", unicode: false, maxLength: 3, nullable: false),
                    Merchant = table.Column<string>(type: "varchar(8)", unicode: false, maxLength: 8, nullable: false),
                    ClientIp = table.Column<string>(type: "varchar(45)", unicode: false, maxLength: 45, nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CompletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ProviderTransactionNo = table.Column<string>(type: "varchar(15)", unicode: false, maxLength: 15, nullable: true),
                    CreditOperationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VnPayTopups", x => x.Id);
                    table.UniqueConstraint("AK_VnPayTopups_WalletId_Id", x => new { x.WalletId, x.Id });
                    table.CheckConstraint("CK_VnPayTopups_Money", "[Currency] = 'VND' AND [Amount] > 0 AND [Amount] <= 9999999999 AND [Amount] = FLOOR([Amount])");
                    table.CheckConstraint("CK_VnPayTopups_State", "([Status] = 0 AND [CompletedAtUtc] IS NULL AND [ProviderTransactionNo] IS NULL AND [CreditOperationId] IS NULL)\nOR ([Status] = 1 AND [CompletedAtUtc] IS NOT NULL AND [ProviderTransactionNo] IS NOT NULL AND [CreditOperationId] IS NOT NULL)\nOR ([Status] = 2 AND [CompletedAtUtc] IS NOT NULL AND [ProviderTransactionNo] IS NULL AND [CreditOperationId] IS NULL)");
                    table.ForeignKey(
                        name: "FK_VnPayTopups_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_VnPayTopups_WalletOperations_CreditOperationId",
                        column: x => x.CreditOperationId,
                        principalSchema: "dbo",
                        principalTable: "WalletOperations",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_VnPayTopups_Wallets_WalletId",
                        column: x => x.WalletId,
                        principalSchema: "dbo",
                        principalTable: "Wallets",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_WalletTransactions_VnPayTopupId",
                schema: "dbo",
                table: "WalletTransactions",
                column: "VnPayTopupId",
                unique: true,
                filter: "[VnPayTopupId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_WalletTransactions_WalletId_VnPayTopupId",
                schema: "dbo",
                table: "WalletTransactions",
                columns: new[] { "WalletId", "VnPayTopupId" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_WalletTransactions_SourceAndBalance",
                schema: "dbo",
                table: "WalletTransactions",
                sql: "([Type] = 0 AND [TopupRequestId] IS NOT NULL AND [PaymentId] IS NULL AND [VnPayTopupId] IS NULL\n    AND CAST([BalanceAfter] AS decimal(18,2)) =\n        CAST([BalanceBefore] AS decimal(18,2)) + CAST([Amount] AS decimal(18,2)))\nOR ([Type] = 1 AND [PaymentId] IS NOT NULL AND [TopupRequestId] IS NULL AND [VnPayTopupId] IS NULL\n    AND CAST([BalanceAfter] AS decimal(18,2)) =\n        CAST([BalanceBefore] AS decimal(18,2)) - CAST([Amount] AS decimal(18,2)))\nOR ([Type] = 2 AND [VnPayTopupId] IS NOT NULL AND [TopupRequestId] IS NULL AND [PaymentId] IS NULL\n    AND CAST([BalanceAfter] AS decimal(18,2)) =\n        CAST([BalanceBefore] AS decimal(18,2)) + CAST([Amount] AS decimal(18,2)))");

            migrationBuilder.AddCheckConstraint(
                name: "CK_WalletOperations_Type",
                schema: "dbo",
                table: "WalletOperations",
                sql: "[Operation] IN (0, 1, 2, 3, 4)");

            migrationBuilder.CreateIndex(
                name: "IX_VnPayTopups_CreditOperationId",
                schema: "dbo",
                table: "VnPayTopups",
                column: "CreditOperationId",
                unique: true,
                filter: "[CreditOperationId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_VnPayTopups_Merchant_ProviderTransactionNo",
                schema: "dbo",
                table: "VnPayTopups",
                columns: new[] { "Merchant", "ProviderTransactionNo" },
                unique: true,
                filter: "[ProviderTransactionNo] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_VnPayTopups_UserId_CreatedAtUtc",
                schema: "dbo",
                table: "VnPayTopups",
                columns: new[] { "UserId", "CreatedAtUtc" });

            migrationBuilder.AddForeignKey(
                name: "FK_WalletTransactions_VnPayTopups_WalletId_VnPayTopupId",
                schema: "dbo",
                table: "WalletTransactions",
                columns: new[] { "WalletId", "VnPayTopupId" },
                principalSchema: "dbo",
                principalTable: "VnPayTopups",
                principalColumns: new[] { "WalletId", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_WalletTransactions_VnPayTopups_WalletId_VnPayTopupId",
                schema: "dbo",
                table: "WalletTransactions");

            migrationBuilder.DropTable(
                name: "VnPayTopups",
                schema: "dbo");

            migrationBuilder.DropIndex(
                name: "IX_WalletTransactions_VnPayTopupId",
                schema: "dbo",
                table: "WalletTransactions");

            migrationBuilder.DropIndex(
                name: "IX_WalletTransactions_WalletId_VnPayTopupId",
                schema: "dbo",
                table: "WalletTransactions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_WalletTransactions_SourceAndBalance",
                schema: "dbo",
                table: "WalletTransactions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_WalletOperations_Type",
                schema: "dbo",
                table: "WalletOperations");

            migrationBuilder.DropColumn(
                name: "VnPayTopupId",
                schema: "dbo",
                table: "WalletTransactions");

            migrationBuilder.AddCheckConstraint(
                name: "CK_WalletTransactions_SourceAndBalance",
                schema: "dbo",
                table: "WalletTransactions",
                sql: "([Type] = 0 AND [TopupRequestId] IS NOT NULL AND [PaymentId] IS NULL\n    AND CAST([BalanceAfter] AS decimal(18,2)) =\n        CAST([BalanceBefore] AS decimal(18,2)) + CAST([Amount] AS decimal(18,2)))\nOR ([Type] = 1 AND [PaymentId] IS NOT NULL AND [TopupRequestId] IS NULL\n    AND CAST([BalanceAfter] AS decimal(18,2)) =\n        CAST([BalanceBefore] AS decimal(18,2)) - CAST([Amount] AS decimal(18,2)))");

            migrationBuilder.AddCheckConstraint(
                name: "CK_WalletOperations_Type",
                schema: "dbo",
                table: "WalletOperations",
                sql: "[Operation] IN (0, 1, 2)");
        }
    }
}
