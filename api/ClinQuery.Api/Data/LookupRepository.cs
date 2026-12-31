using ClinQuery.Api.Models;
using Dapper;
using Npgsql;

namespace ClinQuery.Api.Data;

/// <summary>条件ビルダーのプルダウンに出す、病名・検査項目・処方薬の一覧。</summary>
public sealed class LookupRepository(NpgsqlDataSource dataSource)
{
    #region 病名の抽出SQLクエリ作成(件数指定あり)
    /// <summary>患者数の多い病名から順に返す。</summary>
    /// <param name="limit">URLで指定された返す件数の上限。既定は100件</param>
    /// <param name="ct">リクエストが中断されたときに処理を止めるためのトークン</param>
    /// <returns>抽出した病名の一覧</returns>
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
    #endregion

    #region 検査項目の抽出SQLクエリ作成(件数指定あり)
    /// <summary>数値の結果がある検査項目を、患者数の多い順に返す。</summary>
    /// <param name="limit">URLで指定された返す件数の上限。既定は100件</param>
    /// <param name="ct">リクエストが中断されたときに処理を止めるためのトークン</param>
    /// <returns>抽出した検査項目の一覧</returns>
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
    #endregion

    #region 処方箋の抽出SQLクエリ作成(件数指定あり)
    /// <summary>処方された患者数の多い薬から順に返す。</summary>
    /// <param name="limit">返す件数の上限。既定は100件</param>
    /// <param name="ct">リクエストが中断されたときに処理を止めるためのトークン</param>
    /// <returns>抽出した処方箋の一覧</returns>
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
    #endregion

    #region 病名の抽出SQLクエリ作成(コード指定あり)
    /// <summary>
    /// 指定したコードに紐づく病名レコードを取得する。
    /// </summary>
    /// <param name="codes">URLで指定されたコードの配列</param>
    /// <param name="ct">リクエストが中断されたときに処理を止めるためのトークン</param>
    /// <returns>指定したコードの病名だけを返す（患者数の順位に関係なく）。データにないコードは結果に含まれない。</returns>
    public Task<IReadOnlyList<CodeSummary>> GetConditionsByCodesAsync(string[] codes, CancellationToken ct) => QueryByCodesAsync("""
        SELECT
          c.code,
          min(c.description) AS description,
          NULL AS units,
          count(DISTINCT c.patient_id) AS patient_count
        FROM conditions c
        WHERE c.code = ANY(@Codes)
        GROUP BY c.code
        ORDER BY c.code;
        """, codes, ct
    );
    #endregion

    #region 検査項目の抽出SQLクエリ作成(コード指定あり)
    /// <summary>
    /// 指定したコードの検査項目だけを返す。一覧と同じく、数値の結果がある行だけを数える。
    /// </summary>
    /// <param name="codes">URLで指定されたコードの配列</param>
    /// <param name="ct">リクエストが中断されたときに処理を止めるためのトークン</param>
    /// <returns>コードの一覧</returns>
    public Task<IReadOnlyList<CodeSummary>> GetObservationCodesByCodesAsync(string[] codes, CancellationToken ct) => QueryByCodesAsync("""
        SELECT
          o.code,
          min(o.description) AS description,
          min(o.units) AS units,
          count(DISTINCT o.patient_id) AS patient_count
        FROM observations o
        WHERE o.value_num IS NOT NULL
          AND o.code = ANY(@Codes)
        GROUP BY o.code
        ORDER BY o.code;
        """, codes, ct
    );
    #endregion

    #region 処方箋の抽出SQLクエリ作成(コード指定あり)
    /// <summary>
    /// 指定したコードの処方薬だけを返す。
    /// </summary>
    /// <param name="codes">URLで指定されたコードの配列</param>
    /// <param name="ct">リクエストが中断されたときに処理を止めるためのトークン</param>
    /// <returns>コードの一覧</returns>
    public Task<IReadOnlyList<CodeSummary>> GetMedicationsByCodesAsync(string[] codes, CancellationToken ct) => QueryByCodesAsync("""
        SELECT
          m.code,
          min(m.description) AS description,
          NULL AS units,
          count(DISTINCT m.patient_id) AS patient_count
        FROM medications m
        WHERE m.code = ANY(@Codes)
        GROUP BY m.code
        ORDER BY m.code;
        """, codes, ct
    );
    #endregion

    #region SQLクエリ実行処理(件数指定する場合)
    /// <summary>
    /// SQL クエリを実行して、病名/検査項目/処方箋の一覧を返す。
    /// 返す件数の上限は limit で指定する。
    /// </summary>
    /// <param name="sql">病名/検査項目/処方箋を抽出する SQL クエリ</param>
    /// <param name="limit">URLで指定された返す件数の上限</param>
    /// <param name="ct">リクエストが中断されたときに処理を止めるためのトークン</param>
    /// <returns>抽出した病名/検査項目/処方箋の一覧</returns>
    private async Task<IReadOnlyList<CodeSummary>> QueryAsync(string sql, int limit, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var rows = await connection.QueryAsync<CodeSummary>(
            new CommandDefinition(sql, new { Limit = limit }, cancellationToken: ct));
        return rows.AsList();
    }
    #endregion

    #region SQLクエリ実行処理(コードを指定する場合)
    /// <summary>
    /// SQL クエリを実行して、病名/検査項目/処方箋の一覧を返す。
    /// 返すデータのコードは Codes で指定する。
    /// </summary>
    /// <param name="sql">病名/検査項目/処方箋を抽出する SQL クエリ</param>
    /// <param name="codes">URLで指定されたコードの配列</param>
    /// <param name="ct">リクエストが中断されたときに処理を止めるためのトークン</param>
    /// <returns>抽出した病名/検査項目/処方箋を一覧にしたもの</returns>
    private async Task<IReadOnlyList<CodeSummary>> QueryByCodesAsync(string sql, string[] codes, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var rows = await connection.QueryAsync<CodeSummary>(
            new CommandDefinition(sql, new { Codes = codes }, cancellationToken: ct));

        return rows.AsList();
    }
    #endregion
}
