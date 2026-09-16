# Project.md（プロジェクト固有ルール）

このデザインプロジェクト固有の前提を書く（ユーザー所有・ワークスペース更新で上書きされない）。Claude Code は毎回これを読んで従う。`ClaudeCodeForDesigner/` の汎用ルールはここには書かない（プロジェクト固有のことだけ）。

## 接続先 DB / データソース

- `SampleSQLite`（SQLite / `Local/Data/sqlite_sample_v2.db`）: AppUser（ログインユーザー）だけ。`AllowCliSqlAccess: true`
- `Pleasanter`（PostgreSQL / Azure `plesanter_test`）: **Pleasanter 本体が使っている DB をそのまま参照・更新する**（検証用・使い捨て。本番ではない）。`AllowCliSqlAccess: true`。
  Pleasanter のテーブル構造は変更しない（VIEW も作らない）。読むのはクエリモジュール、書くのはリポジトリモジュール（SQL 実行フィールド）経由のみ

## デプロイ先 / 動作確認

- `local`（FileSystem / `Local/Designs`）: 開発用。`AllowCliDeploy: true`
- CLB: `dotnet run --project Source/LowCodeApp.Server --launch-profile https`（https://localhost:7137）。Pleasanter SSO が有効なので、Pleasanter（http://localhost:59803、`Local/run-pleasanter.ps1`）を先に起動してブラウザでログインしておく。
  自動テストで SSO を使わないときは環境変数 `PleasanterSso__Enabled=false` で起動して admin/admin

## 命名規約

- （テーブル / 列 / モジュール / フィールドの命名ルール。`ClaudeCodeForDesigner/Docs/DatabaseGuidelines.md` の標準と違う点があれば明記）

## 業務ルール

- 設備管理マップは Pleasanter の「設備台帳」「点検履歴」サイトのデータをそのまま使う。列対応・内部項目（Ver / 履歴 / Updator / Items / Links）の扱いは `docs/pleasanter-integration.md`
- Pleasanter 本体のソース・CLB ホストの C# は触らない。ローコード設定（JSON / SQL / スクリプト）だけで対応する
- 画面モジュールに SQL を書かない。参照はクエリモジュール、更新はリポジトリモジュール（`PleasanterEquipmentRepository` / `PleasanterInspectionRepository`）経由

## 既存資産

- `Modules/Invoice/`（請求書 AI 取込一式。`docs/pleasanter-integration.md`「請求書 AI 取込」。サンプル請求書は `docs/samples/`）
- `Modules/Pleasanter/`（設備管理マップ一式）、`Enums/`（EquipmentStatus / InspectionResult / Inspectors / Factory）、`Resources/factory_map.png`（工場レイアウト。両工場を 1 枚に並べた 1000×560px）

## 作業中に得た知見（追記していく）

- Pleasanter 本体の URL はデモ環境の固定値 `http://localhost:59803`（`InvoiceIntake.mod.cs` / `PleasanterInvoice.mod.cs` の「Pleasanter で開く」リンク）。環境を変えたらここを直す
- AI OCR（AITextAnalyzerField のファイル取込）は Azure Document Intelligence を設定していないので、ホスト側 `AI/OpenAIVisionOcr.cs` が Azure OpenAI の vision で文字起こしして Extras の項目抽出に渡している（`AISettings.DocumentAnalysisEndPoint` を設定すればそちらが使われる）

- Pleasanter は日時列をサーバーのローカル時刻（JST）の壁時計値で保存し、`UpdatedTime` / `CreatedTime` だけ DB 時刻（Azure = UTC）。CLB の日時フィールドは `SaveAsUtc=false`、更新日時は SQL で JST 変換
- Pleasanter の API 経由の作成は `Links` テーブルを書かない（画面の「リンク」表示は `Links` を見る）。サンプル投入後に補完した
- MarkerList の `OnClickMarker` は実行時に `(string id)` で呼ばれる（designcheck の引数なし判定は誤検知。`SuppressedDesignChecks` で抑止済み）
- `new` で作るダイアログモジュールの SelectField は enum 候補が出ないことがあるので `Candidates` 直書きにしている
