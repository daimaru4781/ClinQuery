# ClinQuery

<!-- TODO: <ユーザー名> と <リポジトリ名> を自分のものに置き換える（GitHub Actions を動かすと緑のバッジになる） -->
[![CI](https://github.com/<ユーザー名>/<リポジトリ名>/actions/workflows/ci.yml/badge.svg)](https://github.com/<ユーザー名>/<リポジトリ名>/actions/workflows/ci.yml)

**臨床データ抽出・集計ツール。** 病名・検査値・処方などの条件を画面で組み立てて患者を抽出し、集計グラフで確認し、匿名化した CSV として出力できます。権限管理と監査ログを備え、医療データを扱う業務を想定して作っています。

> **データについて**：[Synthea](https://github.com/synthetichealth/synthea) で生成した**架空の患者データ**だけを使っています。実在の患者データや、実在する医療機関・ベンダーのデータベース構造は使っていません。

## スクリーンショット

<!--
TODO: 画面を撮影して docs/images/ に保存し、下のコメントを外す。
おすすめの4枚（サンプル条件を読み込んだ状態だと伝わりやすい）：
  1. condition-builder.png … 条件ビルダー（AND / OR のグループと【除外】を含む条件）
  2. stats.png             … 集計グラフ（年代別・月別・検査値の分布）
  3. export.png            … CSV 出力の匿名化の設定
  4. audit-log.png         … 監査ログ（抽出条件が文章で表示されているところ）
-->
<!--
| 条件ビルダー | 集計グラフ |
|---|---|
| ![条件ビルダー](docs/images/condition-builder.png) | ![集計グラフ](docs/images/stats.png) |
| **CSV 出力（匿名化）** | **監査ログ** |
| ![CSV 出力](docs/images/export.png) | ![監査ログ](docs/images/audit-log.png) |
-->

## 作った背景

<!--
TODO: 自分の言葉で書き直す（採用担当者が一番読む部分）。下は書き出しの例。
-->

電子カルテシステムの開発・運用の仕事で、医療機関から「〇〇病で、検査値が△△以上の患者を、この期間で出してほしい」といったデータ抽出の依頼を受け、SQL を書いて対応してきました。

このツールは、その作業を「依頼者が画面で条件を組み立てれば抽出できる」形にしたものです。実務で気をつけてきた、個人単位のデータに触れられる人を絞ること、誰がいつ何を抽出したかを残すこと、院外に渡すデータを匿名化すること、を機能として組み込んでいます。

## 主な機能

| 機能 | 内容 |
|---|---|
| **条件ビルダー** | 病名・検査値（以上・未満など）・処方薬・性別・年齢を、期間付きで指定。AND / OR のグループを4段まで入れ子にでき、条件ごとに「除外」も指定できる |
| **患者一覧** | 該当人数と一覧。サーバー側での並べ替えとページ送り |
| **集計グラフ** | 年代別の人数（男女別）、月別の受診患者数、検査値の分布（患者ごとの最新値のヒストグラム）。どのグラフも表で確認できる |
| **CSV 出力と匿名化** | 患者ID を連番または提供先ごとの仮ID（HMAC-SHA256）に置き換え、日付・年齢を粗くし、同じ属性の人が少ない行を除く（k-匿名性） |
| **ログインと権限** | 閲覧者（集計のみ）・抽出担当（一覧・CSV も）・管理者（利用者管理・監査ログも）の3つの役割 |
| **監査ログ** | 誰が・いつ・どんな条件で・何人分のデータに触れたかを記録。変更・削除は DB のトリガーで禁止 |

詳しくは [機能の詳しい説明](docs/features.md) を見てください。

## 技術スタック

| 部分 | 技術 | 選んだ理由 |
|---|---|---|
| 画面 | React 19、TypeScript、Vite、TanStack Query、TanStack Table、Recharts | <!-- TODO: 例）型のある言語に慣れていたので TypeScript を選んだ、など --> |
| API | ASP.NET Core Minimal API（.NET 10）、Dapper、Npgsql | <!-- TODO: 例）業務で使ってきた C# を活かし、SQL を自分で書いて最適化できる Dapper を選んだ --> |
| DB | PostgreSQL 17 | <!-- TODO --> |
| データ準備 | Synthea、Python 3.13、psycopg 3 | <!-- TODO: 例）架空でも本物らしい医療データが作れる Synthea を使った --> |
| テスト・CI | xUnit、GitHub Actions | |
| 実行環境 | Docker Compose | コマンド3つで、誰の環境でも同じように動かせるようにするため |

## 構成

```mermaid
flowchart LR
    subgraph browser["ブラウザ"]
        web["React の画面"]
    end
    subgraph server["Docker Compose"]
        api["ASP.NET Core API<br/>認証・権限<br/>SQL の組み立て・匿名化"]
        subgraph db["PostgreSQL"]
            clinical[("患者・受診・病名<br/>検査・処方")]
            users[("利用者")]
            audit[("監査ログ<br/>追記のみ")]
        end
        subgraph tools["データ準備（--profile tools）"]
            synthea["Synthea<br/>架空の患者データ"]
            etl["Python<br/>取り込み"]
        end
    end
    web -- "JSON（Cookie 認証）" --> api
    api -- "パラメータ化した SQL" --> clinical
    api --> users
    api -- "先に記録してから<br/>データを返す" --> audit
    synthea -- CSV --> etl --> clinical
```

画面で作った抽出条件は JSON の木として API に送り、API がパラメータ化した SQL に組み立てます。画面から SQL を受け取ることはありません。

## 設計で工夫した点

**安全な SQL の組み立て**
- 条件の値（コード・数値・日付）はすべてパラメータで渡し、SQL に直接書くのは固定の断片だけにしています。比較演算子や並べ替えの列も、決められた一覧からしか選べません（`CriteriaSqlBuilder.cs`）。
- 入れ子の深さと条件の数に上限を設け、重すぎる SQL を作らせないようにしています（`CriteriaValidator.cs`）。

**個人情報への配慮**
- 取り込みの段階で、氏名・住所などの直接識別子を捨てています（`etl/load_synthea.py`）。
- 仮ID は、鍵なしのハッシュ（SHA-1 など）ではなく、提供先ごとの鍵による HMAC-SHA256 で作ります。鍵なしのハッシュは、患者ID のように取りうる値が少ないと、総当たりで元に戻せてしまうためです（`Anonymizer.cs`）。
- k-匿名性の除外を実装してみると、生年月日を年月まで粗くしても、性別・年齢と組み合わせるとほぼ全員が1人ずつ違う組み合わせになることが分かりました。そのため、おすすめの設定では生年月日を出さず、年齢の区分で代わりにしています。

**権限と監査**
- 権限チェックはすべて API 側で行い、画面での出し分けは使いやすさのためだけにしています（`Auth/`）。
- 権限の変更・無効化・パスワード変更をすると、その人のログインはすぐに使えなくなります。
- 監査ログは「記録できなければデータを返さない」順番にし、DB のトリガーで変更・削除を禁止しています（`Audit/`）。
- 管理者がパスワードを忘れたときのために、サーバー上でだけ実行できるリセットコマンドを用意しています。

**品質**
- 条件から SQL への変換、入力チェック、匿名化、CSV のエスケープ（CSV インジェクション対策を含む）などを xUnit でテストしています。
- GitHub Actions で、push のたびにテスト・lint・ビルドに加えて、依存パッケージの脆弱性も確認しています。

## 動かし方

必要なのは Docker（Docker Desktop など）だけです。

```bash
# 0. 設定ファイルを用意（中身を変えなければ既定値で動く）
cp .env.example .env

# 1. 架空の患者データを生成する（200人で1〜2分）
docker compose --profile tools run --rm synthea

# 2. データベースに取り込む
docker compose --profile tools run --rm etl

# 3. API と画面を起動する
docker compose up -d --build

# 最初の管理者（admin）の仮パスワードを確認する
docker compose logs api | grep 仮パスワード
```

http://localhost:5173 を開き、`admin` と仮パスワードでログインします（最初にパスワードの変更を求められます）。右上の「サンプル条件を読み込む」を押すと、すぐに抽出を試せます。

- 仮ID での CSV 出力を使うには、`.env` に `ANONYMIZATION_SECRET` の設定が必要です（[機能の詳しい説明](docs/features.md#csv-出力時の匿名化)）。
- 止めるときは `docker compose down`、データベースも消してやり直すときは `docker compose down -v` です。

## テスト

```bash
# .NET 10 SDK がある場合
cd api/ClinQuery.Api.Tests && dotnet test

# SDK がない場合（Docker で実行）
docker run --rm -v "$PWD/api:/src" -w /src/ClinQuery.Api.Tests mcr.microsoft.com/dotnet/sdk:10.0 dotnet test
```

## フォルダ構成

```
clinquery/
├── compose.yaml              … 全体を起動する Docker Compose
├── .env.example              … 設定の見本
├── .github/workflows/        … GitHub Actions（CI）
├── db/init/                  … 診療データのテーブル定義
├── synthea/                  … Synthea を動かすイメージ
├── etl/                      … Synthea の CSV を取り込む Python スクリプト
├── api/
│   ├── ClinQuery.Api/        … Web API（Auth/：認証と権限、Audit/：監査ログ、Data/：SQL と匿名化）
│   └── ClinQuery.Api.Tests/  … xUnit のテスト
├── web/                      … React の画面
└── docs/                     … 機能の詳しい説明・API・運用メモ
```

## ドキュメント

- [機能の詳しい説明](docs/features.md)：条件ビルダー、集計、匿名化、ログインと権限、監査ログ
- [API](docs/api.md)：エンドポイントの一覧と curl での試し方
- [運用・開発メモ](docs/operations.md)：管理者がパスワードを忘れたとき、Docker を使わない開発

## 開発の進め方

小さく動くものを作ってから、段階的に機能を足していきました。

| 段階 | 内容 |
|---|---|
| 1 | Synthea で架空データを生成し、PostgreSQL に取り込む |
| 2 | 条件を固定した患者検索 API |
| 3 | React の一覧画面と API の接続 |
| 4 | 条件ビルダー（AND / OR の入れ子、除外、検査値・処方・期間の条件） |
| 5 | 集計グラフと CSV 出力 |
| 6 | ログインと権限、監査ログ、CSV の匿名化 |
| 7 | README・CI の整備 |

## 今後の課題

<!-- TODO: 取り組む予定のものを残し、優先順位を付ける -->
- **条件テンプレート**：よく使う抽出条件を保存して再利用する（最初の画面設計にあったが未実装）
- **病名などの日本語表示**：Synthea の病名・検査・薬は英語なので、日本語の表示名への対応表を作る
- **集計値の CSV 出力と少数セルの秘匿**：集計表を出力するときに、人数の少ない値を伏せる
- **画面の自動テスト**：Playwright による E2E テスト
- **本番を想定した構成**：HTTPS、DB の権限の分離、監査ログの外部への保存

## ライセンス

<!-- TODO: ライセンスを決めて LICENSE ファイルを置く（ポートフォリオなら MIT が一般的） -->

Synthea は Apache License 2.0 で公開されています。
