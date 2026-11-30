using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OJunnySyS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PosRegisterUserAssignments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddUniqueConstraint(
                name: "AK_PosRegisters_TenantId_Id",
                table: "PosRegisters",
                columns: new[] { "TenantId", "Id" });

            migrationBuilder.CreateTable(
                name: "PosRegisterUsers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false),
                    RegisterId = table.Column<Guid>(type: "char(36)", nullable: false),
                    UserId = table.Column<Guid>(type: "char(36)", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    TenantId = table.Column<Guid>(type: "char(36)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PosRegisterUsers", x => x.Id);
                    table.UniqueConstraint("AK_PosRegisterUsers_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.ForeignKey(
                        name: "FK_PosRegisterUsers_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PosRegisterUsers_PosRegisters_TenantId_RegisterId",
                        columns: x => new { x.TenantId, x.RegisterId },
                        principalTable: "PosRegisters",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PosRegisterUsers_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_PosRegisterUsers_TenantId_RegisterId_UserId",
                table: "PosRegisterUsers",
                columns: new[] { "TenantId", "RegisterId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PosRegisterUsers_TenantId_UserId_RegisterId",
                table: "PosRegisterUsers",
                columns: new[] { "TenantId", "UserId", "RegisterId" });

            migrationBuilder.CreateIndex(
                name: "IX_PosRegisterUsers_UserId",
                table: "PosRegisterUsers",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PosRegisterUsers");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_PosRegisters_TenantId_Id",
                table: "PosRegisters");
        }
    }
}
