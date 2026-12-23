using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameDistributionPlatform.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddGameRefundRequests : Migration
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
                name: "RefundRequestId",
                schema: "dbo",
                table: "WalletTransactions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "RefundRequests",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GameId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    AdminNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ReviewedByAdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReviewedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RefundRequests", x => x.Id);
                    table.CheckConstraint("CK_RefundRequests_Amount", "CAST([Amount] AS decimal(18,2)) > 0");
                    table.CheckConstraint("CK_RefundRequests_Status", "[Status] IN (0, 1, 2)");
                    table.ForeignKey(
                        name: "FK_RefundRequests_AspNetUsers_ReviewedByAdminId",
                        column: x => x.ReviewedByAdminId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_RefundRequests_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_RefundRequests_Games_GameId",
                        column: x => x.GameId,
                        principalTable: "Games",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_RefundRequests_Orders_OrderId",
                        column: x => x.OrderId,
                        principalTable: "Orders",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_WalletTransactions_RefundRequestId",
                schema: "dbo",
                table: "WalletTransactions",
                column: "RefundRequestId",
                unique: true,
                filter: "[RefundRequestId] IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_WalletTransactions_SourceAndBalance",
                schema: "dbo",
                table: "WalletTransactions",
                sql: "([Type] = 0 AND [TopupRequestId] IS NOT NULL AND [PaymentId] IS NULL AND [VnPayTopupId] IS NULL AND [RefundRequestId] IS NULL\n    AND CAST([BalanceAfter] AS decimal(18,2)) =\n        CAST([BalanceBefore] AS decimal(18,2)) + CAST([Amount] AS decimal(18,2)))\nOR ([Type] = 1 AND [PaymentId] IS NOT NULL AND [TopupRequestId] IS NULL AND [VnPayTopupId] IS NULL AND [RefundRequestId] IS NULL\n    AND CAST([BalanceAfter] AS decimal(18,2)) =\n        CAST([BalanceBefore] AS decimal(18,2)) - CAST([Amount] AS decimal(18,2)))\nOR ([Type] = 2 AND [VnPayTopupId] IS NOT NULL AND [TopupRequestId] IS NULL AND [PaymentId] IS NULL AND [RefundRequestId] IS NULL\n    AND CAST([BalanceAfter] AS decimal(18,2)) =\n        CAST([BalanceBefore] AS decimal(18,2)) + CAST([Amount] AS decimal(18,2)))\nOR ([Type] = 3 AND [RefundRequestId] IS NOT NULL AND [TopupRequestId] IS NULL AND [PaymentId] IS NULL AND [VnPayTopupId] IS NULL\n    AND CAST([BalanceAfter] AS decimal(18,2)) =\n        CAST([BalanceBefore] AS decimal(18,2)) + CAST([Amount] AS decimal(18,2)))");

            migrationBuilder.AddCheckConstraint(
                name: "CK_WalletOperations_Type",
                schema: "dbo",
                table: "WalletOperations",
                sql: "[Operation] IN (0, 1, 2, 3, 4, 5)");

            migrationBuilder.CreateIndex(
                name: "IX_RefundRequests_GameId",
                schema: "dbo",
                table: "RefundRequests",
                column: "GameId");

            migrationBuilder.CreateIndex(
                name: "IX_RefundRequests_OrderId_ActiveOrApproved",
                schema: "dbo",
                table: "RefundRequests",
                column: "OrderId",
                unique: true,
                filter: "[Status] IN (0, 1)");

            migrationBuilder.CreateIndex(
                name: "IX_RefundRequests_ReviewedByAdminId",
                schema: "dbo",
                table: "RefundRequests",
                column: "ReviewedByAdminId");

            migrationBuilder.CreateIndex(
                name: "IX_RefundRequests_Status_CreatedAt",
                schema: "dbo",
                table: "RefundRequests",
                columns: new[] { "Status", "CreatedAt" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_RefundRequests_UserId_CreatedAt",
                schema: "dbo",
                table: "RefundRequests",
                columns: new[] { "UserId", "CreatedAt" },
                descending: new[] { false, true });

            migrationBuilder.AddForeignKey(
                name: "FK_WalletTransactions_RefundRequests_RefundRequestId",
                schema: "dbo",
                table: "WalletTransactions",
                column: "RefundRequestId",
                principalSchema: "dbo",
                principalTable: "RefundRequests",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_WalletTransactions_RefundRequests_RefundRequestId",
                schema: "dbo",
                table: "WalletTransactions");

            migrationBuilder.DropTable(
                name: "RefundRequests",
                schema: "dbo");

            migrationBuilder.DropIndex(
                name: "IX_WalletTransactions_RefundRequestId",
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
                name: "RefundRequestId",
                schema: "dbo",
                table: "WalletTransactions");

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
        }
    }
}
