using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameDistributionPlatform.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddWalletFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "WalletOperations",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Operation = table.Column<int>(type: "int", nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestHash = table.Column<byte[]>(type: "binary(32)", fixedLength: true, maxLength: 32, nullable: false),
                    FingerprintVersion = table.Column<int>(type: "int", nullable: false),
                    ResourceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OutcomeCode = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    HttpStatus = table.Column<int>(type: "int", nullable: false),
                    ReceiptVersion = table.Column<int>(type: "int", nullable: false),
                    CompletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WalletOperations", x => x.Id);
                    table.CheckConstraint("CK_WalletOperations_Receipt", "[FingerprintVersion] > 0 AND [ReceiptVersion] > 0 AND [HttpStatus] BETWEEN 200 AND 599");
                    table.CheckConstraint("CK_WalletOperations_Type", "[Operation] IN (0, 1, 2)");
                    table.ForeignKey(
                        name: "FK_WalletOperations_AspNetUsers_ActorUserId",
                        column: x => x.ActorUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Wallets",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Currency = table.Column<string>(type: "varchar(3)", unicode: false, maxLength: 3, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Balance = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    LastSequence = table.Column<long>(type: "bigint", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Wallets", x => x.Id);
                    table.CheckConstraint("CK_Wallets_Balance", "CAST([Balance] AS decimal(18,2)) >= 0");
                    table.CheckConstraint("CK_Wallets_Currency", "[Currency] = 'VND'");
                    table.CheckConstraint("CK_Wallets_LastSequence", "[LastSequence] >= 0");
                    table.CheckConstraint("CK_Wallets_Status", "[Status] IN (0, 1)");
                    table.ForeignKey(
                        name: "FK_Wallets_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "WalletTopupRequests",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WalletId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    RequestedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ReviewedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ReviewedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RejectionReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WalletTopupRequests", x => x.Id);
                    table.UniqueConstraint("AK_WalletTopupRequests_WalletId_Id", x => new { x.WalletId, x.Id });
                    table.CheckConstraint("CK_WalletTopupRequests_Amount", "CAST([Amount] AS decimal(18,2)) > 0 AND\nCAST([Amount] AS decimal(18,2)) = CAST([Amount] AS bigint)");
                    table.CheckConstraint("CK_WalletTopupRequests_Decision", "([Status] = 0 AND [ReviewedAtUtc] IS NULL AND [ReviewedByUserId] IS NULL AND [RejectionReason] IS NULL)\nOR ([Status] IN (1, 2) AND [ReviewedAtUtc] IS NOT NULL AND [ReviewedAtUtc] >= [RequestedAtUtc]\n    AND [ReviewedByUserId] IS NOT NULL\n    AND (([Status] = 1 AND [RejectionReason] IS NULL)\n        OR ([Status] = 2 AND [RejectionReason] IS NOT NULL AND TRIM([RejectionReason]) <> '')))");
                    table.ForeignKey(
                        name: "FK_WalletTopupRequests_AspNetUsers_ReviewedByUserId",
                        column: x => x.ReviewedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_WalletTopupRequests_Wallets_WalletId",
                        column: x => x.WalletId,
                        principalSchema: "dbo",
                        principalTable: "Wallets",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "WalletTransactions",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WalletId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WalletOperationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Type = table.Column<int>(type: "int", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    BalanceBefore = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    BalanceAfter = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Sequence = table.Column<long>(type: "bigint", nullable: false),
                    TopupRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PostedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WalletTransactions", x => x.Id);
                    table.CheckConstraint("CK_WalletTransactions_Money", "CAST([Amount] AS decimal(18,2)) > 0 AND CAST([BalanceBefore] AS decimal(18,2)) >= 0\nAND CAST([BalanceAfter] AS decimal(18,2)) >= 0");
                    table.CheckConstraint("CK_WalletTransactions_Sequence", "[Sequence] > 0");
                    table.CheckConstraint("CK_WalletTransactions_SourceAndBalance", "([Type] = 0 AND [TopupRequestId] IS NOT NULL AND [PaymentId] IS NULL\n    AND CAST([BalanceAfter] AS decimal(18,2)) =\n        CAST([BalanceBefore] AS decimal(18,2)) + CAST([Amount] AS decimal(18,2)))\nOR ([Type] = 1 AND [PaymentId] IS NOT NULL AND [TopupRequestId] IS NULL\n    AND CAST([BalanceAfter] AS decimal(18,2)) =\n        CAST([BalanceBefore] AS decimal(18,2)) - CAST([Amount] AS decimal(18,2)))");
                    table.ForeignKey(
                        name: "FK_WalletTransactions_Payments_PaymentId",
                        column: x => x.PaymentId,
                        principalTable: "Payments",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_WalletTransactions_WalletOperations_WalletOperationId",
                        column: x => x.WalletOperationId,
                        principalSchema: "dbo",
                        principalTable: "WalletOperations",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_WalletTransactions_WalletTopupRequests_WalletId_TopupRequestId",
                        columns: x => new { x.WalletId, x.TopupRequestId },
                        principalSchema: "dbo",
                        principalTable: "WalletTopupRequests",
                        principalColumns: new[] { "WalletId", "Id" });
                    table.ForeignKey(
                        name: "FK_WalletTransactions_Wallets_WalletId",
                        column: x => x.WalletId,
                        principalSchema: "dbo",
                        principalTable: "Wallets",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_WalletOperations_ActorUserId_Operation_IdempotencyKey",
                schema: "dbo",
                table: "WalletOperations",
                columns: new[] { "ActorUserId", "Operation", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Wallets_UserId_Currency",
                schema: "dbo",
                table: "Wallets",
                columns: new[] { "UserId", "Currency" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WalletTopupRequests_RequestedAtUtc_Id",
                schema: "dbo",
                table: "WalletTopupRequests",
                columns: new[] { "RequestedAtUtc", "Id" },
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_WalletTopupRequests_ReviewedByUserId",
                schema: "dbo",
                table: "WalletTopupRequests",
                column: "ReviewedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_WalletTopupRequests_Status_RequestedAtUtc_Id",
                schema: "dbo",
                table: "WalletTopupRequests",
                columns: new[] { "Status", "RequestedAtUtc", "Id" },
                descending: new[] { false, true, true });

            migrationBuilder.CreateIndex(
                name: "IX_WalletTopupRequests_WalletId_RequestedAtUtc_Id",
                schema: "dbo",
                table: "WalletTopupRequests",
                columns: new[] { "WalletId", "RequestedAtUtc", "Id" },
                descending: new[] { false, true, true });

            migrationBuilder.CreateIndex(
                name: "IX_WalletTransactions_PaymentId",
                schema: "dbo",
                table: "WalletTransactions",
                column: "PaymentId",
                unique: true,
                filter: "[PaymentId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_WalletTransactions_TopupRequestId",
                schema: "dbo",
                table: "WalletTransactions",
                column: "TopupRequestId",
                unique: true,
                filter: "[TopupRequestId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_WalletTransactions_WalletId_Sequence",
                schema: "dbo",
                table: "WalletTransactions",
                columns: new[] { "WalletId", "Sequence" },
                unique: true,
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_WalletTransactions_WalletId_TopupRequestId",
                schema: "dbo",
                table: "WalletTransactions",
                columns: new[] { "WalletId", "TopupRequestId" });

            migrationBuilder.CreateIndex(
                name: "IX_WalletTransactions_WalletId_Type_PostedAtUtc",
                schema: "dbo",
                table: "WalletTransactions",
                columns: new[] { "WalletId", "Type", "PostedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_WalletTransactions_WalletOperationId",
                schema: "dbo",
                table: "WalletTransactions",
                column: "WalletOperationId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WalletTransactions",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "WalletOperations",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "WalletTopupRequests",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "Wallets",
                schema: "dbo");
        }
    }
}
