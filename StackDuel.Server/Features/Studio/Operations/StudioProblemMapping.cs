using Ardalis.Result;
using StackDuel.Server.Features.Problems.Domain.Enums;
using StackDuel.Server.Features.Problems.Domain.Exceptions;
using StackDuel.Server.Features.Problems.Domain.ValueObjects;
using StackDuel.Server.Features.Studio.Contracts;
using StackDuel.Server.Features.Studio.Persistence;

namespace StackDuel.Server.Features.Studio.Operations;

internal static class StudioProblemMapping
{
    private const int MaxTags = 10;

    public static StudioProblemDetail ToDetail(this StudioProblemRow row) =>
        new(
            row.Id,
            row.Slug,
            row.Title,
            row.Question,
            (ProblemStatus)row.Status,
            row.Difficulty,
            new Difficulty(row.Difficulty).Tier,
            row.HasUnpublishedChanges,
            row.PublishedVersion,
            row.Author,
            row.Tags,
            row.CreatedAt,
            row.UpdatedAt
        );

    public static StudioProblemListItem ToListItem(this StudioProblemRow row) =>
        new(
            row.Id,
            row.Slug,
            row.Title,
            (ProblemStatus)row.Status,
            row.Difficulty,
            new Difficulty(row.Difficulty).Tier,
            row.HasUnpublishedChanges,
            row.Author,
            row.Tags,
            row.Languages,
            row.CreatedAt,
            row.UpdatedAt
        );

    public static (ProblemContent? Content, Slug? Slug, List<ValidationError> Errors) Read(SaveProblemRequest request)
    {
        List<ValidationError> errors = [];
        Title? title = Try("Title", () => new Title(request.Title!), errors);
        Slug? slug = title is null ? null : Try("Title", () => Slug.FromTitle(title), errors);
        Question? question = Try("Question", () => new Question(request.Question!), errors);
        Difficulty? difficulty = request.Difficulty is { } value
            ? Try("Difficulty", () => new Difficulty(value), errors)
            : null;
        Tag[] tags =
        [
            .. (request.Tags ?? []).Select(tag => Try("Tags", () => new Tag(tag), errors)).OfType<Tag>().Distinct(),
        ];

        if (request.Difficulty is null)
            errors.Add(new ValidationError("Difficulty", "Difficulty is required."));

        if (tags.Length > MaxTags)
            errors.Add(new ValidationError("Tags", $"A problem can have at most {MaxTags} tags."));

        return errors.Count > 0
            ? (null, null, errors)
            : (new ProblemContent(title!, question!, difficulty!, tags), slug, errors);
    }

    private static T? Try<T>(string field, Func<T> create, List<ValidationError> errors)
        where T : class
    {
        try
        {
            return create();
        }
        catch (Exception exception)
            when (exception
                    is InvalidTitleException
                        or InvalidSlugException
                        or InvalidQuestionException
                        or InvalidDifficultyException
                        or InvalidTagException
            )
        {
            errors.Add(new ValidationError(field, exception.Message));

            return null;
        }
    }
}
