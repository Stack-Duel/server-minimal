using Dapper;
using StackDuel.Server.Features.Languages.Contracts;
using StackDuel.Server.Platform.Persistence;

namespace StackDuel.Server.Features.Languages.Persistence;

internal sealed record LanguageVersionRow(string Slug, string Name, string Version);

internal sealed class LanguageReadRepository(IDbSession session)
{
    public async Task<IReadOnlyList<LanguageDetail>> GetAllAsync(CancellationToken cancellationToken)
    {
        var connection = await session.GetConnectionAsync(cancellationToken);

        var rows = await connection.QueryAsync<LanguageVersionRow>(
            """
            select l.slug, l.name, v.version
            from languages l
            join language_versions v on v.language_id = l.id and v.is_active
            where l.is_active
            order by l.name, string_to_array(v.version, '.')::int[] desc
            """,
            transaction: session.Transaction
        );

        return
        [
            .. rows.GroupBy(row => (row.Slug, row.Name))
                .Select(language => new LanguageDetail(
                    language.Key.Slug,
                    language.Key.Name,
                    [.. language.Select(row => row.Version)]
                )),
        ];
    }
}
