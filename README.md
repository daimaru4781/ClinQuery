# ClinQuery

臨床データ抽出・集計ツールです。電子カルテの開発・運用で受けてきた「条件を指定して患者を抽出してほしい」という依頼を、画面から行えるようにすることを目指しています。

> **データについて**
> 使うのは [Synthea](https://github.com/synthetichealth/synthea) で生成した**架空の患者データ**だけです。実在の患者データや、実在する医療機関・ベンダーのデータベース構造は使っていません。
> また、架空データであっても氏名・住所・SSN などの直接識別子はデータベースに取り込まない方針にしています。

## 現在の範囲（段階1〜5）

| 段階 | 内容 | 状態 |
|---|---|---|
| 1 | Synthea で架空データを生成し、PostgreSQL に取り込む | ✅ |
| 2 | 条件を固定した患者検索 API（性別・年齢・病名、ページ送り、並べ替え） | ✅ |
| 3 | React の一覧画面を作り、API とつなぐ | ✅ |
| 4 | 条件ビルダー（AND / OR の入れ子、除外条件、検査値・処方・期間の条件） | ✅ |
| 5 | 集計グラフ（年代別・月別受診・検査値の分布）、CSV 出力 | ✅ |
| 6 | ログイン、権限、監査ログ、匿名化 | これから |
| 7 | 仕上げ（README、デプロイ） | これから |

## 条件ビルダーでできること

- 条件の種類：**病名**（発症日の期間）、**検査値**（以上・未満などの比較と検査日の期間）、**処方薬**（処方開始日の期間）、**性別**、**年齢**
- 条件を**すべて満たす（AND）／いずれかを満たす（OR）**でまとめ、グループを入れ子にできる（4段まで）
- 条件ごと・グループごとに**除外**（その条件に当てはまらない患者）を指定できる
- 入力に問題があると、その場所を示して抽出ボタンを押せなくする（サーバー側でも同じ確認をする）
- 「サンプル条件を読み込む」で、次の条件をすぐ試せる
  - 2型糖尿病で、2020年以降に HbA1c が 7.0% 以上になったことがあり、メトホルミンが処方されていない患者

## 集計グラフと CSV 出力

抽出結果の「集計グラフ」タブで、抽出した患者について次を表示します。

- **該当人数・男女別の人数と割合・年齢の中央値**
- **年代別の人数**：10歳ごと（90歳以上はまとめる）、女性・男性を並べた棒グラフ
- **月別の受診患者数**：データ中の最新の受診月までの36か月。マウスを乗せると受診回数も表示
- **検査値の分布**：検査項目を選ぶと、患者それぞれの最新値のヒストグラムと中央値・最小・最大を表示

どのグラフにも「表で見る」があり、同じ数字を表で確認できます。

「CSV で出力」では、項目を選んで今の抽出結果をダウンロードできます。

- 並び順は一覧と同じです。
- 文字コードは BOM 付きの UTF-8 なので、Excel でそのまま開いても文字化けしません。
- `=` などで始まる値は、Excel で数式として実行されないよう先頭に `'` を付けます（CSV インジェクション対策）。
- 一度に出力できるのは10万人までです。

## 構成

```
clinquery/
├── compose.yaml              … 全体を起動する Docker Compose
├── .env.example              … 設定の見本
├── db/init/                  … テーブル定義（PostgreSQL の初回起動時に実行）
├── synthea/                  … Synthea を動かすイメージ
├── etl/                      … Synthea の CSV を取り込む Python スクリプト
├── api/
│   ├── ClinQuery.Api/        … ASP.NET Core（.NET 10）+ Dapper の Web API
│   └── ClinQuery.Api.Tests/  … xUnit のテスト（条件 → SQL の変換と入力チェック）
└── web/                      … React + TypeScript + Vite の画面
```

| 部分 | 使っている技術 |
|---|---|
| 画面 | React 19、TypeScript、Vite、TanStack Query、TanStack Table、Recharts |
| API | ASP.NET Core Minimal API（.NET 10）、Dapper、Npgsql |
| テスト | xUnit |
| DB | PostgreSQL 17 |
| データ準備 | Synthea、Python 3.13、psycopg 3 |

## 動かし方

必要なのは Docker（Docker Desktop など）だけです。

```bash
# 0. 設定ファイルを用意（中身を変えなければ既定値で動く）
cp .env.example .env

# 1. 架空の患者データを生成する（200人で1〜2分。./data/synthea/csv に出力される）
docker compose --profile tools run --rm synthea

# 2. データベースに取り込む（DB も自動で起動する。何度実行しても入れ直しになるだけ）
docker compose --profile tools run --rm etl

# 3. API と画面を起動する
docker compose up -d --build
```

ブラウザで http://localhost:5173 を開くと抽出画面が表示されます。

止めるときは `docker compose down`、データベースも消してやり直すときは `docker compose down -v` です。

> Linux では、Synthea が作った `data/` 内のファイルが root の持ち物になります。消すときは `sudo rm -rf data` を使ってください。

## テスト

条件の木を SQL に変換する処理（`CriteriaSqlBuilder`）、入力チェック（`CriteriaValidator`）、画面から届く JSON の読み込み、ヒストグラムと中央値（`Distribution`）、CSV の作成とエスケープ（`PatientCsv`）をテストしています。

```bash
# .NET 10 SDK がある場合
cd api/ClinQuery.Api.Tests
dotnet test

# SDK がない場合（Docker で実行）
docker run --rm -v "$PWD/api:/src" -w /src/ClinQuery.Api.Tests mcr.microsoft.com/dotnet/sdk:10.0 dotnet test
```

## API

| メソッド | パス | 内容 |
|---|---|---|
| GET | `/api/health` | 動作確認 |
| POST | `/api/patients/search` | 抽出条件（JSON）で患者を検索する（下記） |
| GET | `/api/patients` | 固定の条件で検索する（段階2。curl で試す用） |
| POST | `/api/patients/stats` | 抽出条件に合う患者の集計（人数・年代別・月別受診） |
| POST | `/api/patients/stats/observation` | 1つの検査項目の分布（患者ごとの最新値） |
| POST | `/api/patients/export` | 抽出条件に合う患者を CSV で出力 |
| GET | `/api/conditions?limit=100` | 患者数の多い病名の一覧 |
| GET | `/api/observation-codes?limit=100` | 数値の結果がある検査項目の一覧（単位つき） |
| GET | `/api/medications?limit=100` | 処方された患者数の多い薬の一覧 |
| GET | `/openapi/v1.json` | API 定義（開発環境のみ） |

### POST /api/patients/search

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

### 集計と CSV 出力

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

## 設計で気をつけていること

- **画面から SQL を受け取らない**：条件は JSON の木で受け取り、サーバー側でパラメータ化した SQL に組み立てます。画面から来た値（コード・数値・日付）はすべてパラメータで渡し、SQL に直接書くのは固定の断片だけです。比較演算子や並べ替えの列も、決められた一覧から選ぶようにしています（`CriteriaSqlBuilder.cs`、`PatientRepository.cs`）。
- **CSV に出せる列を固定する**：出力できる列はサーバー側の一覧（`PatientCsv.cs`）にあるものだけで、それ以外の列名は 400 エラーにします。
- **重すぎる条件を受け付けない**：入れ子の深さと条件の数に上限を設けています（`CriteriaValidator.cs`）。
- **直接識別子を持たない**：取り込みの段階で氏名・住所などを捨てています（`etl/load_synthea.py`）。
- **取り込みは1トランザクション**：途中で失敗しても、前のデータが残ります。

## Docker を使わずに開発するとき

DB だけ Docker で動かし、API と画面は手元で動かすこともできます。

```bash
docker compose up -d db

# API（.NET 10 SDK が必要）
cd api/ClinQuery.Api
dotnet run                    # http://localhost:8080

# 画面（Node.js 22 が必要）
cd web
npm install
npm run dev                   # http://localhost:5173

# 取り込み（Python 3.11 以上が必要）
cd etl
pip install -r requirements.txt
DATABASE_URL=postgresql://clinquery:clinquery@localhost:5432/clinquery \
  python load_synthea.py --csv-dir ../data/synthea/csv
```
