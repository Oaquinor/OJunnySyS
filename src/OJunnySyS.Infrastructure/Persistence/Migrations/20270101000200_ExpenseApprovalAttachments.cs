using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OJunnySyS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ExpenseApprovalAttachments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ExpenseApprovalAttachments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false),
                    ExpenseApprovalRequestId = table.Column<Guid>(type: "char(36)", nullable: false),
                    UploadedByUserId = table.Column<Guid>(type: "char(36)", nullable: false),
                    FileName = table.Column<string>(type: "varchar(180)", maxLength: 180, nullable: false),
                    ContentType = table.Column<string>(type: "varchar(80)", maxLength: 80, nullable: false),
                    SizeBytes = table.Column<int>(type: "int", nullable: false),
                    Sha256 = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    TenantId = table.Column<Guid>(type: "char(36)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExpenseApprovalAttachments", x => x.Id);
                    table.UniqueConstraint("AK_ExpenseApprovalAttachments_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.ForeignKey(
                        name: "FK_ExpenseApprovalAttachments_AspNetUsers_UploadedByUserId",
                        column: x => x.UploadedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExpenseApprovalAttachments_ExpenseApprovalRequests_TenantId_~",
                        columns: x => new { x.TenantId, x.ExpenseApprovalRequestId },
                        principalTable: "ExpenseApprovalRequests",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ExpenseApprovalAttachments_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "ExpenseApprovalAttachmentContents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false),
                    AttachmentId = table.Column<Guid>(type: "char(36)", nullable: false),
                    Content = table.Column<byte[]>(type: "longblob", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    TenantId = table.Column<Guid>(type: "char(36)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExpenseApprovalAttachmentContents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExpenseApprovalAttachmentContents_ExpenseApprovalAttachments~",
                        columns: x => new { x.TenantId, x.AttachmentId },
                        principalTable: "ExpenseApprovalAttachments",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ExpenseApprovalAttachmentContents_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseApprovalAttachmentContents_TenantId_AttachmentId",
                table: "ExpenseApprovalAttachmentContents",
                columns: new[] { "TenantId", "AttachmentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseApprovalAttachments_TenantId_ExpenseApprovalRequestId",
                table: "ExpenseApprovalAttachments",
                columns: new[] { "TenantId", "ExpenseApprovalRequestId" });

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseApprovalAttachments_UploadedByUserId",
                table: "ExpenseApprovalAttachments",
                column: "UploadedByUserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ExpenseApprovalAttachmentContents");

            migrationBuilder.DropTable(
                name: "ExpenseApprovalAttachments");
        }
    }
}
