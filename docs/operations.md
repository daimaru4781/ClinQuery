# 運用・開発メモ

[README に戻る](../README.md)

## 管理者がパスワードを忘れたとき

ほかに管理者がいれば、その人が「利用者の管理」画面で仮パスワードを再設定できます。運用では、管理者を2人以上にしておくことをおすすめします。

管理者が1人だけでログインできないときは、サーバー上で次のコマンドを実行します。

```bash
docker compose exec api dotnet ClinQuery.Api.dll reset-password admin
```

仮パスワードを表示し、ロックの解除と、その人のログイン中の Cookie の無効化も行います。実行したことは監査ログに「(サーバーのコマンド)」として記録されます。サーバーに入ってコマンドを打てる人だけが使えるので、画面からの「パスワードを忘れた」機能よりも安全です。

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
