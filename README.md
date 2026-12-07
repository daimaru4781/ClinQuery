# ClinQuery

臨床データ抽出・集計ツールです。電子カルテの開発・運用で受けてきた「条件を指定して患者を抽出してほしい」という依頼を、画面から行えるようにすることを目指しています。

> **データについて**
> 使うのは [Synthea](https://github.com/synthetichealth/synthea) で生成した**架空の患者データ**だけです。実在の患者データや、実在する医療機関・ベンダーのデータベース構造は使っていません。
> また、架空データであっても氏名・住所・SSN などの直接識別子はデータベースに取り込まない方針にしています。

## 現在の範囲（段階1〜3）

| 段階 | 内容 | 状態 |
|---|---|---|
| 1 | Synthea で架空データを生成し、PostgreSQL に取り込む | ✅ |
| 2 | 条件を固定した患者検索 API（性別・年齢・病名、ページ送り、並べ替え） | ✅ |
| 3 | React の一覧画面を作り、API とつなぐ | ✅ |
| 4 | 条件ビルダー（AND / OR、検査値・処方の条件） | これから |
| 5 | 集計グラフ、CSV 出力 | これから |
| 6 | ログイン、権限、監査ログ、匿名化 | これから |
| 7 | 仕上げ（README、デプロイ） | これから |

## 構成

```
clinquery/
├── compose.yaml          … 全体を起動する Docker Compose
├── .env.example          … 設定の見本
├── db/init/              … テーブル定義（PostgreSQL の初回起動時に実行）
├── synthea/              … Synthea を動かすイメージ
├── etl/                  … Synthea の CSV を取り込む Python スクリプト
├── api/ClinQuery.Api/    … ASP.NET Core（.NET 10）+ Dapper の Web API
└── web/                  … React + TypeScript + Vite の画面
```

| 部分 | 使っている技術 |
|---|---|
| 画面 | React 19、TypeScript、Vite、TanStack Query、TanStack Table |
| API | ASP.NET Core Minimal API（.NET 10）、Dapper、Npgsql |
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

ブラウザで http://localhost:5173 を開くと検索画面が表示されます。

止めるときは `docker compose down`、データベースも消してやり直すときは `docker compose down -v` です。

> Linux では、Synthea が作った `data/` 内のファイルが root の持ち物になります。消すときは `sudo rm -rf data` を使ってください。

## API

| メソッド | パス | 内容 |
|---|---|---|
| GET | `/api/health` | 動作確認 |
| GET | `/api/patients` | 患者の検索（下記） |
| GET | `/api/conditions?limit=50` | 患者数の多い病名の一覧 |
| GET | `/openapi/v1.json` | API 定義（開発環境のみ） |

`/api/patients` のパラメータ：

| 名前 | 例 | 説明 |
|---|---|---|
| `gender` | `F` | `M` または `F` |
| `minAge` / `maxAge` | `40` / `75` | 年齢の範囲（死亡者は死亡時の年齢） |
| `conditionCode` | `44054006` | 病名コード（SNOMED CT） |
| `page` / `pageSize` | `1` / `20` | ページ番号と1ページの件数（最大100） |
| `sortBy` | `age` | `age`、`birthDate`、`conditionCount`、`lastEncounterAt` のどれか |
| `sortDir` | `desc` | `asc` または `desc` |

```bash
curl "http://localhost:8080/api/patients?gender=F&minAge=40&conditionCode=44054006&sortBy=age&sortDir=desc"
```

## 設計で気をつけていること

- **画面から SQL を受け取らない**：検索条件はすべてパラメータで渡し、並べ替えの列も決められた一覧からしか選べないようにしています（`PatientRepository.cs`）。
- **直接識別子を持たない**：取り込みの段階で氏名・住所などを捨てています（`etl/load_synthea.py`）。
- **取り込みは1トランザクション**：途中で失敗しても、前のデータが残ります。

```
