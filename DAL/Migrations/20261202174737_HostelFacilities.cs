using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DAL.Migrations
{
    /// <inheritdoc />
    public partial class HostelFacilities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Building",
                table: "ResidenceRoom",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Floor",
                table: "ResidenceRoom",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "RoomType",
                table: "ResidenceRoom",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Policy",
                table: "Hostel",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ResidenceType",
                table: "Hostel",
                type: "text",
                nullable: false,
                defaultValue: "General");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Building",
                table: "ResidenceRoom");

            migrationBuilder.DropColumn(
                name: "Floor",
                table: "ResidenceRoom");

            migrationBuilder.DropColumn(
                name: "RoomType",
                table: "ResidenceRoom");

            migrationBuilder.DropColumn(
                name: "Policy",
                table: "Hostel");

            migrationBuilder.DropColumn(
                name: "ResidenceType",
                table: "Hostel");
        }
    }
}
