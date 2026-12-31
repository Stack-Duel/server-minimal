namespace StackDuel.DbMigrator.Tests;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class ConsoleTestCollection : ICollectionFixture<MigratorFixture>
{
    public const string Name = "Console";
}
