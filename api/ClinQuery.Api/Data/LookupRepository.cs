using ClinQuery.Api.Models;
using Dapper;
using Npgsql;

namespace ClinQuery.Api.Data;

/// <summary>条件ビルダーのプルダウンに出す、病名・検査項目・処方薬の一覧。</summary>
public sealed class LookupRepository(NpgsqlDataSource dataSource)
{
    /// <summary>患者数の多い病名から順に返す。</summary>
    public Task<IReadOnlyList<CodeSummary>> GetConditionsAsync(int limit, CancellationToken ct) => QueryAsync("""
        SELECT
          c.code,
          min(c.description) AS description,
          NULL AS units,
          count(DISTINCT c.patient_id) AS patient_count
        FROM conditions c
        GROUP BY c.code
        ORDER BY patient_count DESC, c.code
        LIMIT @Limit;
        """, limit, ct);

    /// <summary>数値の結果がある検査項目を、患者数の多い順に返す。</summary>
    public Task<IReadOnlyList<CodeSummary>> GetObservationCodesAsync(int limit, CancellationToken ct) => QueryAsync("""
        SELECT
          o.code,
          min(o.description) AS description,
          min(o.units) AS units,
          count(DISTINCT o.patient_id) AS patient_count
        FROM observations o
        WHERE o.value_num IS NOT NULL
        GROUP BY o.code
        ORDER BY patient_count DESC, o.code
        LIMIT @Limit;
        """, limit, ct);

    /// <summary>処方された患者数の多い薬から順に返す。</summary>
    public Task<IReadOnlyList<CodeSummary>> GetMedicationsAsync(int limit, CancellationToken ct) => QueryAsync("""
        SELECT
          m.code,
          min(m.description) AS description,
          NULL AS units,
          count(DISTINCT m.patient_id) AS patient_count
        FROM medications m
        GROUP BY m.code
        ORDER BY patient_count DESC, m.code
        LIMIT @Limit;
        """, limit, ct);

    private async Task<IReadOnlyList<CodeSummary>> QueryAsync(string sql, int limit, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var rows = await connection.QueryAsync<CodeSummary>(
            new CommandDefinition(sql, new { Limit = limit }, cancellationToken: ct));
        return rows.AsList();
    }
}
