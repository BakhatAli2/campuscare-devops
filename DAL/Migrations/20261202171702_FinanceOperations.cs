using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DAL.Migrations
{
    /// <inheritdoc />
    public partial class FinanceOperations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "FeeStructure",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FeeStructure", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "FeeInvoice",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                    FeeStructureId = table.Column<Guid>(type: "uuid", nullable: false),
                    FeeName = table.Column<string>(type: "text", nullable: false),
                    Period = table.Column<string>(type: "text", nullable: false),
                    Due = table.Column<DateOnly>(type: "date", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    Discount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    Fine = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    Collected = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FeeInvoice", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FeeInvoice_FeeStructure_FeeStructureId",
                        column: x => x.FeeStructureId,
                        principalTable: "FeeStructure",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FeeInvoice_Users_StudentId",
                        column: x => x.StudentId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FeePayment",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FeeInvoiceId = table.Column<Guid>(type: "uuid", nullable: false),
                    Reference = table.Column<string>(type: "text", nullable: false),
                    Method = table.Column<string>(type: "text", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    Status = table.Column<string>(type: "text", nullable: false),
                    Submitted = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ReviewedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    ReviewedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Notes = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FeePayment", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FeePayment_FeeInvoice_FeeInvoiceId",
                        column: x => x.FeeInvoiceId,
                        principalTable: "FeeInvoice",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_FeePayment_Users_ReviewedBy",
                        column: x => x.ReviewedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FeeInvoice_FeeStructureId",
                table: "FeeInvoice",
                column: "FeeStructureId");

            migrationBuilder.CreateIndex(
                name: "IX_FeeInvoice_StudentId_FeeStructureId_Period",
                table: "FeeInvoice",
                columns: new[] { "StudentId", "FeeStructureId", "Period" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FeePayment_FeeInvoiceId",
                table: "FeePayment",
                column: "FeeInvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_FeePayment_Reference",
                table: "FeePayment",
                column: "Reference",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FeePayment_ReviewedBy",
                table: "FeePayment",
                column: "ReviewedBy");

            migrationBuilder.CreateIndex(
                name: "IX_FeeStructure_Name",
                table: "FeeStructure",
                column: "Name",
                unique: true);
            migrationBuilder.Sql("""
                ALTER TABLE "FeeStructure" ENABLE ROW LEVEL SECURITY;
                ALTER TABLE "FeeInvoice" ENABLE ROW LEVEL SECURITY;
                ALTER TABLE "FeePayment" ENABLE ROW LEVEL SECURITY;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FeePayment");

            migrationBuilder.DropTable(
                name: "FeeInvoice");

            migrationBuilder.DropTable(
                name: "FeeStructure");
        }
    }
}
