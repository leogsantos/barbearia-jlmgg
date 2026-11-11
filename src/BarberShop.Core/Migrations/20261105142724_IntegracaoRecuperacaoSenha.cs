using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BarberShop.Migrations
{
    public partial class IntegracaoRecuperacaoSenha : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // RecuperacaoSenha already creates the table and indexes. Preserve that
            // migration for databases that applied it; this generated snapshot joins main.
            migrationBuilder.Sql("""
                IF USER_ID(N'barber_app_user') IS NOT NULL
                    GRANT SELECT, INSERT, UPDATE ON OBJECT::dbo.PasswordResetCode TO barber_app_user;
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF USER_ID(N'barber_app_user') IS NOT NULL
                    REVOKE SELECT, INSERT, UPDATE ON OBJECT::dbo.PasswordResetCode FROM barber_app_user;
                """);
        }
    }
}
