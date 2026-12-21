using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameDistributionPlatform.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddAiKnowledgeChunks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AiKnowledgeChunks",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourceType = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                    SourceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Ordinal = table.Column<int>(type: "int", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Content = table.Column<string>(type: "nvarchar(1100)", maxLength: 1100, nullable: false),
                    SourceUrl = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    ContentHash = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    EmbeddingModel = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: false),
                    EmbeddingDimensions = table.Column<int>(type: "int", nullable: false),
                    EmbeddingData = table.Column<byte[]>(type: "varbinary(6144)", maxLength: 6144, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiKnowledgeChunks", x => x.Id);
                    table.CheckConstraint("CK_AiKnowledgeChunks_Dimensions", "[EmbeddingDimensions] BETWEEN 8 AND 1536");
                    table.CheckConstraint("CK_AiKnowledgeChunks_Source", "[SourceType] IN ('Game', 'Guide') AND [Ordinal] >= 0");
                });

            migrationBuilder.CreateIndex(
                name: "IX_AiKnowledgeChunks_EmbeddingModel_EmbeddingDimensions",
                schema: "dbo",
                table: "AiKnowledgeChunks",
                columns: new[] { "EmbeddingModel", "EmbeddingDimensions" });

            migrationBuilder.CreateIndex(
                name: "IX_AiKnowledgeChunks_SourceType_SourceId_Ordinal",
                schema: "dbo",
                table: "AiKnowledgeChunks",
                columns: new[] { "SourceType", "SourceId", "Ordinal" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AiKnowledgeChunks",
                schema: "dbo");
        }
    }
}
