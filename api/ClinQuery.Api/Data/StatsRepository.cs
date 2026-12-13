using ClinQuery.Api.Models;
using Dapper;
using Npgsql;

namespace ClinQuery.Api.Data;

/// <summary>抽出した患者の集計。条件は CriteriaSqlBuilder で SQL にし、検証済みであること。</summary>
public sealed class StatsRepository(NpgsqlDataSource dataSource)
{
    private const int AgeBandCount = 10;   // 0〜9歳 … 80〜89歳、90歳以上
    private const int MonthCount = 36;

    public async Task<PatientStats> GetStatsAsync(Criterion? criteria, CancellationToken ct)
    {
        var built = CriteriaSqlBuilder.Build(criteria);
        var age = CriteriaSqlBuilder.AgeExpression;

        // 3つの集計を1回の往復でまとめて取る
        var sql = $"""
            SELECT
              count(*) AS total,
              count(*) FILTER (WHERE p.gender = 'F') AS female,
              count(*) FILTER (WHERE p.gender = 'M') AS male,
              percentile_cont(0.5) WITHIN GROUP (ORDER BY {age}) AS median_age
            FROM patients p
            WHERE {built.Where};

            SELECT
              LEAST({age} / 10, {AgeBandCount - 1}) * 10 AS "from",
              count(*) FILTER (WHERE p.gender = 'F') AS female,
              count(*) FILTER (WHERE p.gender = 'M') AS male
            FROM patients p
            WHERE {built.Where}
            GROUP BY 1
            ORDER BY 1;

            WITH cohort AS (
              SELECT p.id FROM patients p WHERE {built.Where}
            ),
            months AS (
              SELECT generate_series(
                       last_month - interval '{MonthCount - 1} months', last_month, interval '1 month') AS m
              FROM (SELECT date_trunc('month', max(start_at)) AS last_month FROM encounters) bounds
            )
            SELECT
              to_char(months.m, 'YYYY-MM') AS month,
              count(DISTINCT e.patient_id) AS patients,
              count(e.id) AS encounters
            FROM months
            LEFT JOIN encounters e
              ON e.start_at >= months.m
             AND e.start_at < months.m + interval '1 month'
             AND e.patient_id IN (SELECT id FROM cohort)
            GROUP BY months.m
            ORDER BY months.m;
            """;

        await using var connection = await dataSource.OpenConnectionAsync(ct);
        using var results = await connection.QueryMultipleAsync(
            new CommandDefinition(sql, new DynamicParameters(built.Parameters), cancellationToken: ct));

        var stats = await results.ReadSingleAsync<PatientStats>();
        var bands = (await results.ReadAsync<AgeBand>()).ToDictionary(b => b.From);
        stats.Monthly = (await results.ReadAsync<MonthlyCount>()).AsList();

        // 該当者がいない年代も 0 人として返す（グラフの横軸をいつも同じにするため）
        stats.AgeBands = Enumerable.Range(0, AgeBandCount)
            .Select(i => bands.GetValueOrDefault(i * 10) ?? new AgeBand { From = i * 10 })
            .ToArray();

        return stats;
    }

    public async Task<ObservationStats> GetObservationStatsAsync(Criterion? criteria, string code, CancellationToken ct)
    {
        var built = CriteriaSqlBuilder.Build(criteria);
        var parameters = new DynamicParameters(built.Parameters);
        parameters.Add("Code", code);

        var sql = $"""
            SELECT min(o.description) AS description, min(o.units) AS units
            FROM observations o
            WHERE o.code = @Code;

            SELECT latest.value_num
            FROM (
              SELECT DISTINCT ON (o.patient_id) o.value_num
              FROM observations o
              WHERE o.code = @Code
                AND o.value_num IS NOT NULL
                AND o.patient_id IN (SELECT p.id FROM patients p WHERE {built.Where})
              ORDER BY o.patient_id, o.observed_at DESC
            ) latest;
            """;

        await using var connection = await dataSource.OpenConnectionAsync(ct);
        using var results = await connection.QueryMultipleAsync(
            new CommandDefinition(sql, parameters, cancellationToken: ct));

        var stats = await results.ReadSingleAsync<ObservationStats>();
        var values = (await results.ReadAsync<decimal>()).AsList();
        var summary = Distribution.Summarize(values);

        stats.Code = code;
        stats.Patients = values.Count;
        stats.Min = summary.Min;
        stats.Max = summary.Max;
        stats.Median = summary.Median;
        stats.Bins = summary.Bins;
        return stats;
    }
}
