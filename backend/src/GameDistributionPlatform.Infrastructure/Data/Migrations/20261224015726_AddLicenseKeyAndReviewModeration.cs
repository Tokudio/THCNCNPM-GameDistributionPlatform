using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameDistributionPlatform.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddLicenseKeyAndReviewModeration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "LicenseKey",
                table: "UserLibraries",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "");

            if (ActiveProvider == "Microsoft.EntityFrameworkCore.SqlServer")
            {
                migrationBuilder.Sql("""
                    EXEC(N'
                    DECLARE @Alphabet CHAR(32) = ''ABCDEFGHJKLMNPQRSTUVWXYZ23456789'';
                    UPDATE ul
                    SET LicenseKey = CONCAT(
                        ''GVLT-'',
                        SUBSTRING(@Alphabet, (CAST(SUBSTRING(h.HashBytes, 1, 1) AS INT) % 32) + 1, 1),
                        SUBSTRING(@Alphabet, (CAST(SUBSTRING(h.HashBytes, 2, 1) AS INT) % 32) + 1, 1),
                        SUBSTRING(@Alphabet, (CAST(SUBSTRING(h.HashBytes, 3, 1) AS INT) % 32) + 1, 1),
                        SUBSTRING(@Alphabet, (CAST(SUBSTRING(h.HashBytes, 4, 1) AS INT) % 32) + 1, 1),
                        ''-'',
                        SUBSTRING(@Alphabet, (CAST(SUBSTRING(h.HashBytes, 5, 1) AS INT) % 32) + 1, 1),
                        SUBSTRING(@Alphabet, (CAST(SUBSTRING(h.HashBytes, 6, 1) AS INT) % 32) + 1, 1),
                        SUBSTRING(@Alphabet, (CAST(SUBSTRING(h.HashBytes, 7, 1) AS INT) % 32) + 1, 1),
                        SUBSTRING(@Alphabet, (CAST(SUBSTRING(h.HashBytes, 8, 1) AS INT) % 32) + 1, 1),
                        ''-'',
                        SUBSTRING(@Alphabet, (CAST(SUBSTRING(h.HashBytes, 9, 1) AS INT) % 32) + 1, 1),
                        SUBSTRING(@Alphabet, (CAST(SUBSTRING(h.HashBytes, 10, 1) AS INT) % 32) + 1, 1),
                        SUBSTRING(@Alphabet, (CAST(SUBSTRING(h.HashBytes, 11, 1) AS INT) % 32) + 1, 1),
                        SUBSTRING(@Alphabet, (CAST(SUBSTRING(h.HashBytes, 12, 1) AS INT) % 32) + 1, 1)
                    )
                    FROM dbo.UserLibraries AS ul
                    CROSS APPLY (
                        SELECT HASHBYTES(''SHA2_256'', CONVERT(VARBINARY(16), ul.Id) + CONVERT(VARBINARY(16), ul.OrderItemId) + CRYPT_GEN_RANDOM(16)) AS HashBytes
                    ) AS h
                    WHERE ul.LicenseKey = N'''' OR ul.LicenseKey IS NULL;
                    ');
                    """);
            }

            migrationBuilder.AddColumn<bool>(
                name: "IsHidden",
                schema: "dbo",
                table: "GameReviews",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "ModeratedAt",
                schema: "dbo",
                table: "GameReviews",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ModeratedByAdminId",
                schema: "dbo",
                table: "GameReviews",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ModerationNote",
                schema: "dbo",
                table: "GameReviews",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserLibraries_LicenseKey",
                table: "UserLibraries",
                column: "LicenseKey",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_UserLibraries_LicenseKey",
                table: "UserLibraries");

            migrationBuilder.DropColumn(
                name: "LicenseKey",
                table: "UserLibraries");

            migrationBuilder.DropColumn(
                name: "IsHidden",
                schema: "dbo",
                table: "GameReviews");

            migrationBuilder.DropColumn(
                name: "ModeratedAt",
                schema: "dbo",
                table: "GameReviews");

            migrationBuilder.DropColumn(
                name: "ModeratedByAdminId",
                schema: "dbo",
                table: "GameReviews");

            migrationBuilder.DropColumn(
                name: "ModerationNote",
                schema: "dbo",
                table: "GameReviews");
        }
    }
}
