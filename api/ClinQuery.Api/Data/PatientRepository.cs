using ClinQuery.Api.Models;
using Dapper;
using Npgsql;

namespace ClinQuery.Api.Data;

public sealed class PatientRepository(NpgsqlDataSource dataSource)
{
    // 年齢は死亡日があれば死亡時点、なければ今日時点で計算する
    private const string AgeExpression =
        "date_part('year', age(coalesce(p.death_date, current_date), p.birth_date))::int";

    // 並べ替えに使える列はここに書いたものだけ。画面から来た文字列を SQL にそのまま入れない。
    private static readonly Dictionary<string, string> SortColumns = new(StringComparer.OrdinalIgnoreCase)
    {
        ["age"] = "age",
        ["birthDate"] = "p.birth_date",
        ["conditionCount"] = "condition_count",
        ["lastEncounterAt"] = "last_encounter_at",
    };

    public async Task<PagedResult<PatientListItem>> SearchAsync(PatientSearchQuery query, CancellationToken ct)
    {
        // 条件は値をすべてパラメータで渡し、SQL には決まった断片だけを足していく。
        // 段階4の条件ビルダーも、この組み立て方を広げる形で作れる。
        var conditions = new List<string>();
        var parameters = new DynamicParameters();

        if (query.Gender is not null)
        {
            conditions.Add("p.gender = @Gender");
            parameters.Add("Gender", query.Gender);
        }
        if (query.MinAge is not null)
        {
            conditions.Add($"{AgeExpression} >= @MinAge");
            parameters.Add("MinAge", query.MinAge.Value);
        }
        if (query.MaxAge is not null)
        {
            conditions.Add($"{AgeExpression} <= @MaxAge");
            parameters.Add("MaxAge", query.MaxAge.Value);
        }
        if (!string.IsNullOrWhiteSpace(query.ConditionCode))
        {
            conditions.Add("EXISTS (SELECT 1 FROM conditions c WHERE c.patient_id = p.id AND c.code = @ConditionCode)");
            parameters.Add("ConditionCode", query.ConditionCode);
        }

        var where = conditions.Count == 0 ? "" : "WHERE " + string.Join("\n  AND ", conditions);
        var orderColumn = SortColumns.GetValueOrDefault(query.SortBy ?? "", "p.birth_date");
        var direction = string.Equals(query.SortDir, "desc", StringComparison.OrdinalIgnoreCase) ? "DESC" : "ASC";

        parameters.Add("Limit", query.PageSize);
        parameters.Add("Offset", (query.Page - 1) * query.PageSize);

        var sql = $"""
            SELECT count(*) FROM patients p
            {where};

            SELECT
              p.id,
              p.gender::text AS gender,
              to_char(p.birth_date, 'YYYY-MM-DD') AS birth_date,
              to_char(p.death_date, 'YYYY-MM-DD') AS death_date,
              {AgeExpression} AS age,
              (SELECT count(DISTINCT c.code) FROM conditions c WHERE c.patient_id = p.id) AS condition_count,
              (SELECT max(e.start_at) FROM encounters e WHERE e.patient_id = p.id) AS last_encounter_at
            FROM patients p
            {where}
            ORDER BY {orderColumn} {direction} NULLS LAST, p.id
            LIMIT @Limit OFFSET @Offset;
            """;

        await using var connection = await dataSource.OpenConnectionAsync(ct);
        using var results = await connection.QueryMultipleAsync(
            new CommandDefinition(sql, parameters, cancellationToken: ct));

        var total = await results.ReadSingleAsync<long>();
        var items = (await results.ReadAsync<PatientListItem>()).AsList();

        return new PagedResult<PatientListItem>(items, total, query.Page, query.PageSize);
    }
}
