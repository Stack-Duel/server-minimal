using Dapper;
using StackDuel.Server.Features.Languages.Contracts;
using StackDuel.Server.Platform.Persistence;

namespace StackDuel.Server.Features.Users.Persistence;

internal sealed class UserLanguageRepository(IDbSession session)
{
    public async Task<IReadOnlyList<LanguageSummary>> FindBySubAsync(string sub, CancellationToken cancellationToken)
    {
        var connection = await session.GetConnectionAsync(cancellationToken);

        var languages = await connection.QueryAsync<LanguageSummary>(
            """
            select l.slug, l.name
            from user_languages ul
            join users u on u.id = ul.user_id
            join languages l on l.id = ul.language_id
            where u.sub = @sub and l.is_active
            order by ul.position
            """,
            new { sub },
            session.Transaction
        );
        return [.. languages];
    }

    public async Task<IReadOnlyList<LanguageSummary>> FindPublicByUsernameAsync(
        string username,
        CancellationToken cancellationToken
    )
    {
        var connection = await session.GetConnectionAsync(cancellationToken);

        var languages = await connection.QueryAsync<LanguageSummary>(
            """
            select l.slug, l.name
            from user_languages ul
            join users u on u.id = ul.user_id
            join languages l on l.id = ul.language_id
            where lower(u.username) = lower(@username) and not u.is_private and l.is_active
            order by ul.position
            """,
            new { username },
            session.Transaction
        );
        return [.. languages];
    }

    public async Task<int> ReplaceAsync(Guid userId, string[] slugs, CancellationToken cancellationToken)
    {
        var connection = await session.GetConnectionAsync(cancellationToken);

        await connection.ExecuteAsync(
            "delete from user_languages where user_id = @userId",
            new { userId },
            session.Transaction
        );

        return await connection.ExecuteAsync(
            """
            insert into user_languages (user_id, language_id, position)
            select @userId, l.id, chosen.position
            from unnest(@slugs) with ordinality as chosen (slug, position)
            join languages l on l.slug = chosen.slug and l.is_active
            """,
            new { userId, slugs },
            session.Transaction
        );
    }
}
