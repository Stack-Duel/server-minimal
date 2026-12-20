using DbUp.Postgresql;

namespace StackDuel.DbMigrator.Migrations;

internal sealed class StandardConformingConnectionManager : PostgresqlConnectionManager
{
    public StandardConformingConnectionManager(string connectionString)
        : base(connectionString)
    {
        StandardConformingStrings = true;
    }
}
