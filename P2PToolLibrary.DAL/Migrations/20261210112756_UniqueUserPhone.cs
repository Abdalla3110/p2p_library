using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace P2PToolLibrary.DAL.Migrations
{
    /// <inheritdoc />
    public partial class UniqueUserPhone : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "UQ__Users__Phone",
                table: "AspNetUsers",
                column: "Phone",
                unique: true,
                filter: "[Phone] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UQ__Users__Phone",
                table: "AspNetUsers");
        }
    }
}
