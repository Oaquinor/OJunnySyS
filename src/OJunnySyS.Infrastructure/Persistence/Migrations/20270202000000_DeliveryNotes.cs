using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OJunnySyS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DeliveryNotes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DeliveryNotes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false),
                    SaleId = table.Column<Guid>(type: "char(36)", nullable: false),
                    SaleNumber = table.Column<string>(type: "longtext", nullable: false),
                    Customer = table.Column<string>(type: "longtext", nullable: false),
                    Destination = table.Column<string>(type: "varchar(300)", maxLength: 300, nullable: false),
                    IssuedBy = table.Column<Guid>(type: "char(36)", nullable: false),
                    IssuedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: false),
                    ItemsJson = table.Column<string>(type: "longtext", nullable: false),
                    Recipient = table.Column<string>(type: "varchar(120)", maxLength: 120, nullable: true),
                    ConfirmedBy = table.Column<Guid>(type: "char(36)", nullable: true),
                    ReceivedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    TenantId = table.Column<Guid>(type: "char(36)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeliveryNotes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DeliveryNotes_Sales_TenantId_SaleId",
                        columns: x => new { x.TenantId, x.SaleId },
                        principalTable: "Sales",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryNotes_TenantId_SaleId",
                table: "DeliveryNotes",
                columns: new[] { "TenantId", "SaleId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DeliveryNotes");
        }
    }
}
