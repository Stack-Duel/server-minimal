namespace StackDuel.DbMigrator.Tests.Commands;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class ConsoleTestCollection : ICollectionFixture<MigratorFixture>
{
    public const string Name = "Console";
}
