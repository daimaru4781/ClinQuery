using System.Text.Json;
using ClinQuery.Api.Models;
using Dapper;
using Npgsql;

namespace ClinQuery.Api.Templates;

public sealed class TemplateRepository(NpgsqlDataSource dataSource)
{
    /// <summary>
    /// 保存・上書きのあとに DB から返ってくる値
    /// </summary>
    public sealed class SavedTemplate
    {
        public long Id { get; set; }
        public int Version { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    // DB の1行をそのまま受け取る（Dapper が値を入れるので set が要る。jsonb は文字列）
    private sealed class TemplateDbRow
    {
        public long Id { get; set; }
        public long OwnerUserId { get; set; }
        public string OwnerUserName { get; set; } = "";
        public string OwnerDisplayName { get; set; } = "";
        public string Name { get; set; } = "";
        public string Description { get; set; } = "";
        public bool IsShared { get; set; }
        public string Criteria { get; set; } = "";
        public string CodeLabels { get; set; } = "{}";
        public int Version { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    // リポジトリが外に返す形（jsonb は読み戻し済み）
    public sealed record TemplateRow(
        long Id,
        long OwnerUserId,
        string OwnerUserName,
        string OwnerDisplayName,
        string Name,
        string Description,
        bool IsShared,
        Criterion Criteria,
        IReadOnlyDictionary<string, string> CodeLabels,
        int Version,
        DateTime UpdatedAt);

    public sealed class CriteriaTemplateResponse
    {
        public long Id { get; set; }
        public string Name { get; set; } = null!;
        public string Description { get; set; } = null!;
        public bool IsShared { get; set; }
        public string OwnerUserName { get; set; } = null!;
        public string OwnerDisplayName { get; set; } = null!;
        public Criterion Criteria { get; set; } = null!;
        public Dictionary<string, string> CodeLabels { get; set; } = [];
        public int Version { get; set; }
        public DateTime UpdatedAt { get; set; }
        public long OwnerUserId { get; set; } // レスポンスには出さないが、isMine・canEdit・canDelete の計算に使う
    }

    /// <summary>
    /// 抽出条件は画面から届いたときと同じ形（"type" 付き）で保存する
    /// </summary>
    public static readonly JsonSerializerOptions JsonOptions = JsonConfig.CreateWebOptions();

    #region SQLを実行する
    /// <summary>
    /// SQLを実行する
    /// </summary>
    /// <typeparam name="T">データ型</typeparam>
    /// <param name="sql">SQL文</param>
    /// <param name="parameters">パラメータ</param>
    /// <param name="ct">キャンセルトークン</param>
    /// <returns>SQLの実行結果</returns>
    private async Task<IEnumerable<T>> ExecuteSqlQueryAsync<T>(string sql, object parameters, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        return await connection.QueryAsync<T>(new CommandDefinition(sql, parameters, cancellationToken: ct));
    }
    #endregion

    #region 作成者のテンプレートの件数と、同じ名前のテンプレートがあるかを取得する。
    /// <summary>
    /// 作成者のテンプレートの件数と、同じ名前のテンプレートがあるかを取得する。
    /// </summary>
    /// <param name="ownerUserId">作成者（ログイン中の利用者）の ID</param>
    /// <param name="nameKey">TemplateRules でそろえた名前</param>
    /// <param name="excludeId">上書きのときは自分自身の ID。新しく保存するときは null</param>
    /// <param name="ct">キャンセルトークン</param>
    /// <returns>件数（Total）と、同じ名前があるか（NameExists）</returns>
    public async Task<(long Total, bool NameExists)> CountForOwnerAsync(
        long ownerUserId, string nameKey, long? excludeId, CancellationToken ct)
    {
        const string sql = """
        SELECT
            count(*) AS total,
            count(*) FILTER 
            (
                WHERE name_key = @NameKey
                    AND (
                        @ExcludeId::bigint IS NULL OR id <> @ExcludeId
                    )
            ) > 0 AS name_exists
        FROM 
            criteria_templates
        WHERE 
            owner_user_id = @OwnerUserId
        """;

        return (await ExecuteSqlQueryAsync<(long, bool)>(sql,
                new { OwnerUserId = ownerUserId, NameKey = nameKey, ExcludeId = excludeId }, ct)).Single();
    }
    #endregion

    #region criterial_templatesテーブルにテンプレート情報をインサートします。
    /// <summary>
    /// criterial_templatesテーブルにテンプレート情報をインサートします。
    /// </summary>
    /// <param name="codeLabels">病名/検査/処方のコードラベル</param>
    /// <returns></returns>
    public async Task<SavedTemplate?> InsertAsync(
        long ownerUserId,
        string name,
        string nameKey,
        string description,
        Criterion criteria,
        bool isShared,
        Dictionary<string, string> codeLabels,
        CancellationToken ct)
    {
        try
        {
            await using var connection = await dataSource.OpenConnectionAsync(ct);
            return await connection.QuerySingleAsync<SavedTemplate>(new CommandDefinition("""
            INSERT INTO criteria_templates 
            (
                owner_user_id, 
                name, 
                name_key, 
                description, 
                criteria, 
                is_shared, 
                code_labels
            )
            VALUES 
            (
                @OwnerUserId, 
                @Name, 
                @NameKey, 
                @Description, 
                CAST(@Criteria AS jsonb),
                @IsShared,
                CAST(@CodeLabels AS jsonb)
            )
            RETURNING 
                id,
                version, 
                created_at AS CreatedAt, 
                updated_at AS UpdatedAt
            """,
            new
            {
                OwnerUserId = ownerUserId,
                Name = name,
                NameKey = nameKey,
                Description = description,
                Criteria = JsonSerializer.Serialize<Criterion>(criteria, JsonOptions),
                IsShared = isShared,
                CodeLabels = JsonSerializer.Serialize(codeLabels, JsonOptions)
            },
            cancellationToken: ct));
        }
        catch (PostgresException e) when (
                e.SqlState == PostgresErrorCodes.UniqueViolation &&
                e.ConstraintName == "ux_criteria_templates_owner_name")
        {
            return null;
        }
    }
    #endregion

    #region 自分のものと共有されたテンプレートをすべて取得する。
    /// <summary>
    /// 自分のものと共有されたテンプレートをすべて取得する。
    /// </summary>
    /// <param name="userId">ユーザーID</param>
    /// <param name="ct">キャンセルトークン</param>
    /// <returns>実行結果</returns>
    public async Task<IEnumerable<TemplateRow>> ListVisibleAsync(long userId, CancellationToken ct)
    {
        // SQL文を作成する。
        var sql = """
            SELECT
                t.id,
                t.name,
                t.description,
                t.is_shared,
                u.user_name    AS owner_user_name,
                u.display_name AS owner_display_name,
                t.criteria, 
                t.code_labels,
                t.version,
                t.updated_at,
                t.owner_user_id     -- レスポンスには出さないが、isMine・canEdit・canDelete の計算に使う
            FROM 
                criteria_templates t
            JOIN app_users u 
                ON u.id = t.owner_user_id
            WHERE 
                t.owner_user_id = @UserId OR t.is_shared
            ORDER BY
                (t.owner_user_id = @UserId) DESC,                                  -- 自分のものを先に
                CASE WHEN t.owner_user_id = @UserId THEN t.updated_at END DESC,          -- 自分のものは新しい順
                t.name_key                                                         -- 共有のものは名前順
            """;

        // リポジトリの中で、DB の文字列を読み戻してから返す
        var rows = await ExecuteSqlQueryAsync<TemplateDbRow>(sql, new { UserId = userId }, ct);
        return rows.Select(r => new TemplateRow(
            r.Id,
            r.OwnerUserId,
            r.OwnerUserName,
            r.OwnerDisplayName,
            r.Name,
            r.Description,
            r.IsShared,
            JsonSerializer.Deserialize<Criterion>(r.Criteria, JsonOptions)!,
            JsonSerializer.Deserialize<Dictionary<string, string>>(r.CodeLabels, JsonOptions) ?? [],
            r.Version,
            r.UpdatedAt
        )).ToList();
    }
    #endregion
}
