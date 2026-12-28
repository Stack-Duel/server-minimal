using System.CommandLine;
using Spectre.Console;
using StackDuel.DbMigrator.Commands;
using StackDuel.DbMigrator.Infrastructure;

RootCommand root =
[
    with("StackDuel database migration and seeding tool."),
    MigrateCommand.Create(),
    SeedCommand.Create(),
    StatusCommand.Create(),
    BaselineCommand.Create(),
    ResetCommand.Create(),
    GrantAdminCommand.Create(),
    NewScriptCommand.Create(),
];

InvocationConfiguration configuration = new() { EnableDefaultExceptionHandler = false };

try
{
    return await root.Parse(args).InvokeAsync(configuration);
}
catch (ConnectionConfigurationException exception)
{
    AnsiConsole.MarkupLine($"[red]{Markup.Escape(exception.Message)}[/]");
    return UpgradeRunner.Failure;
}
catch (Exception exception)
{
    ExceptionReport.Render(exception, "Unexpected failure");
    return UpgradeRunner.Failure;
}
