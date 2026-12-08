using ClinQuery.Api.Models;
using Dapper;
using Npgsql;

namespace ClinQuery.Api.Data;

public sealed class PatientRepository(NpgsqlDataSource dataSource)
{
    // 並べ替えに使える列はここに書いたものだけ。画面から来た文字列を SQL にそのまま入れない。
    private static readonly Dictionary<string, string> SortColumns = new(StringComparer.OrdinalIgnoreCase)
    {
        ["age"] = "age",
        ["birthDate"] = "p.birth_date",
        ["conditionCount"] = "condition_count",
        ["lastEncounterAt"] = "last_encounter_at",
    };

    /// <summary>抽出条件に合う患者を、件数と1ページ分の一覧で返す。条件は検証済みであること。</summary>
    public async Task<PagedResult<PatientListItem>> SearchAsync(PatientSearchRequest request, CancellationToken ct)
    {
        var criteria = CriteriaSqlBuilder.Build(request.Criteria);

        var parameters = new DynamicParameters(criteria.Parameters);
        parameters.Add("Limit", request.PageSize);
        parameters.Add("Offset", (request.Page - 1) * request.PageSize);

        var orderColumn = SortColumns.GetValueOrDefault(request.SortBy ?? "", "p.birth_date");
        var direction = string.Equals(request.SortDir, "desc", StringComparison.OrdinalIgnoreCase) ? "DESC" : "ASC";

        var sql = $"""
            SELECT count(*) FROM patients p
            WHERE {criteria.Where};

            SELECT
              p.id,
              p.gender::text AS gender,
              to_char(p.birth_date, 'YYYY-MM-DD') AS birth_date,
              to_char(p.death_date, 'YYYY-MM-DD') AS death_date,
              {CriteriaSqlBuilder.AgeExpression} AS age,
              (SELECT count(DISTINCT c.code) FROM conditions c WHERE c.patient_id = p.id) AS condition_count,
              (SELECT max(e.start_at) FROM encounters e WHERE e.patient_id = p.id) AS last_encounter_at
            FROM patients p
            WHERE {criteria.Where}
            ORDER BY {orderColumn} {direction} NULLS LAST, p.id
            LIMIT @Limit OFFSET @Offset;
            """;

        await using var connection = await dataSource.OpenConnectionAsync(ct);
        using var results = await connection.QueryMultipleAsync(
            new CommandDefinition(sql, parameters, cancellationToken: ct));

        var total = await results.ReadSingleAsync<long>();
        var items = (await results.ReadAsync<PatientListItem>()).AsList();

        return new PagedResult<PatientListItem>(items, total, request.Page, request.PageSize);
    }
}
