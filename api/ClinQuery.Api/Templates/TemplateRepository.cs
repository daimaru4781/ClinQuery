using System.Text.Json;
using ClinQuery.Api.Models;
using Dapper;
using Npgsql;

namespace ClinQuery.Api.Templates;

public sealed class TemplateRepository(NpgsqlDataSource dataSource)
{

    /// <summary>保存・上書きのあとに DB から返ってくる値</summary>
    public sealed class SavedTemplate
    {
        public long Id { get; set; }
        public int Version { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    // 抽出条件は画面から届いたときと同じ形（"type" 付き）で保存する
    private static readonly JsonSerializerOptions JsonOptions = JsonConfig.CreateWebOptions();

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

        await using var connection = await dataSource.OpenConnectionAsync(ct);
        return await connection.QuerySingleAsync<(long, bool)>(new CommandDefinition(
            sql, new { OwnerUserId = ownerUserId, NameKey = nameKey, ExcludeId = excludeId }, cancellationToken: ct));
    }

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
}
