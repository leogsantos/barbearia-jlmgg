SET NOCOUNT ON;

DECLARE @PasswordBytes varbinary(256) =
    CONVERT(varbinary(256), '0x$(BarberAppPasswordHex)', 1);
DECLARE @Password nvarchar(128) = CONVERT(nvarchar(128), @PasswordBytes);
DECLARE @LoginSql nvarchar(max);

IF SUSER_ID(N'barber_app_user') IS NULL
    SET @LoginSql = N'CREATE LOGIN [barber_app_user] WITH PASSWORD = '
        + QUOTENAME(@Password, N'''')
        + N', CHECK_POLICY = ON, CHECK_EXPIRATION = OFF;';
ELSE
    SET @LoginSql = N'ALTER LOGIN [barber_app_user] WITH PASSWORD = '
        + QUOTENAME(@Password, N'''')
        + N', CHECK_POLICY = ON, CHECK_EXPIRATION = OFF;';

EXEC sys.sp_executesql @LoginSql;

DECLARE @DatabaseName sysname = N'$(DatabaseName)';
IF DB_ID(@DatabaseName) IS NOT NULL
BEGIN
    DECLARE @DatabaseSql nvarchar(max) =
        N'USE ' + QUOTENAME(@DatabaseName) + N';
          IF DATABASE_PRINCIPAL_ID(N''barber_app_role'') IS NULL
              CREATE ROLE [barber_app_role] AUTHORIZATION [dbo];
          IF DATABASE_PRINCIPAL_ID(N''barber_app_user'') IS NULL
              CREATE USER [barber_app_user] FOR LOGIN [barber_app_user];
          ELSE
              ALTER USER [barber_app_user] WITH LOGIN = [barber_app_user];
          IF NOT EXISTS (
              SELECT 1
              FROM sys.database_role_members rm
              INNER JOIN sys.database_principals r ON r.principal_id = rm.role_principal_id
              INNER JOIN sys.database_principals u ON u.principal_id = rm.member_principal_id
              WHERE r.name = N''barber_app_role'' AND u.name = N''barber_app_user''
          )
              ALTER ROLE [barber_app_role] ADD MEMBER [barber_app_user];';
    EXEC sys.sp_executesql @DatabaseSql;
END;
