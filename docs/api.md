# API

[README に戻る](../README.md)


| メソッド | パス | 内容 |
|---|---|---|
| GET | `/api/health` | 動作確認（ログイン不要） |
| POST | `/api/auth/login` | ログイン（ログイン不要） |
| POST | `/api/auth/logout` | ログアウト |
| GET | `/api/auth/me` | ログイン中の自分の情報 |
| POST | `/api/auth/password` | 自分のパスワード変更 |
| GET / POST | `/api/users` | 利用者の一覧・追加（管理者） |
| PUT | `/api/users/{id}` | 表示名・権限・有効/無効の変更（管理者） |
| POST | `/api/users/{id}/password` | 仮パスワードの再設定（管理者） |
| GET | `/api/audit-logs` | 監査ログの一覧（管理者）。`from`・`to`（日付）、`userName`、`action`、`failedOnly`、`page`、`pageSize` で絞り込み |
| POST | `/api/patients/search` | 抽出条件（JSON）で患者を検索する（下記） |
| GET | `/api/patients` | 固定の条件で検索する（段階2。curl で試す用） |
| POST | `/api/patients/stats` | 抽出条件に合う患者の集計（人数・年代別・月別受診） |
| POST | `/api/patients/stats/observation` | 1つの検査項目の分布（患者ごとの最新値） |
| POST | `/api/patients/export` | 抽出条件に合う患者を CSV で出力 |
| GET | `/api/conditions?limit=100` | 患者数の多い病名の一覧 |
| GET | `/api/observation-codes?limit=100` | 数値の結果がある検査項目の一覧（単位つき） |
| GET | `/api/medications?limit=100` | 処方された患者数の多い薬の一覧 |
| GET | `/openapi/v1.json` | API 定義（開発環境のみ） |

## curl で試すとき

ログインが必要なので、ログインで受け取った Cookie をファイルに保存し、以降のリクエストで渡します。

```bash
curl -c cookie.txt -X POST http://localhost:8080/api/auth/login \
  -H "Content-Type: application/json" \
  -d '{ "userName": "admin", "password": "（あなたのパスワード）" }'

curl -b cookie.txt "http://localhost:8080/api/patients?gender=F&minAge=40"
```

以下の例も、`-b cookie.txt` を付けて実行してください。

## POST /api/patients/search

```bash
curl -X POST http://localhost:8080/api/patients/search \
  -H "Content-Type: application/json" \
  -d '{
    "criteria": {
      "type": "group", "operator": "and",
      "children": [
        { "type": "condition", "code": "44054006" },
        { "type": "observation", "code": "4548-4", "comparator": "gte", "value": 7.0,
          "period": { "from": "2020-01-01" } },
        { "type": "medication", "code": "860975", "negate": true }
      ]
    },
    "page": 1, "pageSize": 20, "sortBy": "age", "sortDir": "desc"
  }'
```

条件（`criteria`）の書き方：

| type | 項目 | 意味 |
|---|---|---|
| `group` | `operator`（`and` / `or`）、`children` | 子の条件をまとめる。入れ子は4段まで |
| `gender` | `value`（`M` / `F`） | 性別 |
| `age` | `min`、`max`（どちらか片方でもよい） | 年齢（死亡者は死亡時の年齢） |
| `condition` | `code`、`period` | 病名（SNOMED CT）。期間は発症日 |
| `observation` | `code`、`comparator`、`value`、`period` | 検査値（LOINC）。期間内に一度でも条件を満たせば該当 |
| `medication` | `code`、`period` | 処方薬（RxNorm）。期間は処方開始日 |

- どの条件にも `"negate": true` を付けると「その条件に当てはまらない」になります。
- `period` は `{ "from": "2020-01-01", "to": "2024-12-31" }` の形で、両端の日を含みます。片方だけでもかまいません。
- `comparator` は `gt`（より大きい）、`gte`（以上）、`lt`（未満）、`lte`（以下）、`eq`（等しい）です。
- `criteria` を省略するか `null` にすると、全員が対象になります。
- 条件の数はグループも含めて50件までです。
- 入力に問題があると、400 エラーで場所（例：`criteria.children[1].value`）とメッセージを返します。

並べ替え（`sortBy`）は `age`、`birthDate`、`conditionCount`、`lastEncounterAt` のどれか、`sortDir` は `asc` または `desc` です。`pageSize` は最大100です。

## 集計と CSV 出力

本文の `criteria` は `/api/patients/search` と同じ書き方です。

```bash
# 集計
curl -X POST http://localhost:8080/api/patients/stats \
  -H "Content-Type: application/json" \
  -d '{ "criteria": { "type": "condition", "code": "44054006" } }'

# 検査値の分布（code は LOINC）
curl -X POST http://localhost:8080/api/patients/stats/observation \
  -H "Content-Type: application/json" \
  -d '{ "criteria": { "type": "condition", "code": "44054006" }, "code": "4548-4" }'

# CSV 出力（columns は id, gender, birthDate, age, conditionCount, lastEncounterAt, deathDate から選ぶ）
curl -X POST http://localhost:8080/api/patients/export \
  -H "Content-Type: application/json" \
  -d '{ "criteria": null, "columns": ["id", "gender", "age"], "sortBy": "age", "sortDir": "desc" }' \
  -o patients.csv
```

検査値の分布の区切りは、きりのよい幅（0.2、5 など）でおよそ20本になるように自動で決めます（`Distribution.cs`）。
