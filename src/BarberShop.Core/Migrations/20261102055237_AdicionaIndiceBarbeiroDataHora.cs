using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BarberShop.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaIndiceBarbeiroDataHora : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
{
    migrationBuilder.CreateIndex(
        name: "IX_Agendamento_BarbeiroId_DataHora",
        table: "Agendamento",
        columns: new[] { "BarbeiroId", "DataHora" });
}

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
{
    migrationBuilder.DropIndex(
        name: "IX_Agendamento_BarbeiroId_DataHora",
        table: "Agendamento");
}
    }
}
