using ClinQuery.Api.Models;
using Dapper;
using Npgsql;

namespace ClinQuery.Api.Data;

public sealed class ConditionRepository(NpgsqlDataSource dataSource)
{
    /// <summary>患者数の多い病名から順に返す（検索画面のプルダウン用）。</summary>
    public async Task<IReadOnlyList<ConditionSummary>> GetTopAsync(int limit, CancellationToken ct)
    {
        const string sql = """
            SELECT
              c.code,
              min(c.description) AS description,
              count(DISTINCT c.patient_id) AS patient_count
            FROM conditions c
            GROUP BY c.code
            ORDER BY patient_count DESC, c.code
            LIMIT @Limit;
            """;

        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var rows = await connection.QueryAsync<ConditionSummary>(
            new CommandDefinition(sql, new { Limit = limit }, cancellationToken: ct));
        return rows.AsList();
    }
}
