using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NewAccountingSystem.Server.Migrations;

/// <inheritdoc />
public partial class _20261231061029_ArabicNumbersInSettings : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DeleteData(
            table: "Settings",
            keyColumn: "Key",
            keyValue: "");

        migrationBuilder.InsertData(
            table: "Settings",
            columns: new[] { "Key", "Value" },
            values: new object[] { "UseArabicNumbers", "false" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DeleteData(
            table: "Settings",
            keyColumn: "Key",
            keyValue: "UseArabicNumbers");

        migrationBuilder.InsertData(
            table: "Settings",
            columns: new[] { "Key", "Value" },
            values: new object[] { "", "" });
    }
}
