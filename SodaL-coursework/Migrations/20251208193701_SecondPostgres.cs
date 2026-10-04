using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace SodaL_coursework.Migrations
{
    public partial class SecondPostgres : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
{
    // Створюємо таблицю Categories
    migrationBuilder.CreateTable(
        name: "Categories",
        columns: table => new
        {
            Id = table.Column<int>(type: "integer", nullable: false)
                .Annotation("Npgsql:ValueGenerationStrategy", Npgsql.EntityFrameworkCore.PostgreSQL.Metadata.NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
            Name = table.Column<string>(type: "text", nullable: false),
            IconUrl = table.Column<string>(type: "text", nullable: true)
        },
        constraints: table =>
        {
            table.PrimaryKey("PK_Categories", x => x.Id);
        });

    // Додаємо дефолтну категорію
    migrationBuilder.InsertData(
        table: "Categories",
        columns: new[] { "Name" },
        values: new object[] { "Uncategorized" });

    // Додаємо колонку CategoryId в Products
    migrationBuilder.AddColumn<int>(
        name: "CategoryId",
        table: "Products",
        type: "integer",
        nullable: false,
        defaultValue: 1); // 1 = "Uncategorized"

    // Створюємо індекс
    migrationBuilder.CreateIndex(
        name: "IX_Products_CategoryId",
        table: "Products",
        column: "CategoryId");

    // Додаємо FK
    migrationBuilder.AddForeignKey(
        name: "FK_Products_Categories_CategoryId",
        table: "Products",
        column: "CategoryId",
        principalTable: "Categories",
        principalColumn: "Id",
        onDelete: ReferentialAction.Cascade);
}
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Products_Categories_CategoryId",
                table: "Products");

            migrationBuilder.DropTable(
                name: "Categories");

            migrationBuilder.DropIndex(
                name: "IX_Products_CategoryId",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "CategoryId",
                table: "Products");
        }
    }
}
