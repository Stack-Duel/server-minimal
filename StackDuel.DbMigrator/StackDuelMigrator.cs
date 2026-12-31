using System.Reflection;
using PostgresMigrator;
using PostgresMigrator.Migrations;
using StackDuel.DbMigrator.Commands;

namespace StackDuel.DbMigrator;

public static class StackDuelMigrator
{
    public static ScriptGroups Scripts { get; } = ScriptGroups.In(ThisAssembly);

    private static Assembly ThisAssembly => typeof(StackDuelMigrator).Assembly;

    public static Migrator Create() => Migrator.ForScriptsIn(ThisAssembly).WithCommand(GrantAdminCommand.Create);
}
