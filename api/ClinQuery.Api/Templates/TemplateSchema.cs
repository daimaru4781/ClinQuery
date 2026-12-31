using Dapper;
using Npgsql;

namespace ClinQuery.Api.Templates;

public static class TemplateSchema
{
    public const string Sql = """
        CREATE TABLE IF NOT EXISTS criteria_templates (
            id            bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            owner_user_id bigint NOT NULL REFERENCES app_users (id),
            name          text NOT NULL,
            name_key      text NOT NULL,   -- (owner_user_id, name_key) で一意
            description   text NOT NULL DEFAULT '',   
            criteria      jsonb NOT NULL,
            is_shared     boolean NOT NULL DEFAULT false,
            version       integer NOT NULL DEFAULT 1,
            created_at    timestamptz NOT NULL DEFAULT now(),
            updated_at    timestamptz NOT NULL DEFAULT now(),
            code_labels   jsonb NOT NULL DEFAULT '{}'
        );

        CREATE UNIQUE INDEX IF NOT EXISTS ux_criteria_templates_owner_name ON criteria_templates (owner_user_id, name_key);
        CREATE INDEX IF NOT EXISTS ix_criteria_templates_shared   ON criteria_templates (name_key) WHERE is_shared;
        """;

    public static async Task EnsureAsync(IServiceProvider services)
    {
        var dataSource = services.GetRequiredService<NpgsqlDataSource>();
        await using var connection = await dataSource.OpenConnectionAsync();
        await connection.ExecuteAsync(Sql);
    }
}
