using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OJunnySyS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AttachmentLegalHoldHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AttachmentLegalHoldEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false),
                    AttachmentKind = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false),
                    AttachmentId = table.Column<Guid>(type: "char(36)", nullable: false),
                    ParentNumber = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false),
                    FileName = table.Column<string>(type: "varchar(180)", maxLength: 180, nullable: false),
                    Sha256 = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false),
                    HoldPlaced = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    Reason = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: false),
                    ActorUserId = table.Column<Guid>(type: "char(36)", nullable: false),
                    OccurredAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: false),
                    AttachmentRevision = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    TenantId = table.Column<Guid>(type: "char(36)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AttachmentLegalHoldEvents", x => x.Id);
                    table.UniqueConstraint("AK_AttachmentLegalHoldEvents_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.ForeignKey(
                        name: "FK_AttachmentLegalHoldEvents_AspNetUsers_ActorUserId",
                        column: x => x.ActorUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AttachmentLegalHoldEvents_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_AttachmentLegalHoldEvents_ActorUserId",
                table: "AttachmentLegalHoldEvents",
                column: "ActorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_AttachmentLegalHoldEvents_TenantId_AttachmentKind_Attachment~",
                table: "AttachmentLegalHoldEvents",
                columns: new[] { "TenantId", "AttachmentKind", "AttachmentId", "OccurredAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AttachmentLegalHoldEvents");
        }
    }
}
