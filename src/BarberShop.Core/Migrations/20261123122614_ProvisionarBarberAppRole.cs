using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BarberShop.Migrations
{
    /// <inheritdoc />
    public partial class ProvisionarBarberAppRole : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE OR ALTER PROCEDURE dbo.sp_AgendamentosPorBarbeiro
                    @BarbeiroId INT,
                    @Data DATE
                AS
                BEGIN
                    SET NOCOUNT ON;

                    SELECT AgendamentoId, UsuarioId, BarbeiroId, ServicoId, DataHora, Status,
                           ValorTotal, NomeCliente, TelefoneCliente, Observacoes, DataCriacao
                    FROM dbo.Agendamento
                    WHERE BarbeiroId = @BarbeiroId
                      AND CAST(DataHora AS DATE) = @Data;
                END;
                """);

            migrationBuilder.Sql("""
                IF DATABASE_PRINCIPAL_ID(N'barber_app_role') IS NULL
                    CREATE ROLE [barber_app_role] AUTHORIZATION [dbo];

                IF SUSER_ID(N'barber_app_user') IS NOT NULL
                BEGIN
                    IF USER_ID(N'barber_app_user') IS NULL
                        CREATE USER [barber_app_user] FOR LOGIN [barber_app_user];
                    ELSE
                        ALTER USER [barber_app_user] WITH LOGIN = [barber_app_user];

                    IF NOT EXISTS (
                        SELECT 1
                        FROM sys.database_role_members rm
                        INNER JOIN sys.database_principals r ON r.principal_id = rm.role_principal_id
                        INNER JOIN sys.database_principals u ON u.principal_id = rm.member_principal_id
                        WHERE r.name = N'barber_app_role' AND u.name = N'barber_app_user'
                    )
                        ALTER ROLE [barber_app_role] ADD MEMBER [barber_app_user];
                END;

                GRANT SELECT, INSERT, UPDATE ON OBJECT::dbo.Usuario TO [barber_app_role];
                GRANT SELECT, INSERT, UPDATE ON OBJECT::dbo.Barbeiro TO [barber_app_role];
                GRANT SELECT, INSERT, UPDATE ON OBJECT::dbo.CategoriaServico TO [barber_app_role];
                GRANT SELECT, INSERT, UPDATE ON OBJECT::dbo.Servico TO [barber_app_role];
                GRANT SELECT, INSERT, UPDATE ON OBJECT::dbo.Agendamento TO [barber_app_role];
                GRANT SELECT, INSERT, UPDATE ON OBJECT::dbo.PasswordResetCode TO [barber_app_role];
                GRANT SELECT ON OBJECT::dbo.AgendamentoHistorico TO [barber_app_role];

                IF OBJECT_ID(N'dbo.sp_CriarAgendamento', N'P') IS NOT NULL
                    GRANT EXECUTE ON OBJECT::dbo.sp_CriarAgendamento TO [barber_app_role];
                IF OBJECT_ID(N'dbo.sp_AgendamentosPorBarbeiro', N'P') IS NOT NULL
                    GRANT EXECUTE ON OBJECT::dbo.sp_AgendamentosPorBarbeiro TO [barber_app_role];
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                REVOKE SELECT, INSERT, UPDATE ON OBJECT::dbo.Usuario FROM [barber_app_role];
                REVOKE SELECT, INSERT, UPDATE ON OBJECT::dbo.Barbeiro FROM [barber_app_role];
                REVOKE SELECT, INSERT, UPDATE ON OBJECT::dbo.CategoriaServico FROM [barber_app_role];
                REVOKE SELECT, INSERT, UPDATE ON OBJECT::dbo.Servico FROM [barber_app_role];
                REVOKE SELECT, INSERT, UPDATE ON OBJECT::dbo.Agendamento FROM [barber_app_role];
                REVOKE SELECT, INSERT, UPDATE ON OBJECT::dbo.PasswordResetCode FROM [barber_app_role];
                REVOKE SELECT ON OBJECT::dbo.AgendamentoHistorico FROM [barber_app_role];

                IF OBJECT_ID(N'dbo.sp_CriarAgendamento', N'P') IS NOT NULL
                    REVOKE EXECUTE ON OBJECT::dbo.sp_CriarAgendamento FROM [barber_app_role];
                IF OBJECT_ID(N'dbo.sp_AgendamentosPorBarbeiro', N'P') IS NOT NULL
                    REVOKE EXECUTE ON OBJECT::dbo.sp_AgendamentosPorBarbeiro FROM [barber_app_role];

                IF DATABASE_PRINCIPAL_ID(N'barber_app_role') IS NOT NULL
                BEGIN
                    IF USER_ID(N'barber_app_user') IS NOT NULL
                        ALTER ROLE [barber_app_role] DROP MEMBER [barber_app_user];
                    DROP ROLE [barber_app_role];
                END;
                """);

            // A procedure nasce no Up desta migration.
            migrationBuilder.Sql("DROP PROCEDURE IF EXISTS dbo.sp_AgendamentosPorBarbeiro;");
        }
    }
}
