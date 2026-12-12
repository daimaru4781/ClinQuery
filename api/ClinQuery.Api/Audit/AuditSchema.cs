using Dapper;
using Npgsql;

namespace ClinQuery.Api.Audit;

/// <summary>起動時に監査ログのテーブルを用意する（db/init は最初の1回しか動かないため）。</summary>
public static class AuditSchema
{
    public const string Sql = """
        CREATE TABLE IF NOT EXISTS audit_logs (
            id            bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            occurred_at   timestamptz NOT NULL DEFAULT now(),
            user_id       bigint,          -- 利用者を削除してもログは残すので、外部キーにはしない
            user_name     text NOT NULL,   -- その時点のユーザー名（あとで変わっても記録は変えない）
            action        text NOT NULL,
            succeeded     boolean NOT NULL DEFAULT true,
            result_count  bigint,          -- 何人分のデータに触れたか
            ip_address    text,
            detail        jsonb            -- 抽出条件・出力した項目など
        );

        CREATE INDEX IF NOT EXISTS ix_audit_logs_occurred_at ON audit_logs (occurred_at DESC);
        CREATE INDEX IF NOT EXISTS ix_audit_logs_user_name   ON audit_logs (user_name, occurred_at DESC);
        CREATE INDEX IF NOT EXISTS ix_audit_logs_action      ON audit_logs (action, occurred_at DESC);

        -- 監査ログは追記だけ。変更・削除・全消去をしようとするとエラーにする
        CREATE OR REPLACE FUNCTION audit_logs_reject_change() RETURNS trigger
        LANGUAGE plpgsql AS $$
        BEGIN
            RAISE EXCEPTION '監査ログは変更・削除できません（%）', TG_OP;
        END;
        $$;

        CREATE OR REPLACE TRIGGER audit_logs_no_update_delete
            BEFORE UPDATE OR DELETE ON audit_logs
            FOR EACH ROW EXECUTE FUNCTION audit_logs_reject_change();

        CREATE OR REPLACE TRIGGER audit_logs_no_truncate
            BEFORE TRUNCATE ON audit_logs
            FOR EACH STATEMENT EXECUTE FUNCTION audit_logs_reject_change();
        """;

    public static async Task EnsureAsync(IServiceProvider services)
    {
        var dataSource = services.GetRequiredService<NpgsqlDataSource>();
        await using var connection = await dataSource.OpenConnectionAsync();
        await connection.ExecuteAsync(Sql);
    }
}
