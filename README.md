# ClinQuery

臨床データ抽出・集計ツールです。電子カルテの開発・運用で受けてきた「条件を指定して患者を抽出してほしい」という依頼を、画面から行えるようにすることを目指しています。

> **データについて**
> 使うのは [Synthea](https://github.com/synthetichealth/synthea) で生成した**架空の患者データ**だけです。実在の患者データや、実在する医療機関・ベンダーのデータベース構造は使っていません。
> また、架空データであっても氏名・住所・SSN などの直接識別子はデータベースに取り込まない方針にしています。

## 現在の範囲（段階1〜6-3）

| 段階 | 内容 | 状態 |
|---|---|---|
| 1 | Synthea で架空データを生成し、PostgreSQL に取り込む | ✅ |
| 2 | 条件を固定した患者検索 API（性別・年齢・病名、ページ送り、並べ替え） | ✅ |
| 3 | React の一覧画面を作り、API とつなぐ | ✅ |
| 4 | 条件ビルダー（AND / OR の入れ子、除外条件、検査値・処方・期間の条件） | ✅ |
| 5 | 集計グラフ（年代別・月別受診・検査値の分布）、CSV 出力 | ✅ |
| 6-1 | ログインと権限（閲覧者・抽出担当・管理者）、利用者の管理 | ✅ |
| 6-2 | 監査ログ（誰が・いつ・どんな条件で抽出したか）、緊急用のパスワードリセット | ✅ |
| 6-3 | CSV 出力時の匿名化（仮ID・連番・日付と年齢を粗くする・少人数の除外） | ✅ |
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

## CSV 出力時の匿名化

「CSV で出力」で、院外に渡すデータを匿名化できます。「院外に渡すときのおすすめにする」を押すと、下の表の「おすすめ」の設定になります。

| 項目 | 選べる設定 | おすすめ |
|---|---|---|
| 患者ID | そのまま ／ 連番（P000001〜）／ 仮ID（提供先ごと） | 連番 |
| 日付（生年月日・死亡日・最終受診日） | 日まで ／ 年月まで ／ 年まで | 年月まで |
| 年齢 | そのまま ／ 5歳刻み ／ 10歳刻み（区分にするときは 90歳以上を「90+」にまとめる） | 5歳刻み |
| 少人数の除外 | 同じ属性の人が k 人未満の行を出さない（k = 2〜100） | 5人未満を除外 |
| 生年月日 | 出力するかどうか | 出さない（年齢の区分で代わりにする） |

- **連番**：行を並べ替えてから番号を振るので、番号から元の並び（年齢順など）は分かりません。出力のたびに番号が変わるので、1回きりの提供に向いています。
- **仮ID**：秘密の鍵と提供先の名前から、提供先ごとの鍵を作り、HMAC-SHA256 で ID を置き換えます。
  - 同じ提供先には、同じ人がいつも同じ仮ID になります（続けて提供しても突き合わせられる）。
  - 提供先が違えば別の仮ID になるので、別々に渡したデータを外部で突き合わせられません。
  - 出力は仮ID の順に並べます。
  - 鍵なしのハッシュ（SHA-1 など）は、患者ID のように取りうる値が少ないと、すべての ID をハッシュして照らし合わせることで元に戻せてしまうため使っていません。
- **少人数の除外（k-匿名性）**：性別・生年月日・年齢・死亡日のうち、出力する項目の組み合わせが同じ人が k 人未満なら、その人の行を出しません。除いた人数は画面に表示し、監査ログにも記録します。全員が除かれる場合は、空のファイルではなく理由を表示します。
- **監査ログ**：匿名化の設定（提供先の名前を含む）と、除いた人数を記録します。鍵そのものは記録しません。

仮ID を使うには、`.env` の `ANONYMIZATION_SECRET` に32文字以上のランダムな文字列を設定してください。

```bash
openssl rand -base64 48   # 出てきた文字列を .env の ANONYMIZATION_SECRET= の後ろに貼る
docker compose up -d      # API に設定を読み込ませる
```

この鍵を知られると、仮ID から元の ID を推測されます。Git に入れたり、人に渡したりしないでください。また、鍵を変えると同じ人でも以前とは違う仮ID になります。

> 考え方は、国立情報学研究所「匿名加工情報の適正な加工の方法に関する報告書」（2017）を参考にしています。ただし、加工したデータが法令上の「匿名加工情報」や「仮名加工情報」の基準を満たすかは、データ全体と使い方によって判断が必要です。

## ログインと権限

画面と API を使うにはログインが必要です。利用者には3つの役割があり、個人単位のデータ（患者一覧・CSV）に触れられる人を絞っています。

| 役割 | 集計グラフ | 患者一覧・CSV 出力 | 利用者の管理 |
|---|:-:|:-:|:-:|
| 閲覧者（viewer） | ○ | | |
| 抽出担当（extractor） | ○ | ○ | |
| 管理者（admin） | ○ | ○ | ○（監査ログの閲覧も） |

- **最初の管理者**：利用者が1人もいないとき（初回起動時）に、API が `admin` を作ります。パスワードは `.env` の `INITIAL_ADMIN_PASSWORD` で決められます。空にしておくとランダムな仮パスワードを作り、API のログに1回だけ出します（`docker compose logs api | grep 仮パスワード`）。
- **仮パスワード**：最初の管理者と、管理者が追加・再設定した利用者は、最初のログインでパスワードの変更を求められます。変更するまでは、API もほかの操作を受け付けません。
- **パスワード**：12文字以上で、ユーザー名を含めないこと。ASP.NET Core Identity のハッシュ方式（PBKDF2）で保存します。
- **ロック**：5回続けて間違えると、15分間ログインできません。管理者がパスワードを再設定すると解除されます。
- **ログインの期限**：操作しないまま30分たつか、ブラウザを閉じるとログアウトします。
- **すぐに反映**：権限の変更・無効化・パスワード変更をすると、その人がログイン中の Cookie はすぐに使えなくなります（リクエストのたびに DB で確認しています）。
- **自分は変えられない**：管理者は、自分自身の権限の変更や無効化はできません（管理者がいなくなるのを防ぐため）。

## 監査ログ

誰が・いつ・どんな条件で・何人分のデータに触れたかを記録します。管理者は「監査ログ」画面で、期間・利用者・操作・失敗だけ、で絞り込んで確認できます。抽出条件は「病名『…』かつ 検査『…』が 7 以上」のような文章で表示し、「記録をそのまま見る」で保存した JSON も確認できます。

記録する操作：

| 操作 | 記録する内容 |
|---|---|
| ログイン | 成功・失敗（失敗の理由と、入力されたユーザー名。パスワードは記録しない） |
| ログアウト・パスワード変更 | 誰が行ったか |
| 患者一覧の表示 | 抽出条件・ページ・該当人数（ページをめくるたびに記録） |
| CSV 出力 | 抽出条件・出力した項目・人数 |
| 集計・検査値分布の表示 | 抽出条件・人数・検査項目 |
| 利用者の追加・変更・パスワード再設定 | 対象者と、変更前・変更後の値 |
| 監査ログの閲覧 | 絞り込み条件（監査ログを見たことも記録する） |

- **記録できなければデータを渡さない**：記録を先に書き、失敗したら操作もエラーにします。
- **追記のみ**：DB のトリガーで、監査ログの変更・削除・全消去を禁止しています。ただし、これはアプリの不具合や操作ミスへの備えです。DB の管理者権限があれば外せるので、本番では DB の権限を分ける、ログを別の場所にも送る、といった対策と組み合わせます。
- **日付は日本時間で区切る**：期間の絞り込みは `App:TimeZone`（既定は Asia/Tokyo）の暦日で行います。

## 管理者がパスワードを忘れたとき

ほかに管理者がいれば、その人が「利用者の管理」画面で仮パスワードを再設定できます。運用では、管理者を2人以上にしておくことをおすすめします。

管理者が1人だけでログインできないときは、サーバー上で次のコマンドを実行します。

```bash
docker compose exec api dotnet ClinQuery.Api.dll reset-password admin
```

仮パスワードを表示し、ロックの解除と、その人のログイン中の Cookie の無効化も行います。実行したことは監査ログに「(サーバーのコマンド)」として記録されます。サーバーに入ってコマンドを打てる人だけが使えるので、画面からの「パスワードを忘れた」機能よりも安全です。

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

ブラウザで http://localhost:5173 を開くとログイン画面が表示されます。初回は、次のコマンドで最初の管理者の仮パスワードを確認してログインしてください（`.env` の `INITIAL_ADMIN_PASSWORD` で決めた場合は、そのパスワードです）。

```bash
docker compose logs api | grep 仮パスワード
```

止めるときは `docker compose down`、データベースも消してやり直すときは `docker compose down -v` です。

> Linux では、Synthea が作った `data/` 内のファイルが root の持ち物になります。消すときは `sudo rm -rf data` を使ってください。

## テスト

条件の木を SQL に変換する処理（`CriteriaSqlBuilder`）、入力チェック（`CriteriaValidator`）、画面から届く JSON の読み込み、ヒストグラムと中央値（`Distribution`）、CSV の作成とエスケープ（`PatientCsv`）、ユーザー名・パスワード・ロックの決まり（`AccountRules`）、役割ごとにできること（`Roles`）、監査ログへの抽出条件の保存形式と絞り込み条件の確認（`AuditLog`、`AuditLogFilter`）、管理用コマンドの判定（`AdminCommands`）、匿名化（`Anonymizer`：日付と年齢の区分、少人数の除外、連番の並べ替え、提供先ごとの仮ID）をテストしています。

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

### curl で試すとき

ログインが必要なので、ログインで受け取った Cookie をファイルに保存し、以降のリクエストで渡します。

```bash
curl -c cookie.txt -X POST http://localhost:8080/api/auth/login \
  -H "Content-Type: application/json" \
  -d '{ "userName": "admin", "password": "（あなたのパスワード）" }'

curl -b cookie.txt "http://localhost:8080/api/patients?gender=F&minAge=40"
```

以下の例も、`-b cookie.txt` を付けて実行してください。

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

- **匿名化は鍵付きハッシュ**：仮ID は提供先ごとの鍵による HMAC-SHA256 で作り、別の提供先のデータと突き合わせられないようにしています（`Data/Anonymizer.cs`）。
- **監査ログは記録が先**：記録できなければデータを渡さず、記録の変更・削除は DB のトリガーで禁止しています（`Audit/AuditLog.cs`、`Audit/AuditSchema.cs`）。
- **権限は API で守る**：画面での出し分けは使いやすさのためで、実際の権限チェックはすべて API 側で行っています（`Auth/Roles.cs`、`Auth/AuthSetup.cs`）。
- **Cookie の設定**：HttpOnly（JavaScript から読めない）、SameSite=Strict（ほかのサイトからのリクエストには付かない。CSRF 対策）。HTTPS で配信すれば Secure も付きます。
- **ログイン失敗の理由を教えない**：ユーザー名が違うのかパスワードが違うのかは区別せず、存在するユーザー名を探られないようにしています。
- **依存パッケージの脆弱性を確認する**：NuGet の監査警告を確認し、修正版に更新しています。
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
