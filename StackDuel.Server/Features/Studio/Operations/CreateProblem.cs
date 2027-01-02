using System.Globalization;
using Ardalis.Result;
using StackDuel.Kernel.Domain;
using StackDuel.Kernel.Messaging;
using StackDuel.Server.Features.Problems.Domain.ValueObjects;
using StackDuel.Server.Features.Studio.Contracts;
using StackDuel.Server.Features.Studio.Persistence;

namespace StackDuel.Server.Features.Studio.Operations;

public sealed record CreateProblemCommand(string Sub, SaveProblemRequest Problem)
    : ICommand<Result<StudioProblemDetail>>;

internal sealed class CreateProblemHandler(
    StudioAuthorRepository authors,
    StudioProblemRepository problems,
    IUnitOfWork unitOfWork
) : Mediator.ICommandHandler<CreateProblemCommand, Result<StudioProblemDetail>>
{
    public async ValueTask<Result<StudioProblemDetail>> Handle(
        CreateProblemCommand command,
        CancellationToken cancellationToken
    )
    {
        if (await authors.FindIdAsync(command.Sub, cancellationToken) is not { } authorId)
            return Result<StudioProblemDetail>.Forbidden();

        var (content, slug, errors) = StudioProblemMapping.Read(command.Problem);

        if (content is null || slug is null)
            return Result<StudioProblemDetail>.Invalid(errors);

        Guid id = Guid.CreateVersion7();

        await using ITransactionScope transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);

        for (
            int number = 1;
            !await problems.TryAddAsync(id, Numbered(slug, number), content, authorId, cancellationToken);
            number++
        ) { }

        await problems.ReplaceTagsAsync(id, content.Tags, authorId, cancellationToken);
        StudioProblemRow row = (await problems.FindAsync(authorId, id, cancellationToken))!;
        await transaction.CommitAsync(cancellationToken);

        return Result<StudioProblemDetail>.Created(row.ToDetail(), $"/api/v1/studio/problems/{id}");
    }

    private static Slug Numbered(Slug slug, int number)
    {
        if (number == 1)
            return slug;

        string suffix = string.Create(CultureInfo.InvariantCulture, $"-{number}");
        int length = Math.Min(slug.Value.Length, Slug.MaxLength - suffix.Length);

        return new Slug($"{slug.Value[..length].TrimEnd('-')}{suffix}");
    }
}
