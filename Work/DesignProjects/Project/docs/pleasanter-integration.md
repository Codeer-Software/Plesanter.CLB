# Pleasanter × Codeer.LowCode.Blazor 連携デモ「設備管理マップ」

Pleasanter（v1.5.8.0 / Azure PostgreSQL `plesanter_test`）の「設備台帳」「点検履歴」を、CLB が **同じ DB を直接参照・更新**して
工場レイアウト上の設備マップとして見せるデモ。データは複製しない。Pleasanter 本体・CLB ホスト（C#）はどちらも無改造で、
CLB 側は **ローコードの設定（JSON / SQL / スクリプト）だけ**で作っている。既存 SSO（プリザンター認証で CLB に入る仕組み）は変更していない。

## Pleasanter 側（API で作成。本体は無改造）

| 項目 | 値 |
|---|---|
| サイト「設備台帳」 | SiteId **1**（記録テーブル = `Results`） |
| サイト「点検履歴」 | SiteId **2**（記録テーブル = `Results`。列「設備」は設備台帳へのリンク列 `[[1]]`） |
| 作成方法 | `POST /api/items/0/createsite` + `POST /api/items/{siteId}/create`（`Local/pleasanter-api-key.txt` の API キー。Administrator の `Users.ApiKey` / `AllowApi` を検証 DB で直接設定） |
| サンプル | 設備 12 件（ResultId 3〜14）、点検 36 件（設備ごと 3 件）+ CLB から登録したもの |

### 列対応

設備台帳（SiteId 1）

| 項目 | Pleasanter 列 | 備考 |
|---|---|---|
| 設備ID | `ClassA` | CNC-001 等 |
| 設備名 | `Title` | |
| 設備種別 | `ClassB` | 選択肢: CNC / コンプレッサー / 搬送機 / プレス機 / ロボット / 検査装置 |
| 状態 | `Status` | 100 正常 / 200 要点検 / 300 故障 / 400 停止中（900 以上は Pleasanter で「完了」扱いになるため使わない） |
| 担当者 | `ClassC` | 選択肢: 山田 / 佐藤 / 鈴木 / 田中（検証 DB のユーザーが Administrator だけなのでユーザー列は使わない） |
| 設置場所（工場） | `ClassD` | 第一工場 / 第二工場 |
| 最終点検日 | `DateA` | |
| 温度 | `NumA` | |
| X座標 / Y座標 | `NumB` / `NumC` | 背景画像 `Resources/factory_map.png`（1000×560px）上のピクセル座標 |
| 備考 | `DescriptionA` | |

点検履歴（SiteId 2）

| 項目 | Pleasanter 列 |
|---|---|
| 設備 | `ClassA`（設備台帳の ResultId を文字列で保持。リンク列） |
| 点検日時 | `DateA` |
| 担当者 | `ClassB` |
| 結果 | `Status`（100 正常 / 200 注意 / 300 異常） |
| 温度 | `NumA` |
| コメント | `DescriptionA` |

## 発注デモ（ヘッダ＋明細。`design/Modules/Order/`、Pleasanter サイトは `docs/pleasanter_order_setup.py` で作成）

Pleasanter 側: 「部品マスタ」(品番=ClassA / 品名=Title / カテゴリ=ClassB / メーカー=ClassC / 単位=ClassD / 単価=NumA / 在庫=NumB)、
「発注」(発注番号=ClassA / 件名=Title / 仕入先=ClassB / 担当=ClassC / 状態=Status 100 下書き・200 発注済・300 入荷済・400 取消 / 発注日=DateA / 納期=DateB / 小計=NumA / 税=NumB / 合計=NumC / 備考=DescriptionA)、
「発注明細」(発注=ClassA リンク / 部品=ClassB リンク / 品名=Title / 数量=NumA / 単価=NumB / 金額=NumC / 備考=DescriptionA)。

```
画面      OrderList               発注一覧 (状態フィルタ / 行クリックで OrderEdit?id=<ResultId> へ / 新規発注)
画面      OrderEdit               発注入力。ヘッダ + 明細グリッド (行モジュール OrderLineRow) + 小計/税/合計の即時計算 + Excel/PDF 帳票ボタン。DbTable 無し
行        OrderLineRow            明細 1 行 (DbTable 無し)。部品 (PleasanterPart をマスタ参照する SelectField) を選ぶと単価・単位・在庫を自動セット
参照      PleasanterPart / PleasanterOrder / PleasanterOrderLine   クエリモジュール (Results を SELECT)
更新      PleasanterOrderRepository   SaveOrderHeader (発注の追加 or 更新。Ver / Results_history / Items を本体同様に処理) + SaveOrderLines (明細を JSON 配列に同期: 追加 / 更新 / 削除、Links は発注と部品の 2 本) を 1 Submit = 1 トランザクションで実行
帳票      Resources/Reports/PurchaseOrder.xlsx   Excel.Report.PDF 記法 ($Field.Value / #LoopRow($Items.Rows, x, 1))。PDF は Local/Font の NotoSansJP.ttf / NotoSansJP#b.ttf を使う
```

- 明細の削除は物理削除（Results / Items / Links）。Pleasanter のごみ箱 (Results_deleted) には入れない（デモ簡略化）。明細の更新は Ver を上げない
- 新規保存後は発注番号 (ClassA) から ResultId を引き直して更新モードに切り替える（発注番号は `PO-yyyyMMdd-HHmm`）

## CLB 側（`design/Modules/Pleasanter/`）

```
画面      EquipmentMap            設備管理マップ（フィルタ + 状態別件数 / MarkerList / 設備情報 / 点検履歴 Grid）。SQL は持たない
ダイアログ InspectionEntry         点検登録の入力
画面      BulkInspection          点検一括入力（工場 / 点検日時 / 点検者 → 対象設備が行モジュール BulkInspectionRow で並び、結果 / 温度 / コメントをグリッド入力 → 1 回の登録で点検履歴に全件追加。異常の設備は状態を「要点検」に）。DbTable 無し（メモリ上の行）
行        BulkInspectionRow       上の 1 行分（DbTable 無し）。前回点検日 / 前回温度 / 現在の状態を表示専用で並べ、結果の既定は「正常」、温度の既定は前回値。停止中の設備は既定で対象外
参照      PleasanterEquipment      クエリモジュール。Results(設備台帳) を SELECT。状態→マーカー色もここで算出
参照      PleasanterInspection     クエリモジュール。Results(点検履歴) を SELECT
更新      PleasanterEquipmentRepository   SQL 実行フィールド UpdateEquipment（状態 / 温度 / 備考）
更新      PleasanterInspectionRepository  SQL 実行フィールド InsertInspection（点検追加）+ UpdateEquipmentLastInspection（設備の最終点検日 / 温度）
```

- 画面スクリプトは `new PleasanterEquipmentRepository()` に値を入れて `Submit()` するだけ（Standalone の SQL 実行フィールドが 1 トランザクションで実行される）。
- サイトは SiteId を直書きせず `Sites.Title`（設備台帳 / 点検履歴）で引く。サイト名を変えたら SQL の定数を直す。
- 日時: Pleasanter はサーバーのローカル時刻（JST）の壁時計値をそのまま `DateA` に保存するので、CLB の日時フィールドは `SaveAsUtc=false`。
  `UpdatedTime` / `CreatedTime` だけは DB の `CURRENT_TIMESTAMP`（Azure = UTC）なので SQL で JST に変換して表示する。

### 直接 DB 更新で処理している Pleasanter 内部項目（本体 `ResultModel.Update / Create` と同じ扱い）

| 項目 | 更新（UpdateEquipment 等） | 追加（InsertInspection） |
|---|---|---|
| `Results.Ver` / `Results_history` | 更新者が変わる、または更新日（JST）が変わるとき、更新前の行を `Results_history` に退避して Ver+1（AutoVerUpType=Default 相当） | Ver=1 |
| `Updator` / `Creator` | CLB の現在ユーザー（SSO が作る AppUser のログインID）を `Users.LoginId` で引いた Pleasanter UserId。見つからなければ Administrator(1) | 同左（Manager / Owner も本人） |
| `UpdatedTime` / `CreatedTime` | `CURRENT_TIMESTAMP`（Pleasanter と同じ DB 時刻） | DB 既定値 |
| `Items` | `Title` / `FullText` / `SearchIndexCreatedTime` / `Updator` / `UpdatedTime` | `Items` に行を追加して `ReferenceId` を採番し `Results.ResultId` に使う。`FullText` も同時に書く |
| `Links` | （対象外） | Destination=設備, Source=点検 の行を追加（Pleasanter の「リンク」表示が参照する） |
| 削除 | デモ対象外（CLB からは削除しない） | |

## 動作確認の手順（デモシナリオ）

1. Pleasanter を起動: `pwsh Work/Local/run-pleasanter.ps1`（http://localhost:59803）。設備台帳（SiteId 1）を開く
2. CLB を起動: `dotnet run --project Source/LowCodeApp.Server --launch-profile https`（https://localhost:7137）。Pleasanter にログイン済みのブラウザで開くと SSO でそのまま設備管理マップ
3. マーカーをクリック → 設備情報と点検履歴
4. 状態を変えて［更新］→ Pleasanter の設備台帳を再表示すると反映（更新者・更新日時・Ver も更新）
5. Pleasanter 側で設備を変更 → CLB を再読込すると反映
6. ［+ 点検登録］→ Pleasanter の点検履歴にも追加（設備台帳のレコードの「リンク」にも出る）

## 再セットアップ

- サイトとサンプルデータの作り直し: `docs/pleasanter_setup.py`（Pleasanter API を叩くだけ。既存サイトがあると同名で二重に作るので先に消す）。作り直したら `Links` の補完 SQL も再実行する（API 経由の作成は `Links` を書かないため）
- 接続文字列: `Source/LowCodeApp.Server/appsettings.Development.json` と `design/designer.settings.Development.json` の `Pleasanter`（どちらも gitignore）

## AI アシスタント（Pleasanter の MCP サーバーを AIChatField から使う。2026-09-12）

サイドバー「AI アシスタント」（`design/Modules/Pleasanter/PleasanterAssistant.mod.json`）。AIChatField（Agent = `PleasanterMcp`、DocumentFolder = `PleasanterMcp`）だけのページ。
ユーザーの発言をホストの Agent が受け、LLM（Azure OpenAI）が **Pleasanter の MCP サーバー**（`/mcp`、Streamable HTTP、X-API-Key 認証）のツール
（GetItems / GetItem / CreateViewJson / AddItem / UpdateItem / DeleteItem / GetSite / GetSiteIdByTitle / GetUsers / ビュー系 / SendEmail 等）を呼んで答える。DB 直読みではなく Pleasanter の公式 API 経由なので、権限・履歴・通知は Pleasanter 本体の流儀のまま。

| 場所 | 内容 |
|---|---|
| Pleasanter 側 | `Implem.Pleasanter/App_Data/Parameters/McpServer.json` の `Enabled: true`（本体コードは無改造。パラメータ変更のみ。`ReadOnlyMode: true` にすると取得系ツールだけになる）。呼び出しは `McpLogs`（管理画面「MCP ログ」）に記録される。認証は Administrator の API キー（`Local/pleasanter-api-key.txt` と同じもの） |
| CLB ホスト（C#・最小） | `Source/LowCodeApp.Server/AI/PleasanterMcpAgent.cs`（IAIChatAgent。ModelContextProtocol の HttpClientTransport で接続し、ツールを Microsoft.Extensions.AI の FunctionInvokingChatClient に渡す）、`AI/PleasanterMcpSettings.cs`、`AI/AIChatAgentTable.cs` に `"PleasanterMcp"` を 1 行、`Services/SystemConfig.cs` / `Program.cs` に設定の読み込み。NuGet `ModelContextProtocol` を追加 |
| 設定 | `appsettings.Development.json`（gitignore）の `AISettings`（Azure OpenAI の `OpenAIEndPoint` / `OpenAIKey` / `ChatModel`）と `PleasanterMcp`（`Url` = `http://localhost:59803/mcp`、`ApiKey`）。`appsettings.json` には Url だけ |
| 補足文書 | `design/Resources/PleasanterMcp/sites.md` — サイト ID・列の表示名と内部名・状態コード・使い方のヒント。system プロンプトに入る。サイトや列を増やしたらここを更新する |

LLM が `GetItems` の viewJson を自分で組み立てる（CreateViewJson の引数の形のまま渡す）と Pleasanter が `Invalid json data` を返す。プロンプトの指示だけでは防げなかったので、Agent 側（`NormalizeViewJsonAsync`）でその形を検出して自動的に `CreateViewJson` を呼び、正しい View 文字列に置き換えてから GetItems を実行している。

会話履歴は ConversationId ごとにサーバーのメモリ（ユーザーの発言と最終の返事だけ）。追加・更新・削除はユーザーが明示的に頼んだときだけ行うよう system プロンプトで指示している（強制ではないので、本番で読み取り専用にしたいときは Pleasanter 側の `ReadOnlyMode` か、権限を絞ったユーザーの API キーを使う）。

### RAG（Pleasanter の AI連携 → Azure OpenAI Vector Store → CLB の意味検索ツール。2026-09-12 追加）

Pleasanter 1.5.8 の「AI連携（AiConnect）」は、レコードの作成・更新・削除のたびにレコードを Markdown（サイト設定の Format）にして外部ナレッジ（Dify / OpenAI Vector Store / ローカル Markdown）へ**送る**機能で、検索・回答の口は無い。
このデモでは OpenAI プロバイダで **Azure OpenAI の Vector Store** に同期し、CLB の Agent に検索ツールを 1 つ足して「MCP（構造化データ）＋ RAG（文章の意味検索）」の両方を使う。

| 場所 | 内容 |
|---|---|
| Pleasanter パラメータ | `App_Data/Parameters/AiConnect.json`: `Rag.Enabled: true` / `DeleteEnabled: true` / `OutputFilePath: Work/Local/PleasanterRag`（Markdown の書き出し先。必須）/ `ProviderEndpoints.OpenAi: https://<resource>.openai.azure.com/openai/v1`（Azure の v1 互換 API。API キーは Bearer で通る）。本体コード無改造 |
| Pleasanter サイト設定 | 5 サイトそれぞれの `SiteSettings.AiProviders[0]`（Id 1、ProviderType `OpenAi`、Format は業務列を並べた Markdown、ConnectionSetting は `{Endpoint, VectorStoreId, ApiKey}`）。管理画面（サイト設定 > AI連携）が Administrator の TOTP 無しでは触れないため、`docs/pleasanter_rag_setup.py sql` で SQL を生成して `sql` CLI で投入した。**Pleasanter が出力する値には列の単位（℃ 等）が付くので Format に単位を書かない** |
| 初期同期 | AI連携は「変更があったレコード」だけ送るため、既存 79 件は `docs/pleasanter_rag_setup.py seed` で Pleasanter と同じファイル名（`pleasanter-<テナント>-<サイト>-<連携ID>-result-<ID>.md`）・同じ書式で Vector Store に投入した（レコードは触らない）。以後は Pleasanter が同名ファイルを置き換える（更新→約 2 秒で新ファイルが追加されるのを確認済み。旧版は次回同期時に削除） |
| Vector Store | `<VectorStoreId>`（`appsettings.Development.json` の `PleasanterMcp.VectorStoreId` / スクリプトは環境変数 `AZURE_OPENAI_VECTOR_STORE_ID`）。Azure では `vector_stores/{id}/search` が無い（404）ので、CLB 側は **Responses API の file_search**（`include: file_search_call.results`）で抜粋を取る |
| CLB | `PleasanterMcpAgent.SearchPleasanterKnowledge` ツール（`appsettings` の **`PleasanterMcp.UseRag: true`** かつ `VectorStoreId` があるときだけ付く。`appsettings.json` の既定は false、`appsettings.Development.json` で true にしてある。false にすると MCP だけの構成に戻る）。ページの例文ラベルは MCP 用と RAG 用の 2 行。system プロンプトで「文章から探す質問は意味検索、条件・集計は GetItems、根拠レコードの URL を添える」と指示 |

使い分けの例: 「要点検の設備は」→ MCP の GetItems。「モーター異音について過去にどう対応した？」→ 意味検索で設備台帳・点検履歴・発注・明細を横断し、根拠 URL 付きで回答（確認済み）。


## 請求書 AI 取込（AI OCR → 確認 → Pleasanter に登録。2026-09-15）

サイドバー「請求書 AI 取込」（`design/Modules/Invoice/`）。取引先から届いた請求書の**画像 (PNG / JPG) か PDF** をアップロードすると AI が読み取ってヘッダと明細を画面に入れ、
確認・修正して［Pleasanter に登録］すると Pleasanter の 2 サイト「請求書」「請求明細」に 1 トランザクションで書き込む（Pleasanter だけなら 1 件ずつ手入力になる作業）。
登録直後に「Pleasanter で開く」（新しいタブでレコード画面）が出る。登録済みの一覧は画面に持たない（Pleasanter 側で見る）。

Pleasanter 側: 「請求書」(SiteId **90**。請求書番号=ClassA / 件名=Title / 取引先=ClassB (東和機工 / 三共ベアリング / 日進電機 / アサヒ油圧) / 担当者=ClassC / 取込元=ClassD / 状態=Status 100 未確認・200 確認済・300 支払済・400 差戻 / 請求日=DateA / 支払期限=DateB / 小計=NumA / 消費税=NumB / 合計=NumC / 備考=DescriptionA)、
「請求明細」(SiteId **91**。請求書=ClassA リンク / 品名=Title / 単位=ClassB / 数量=NumA / 単価=NumB / 金額=NumC / 備考=DescriptionA)。`docs/pleasanter_invoice_setup.py` で作成（レコードは投入しない）。

```
画面      InvoiceIntake            AITextAnalyzerField (Analyzer) + ヘッダ項目 + 明細グリッド (行モジュール InvoiceLineRow) + [Pleasanter に登録] + 登録済み一覧。DbTable 無し
行        InvoiceLineRow           明細 1 行 (品名・摘要 / 数量 / 単位 / 単価 / 金額 / 備考)。DbTable 無し
参照      PleasanterInvoice        クエリモジュール (請求書サイトの Results を SELECT)。登録後に請求書番号から ResultId を引き直すのに使う
更新      PleasanterInvoiceRepository   InsertInvoice (Items 採番 → Results。Ver=1 / Creator・Updator = CLB の現在ユーザー) + InsertInvoiceLines (明細 JSON → Items / Results / Links)。常に新規追加
サンプル  docs/samples/invoice_*.png|jpg|pdf   7 通 (4 社・2 レイアウト。docs/samples/make_samples.js で HTML から生成。Playwright は tools/node_modules を使う: cd tools && NODE_PATH=$PWD/node_modules node ../docs/samples/make_samples.js)
```

### AI 取込の仕組みと精度のチューニング

- AITextAnalyzerField（Extras）は「ファイル → 文字起こし → モジュール定義（フィールドの DisplayName・型・候補）に合わせた項目抽出」の 2 段。抽出は Azure OpenAI（`AISettings.ChatModel`）
- **文字起こしは Azure Document Intelligence（`AISettings.DocumentAnalysisEndPoint`）が標準**だが、この環境では未設定なので、ホスト側 `Source/LowCodeApp.Server/AI/OpenAIVisionOcr.cs` が **Azure OpenAI の vision（Responses API の input_image / input_file）**で Markdown に書き起こし、Extras の `AITextAnalyzeService.TextToDataAsync` に渡している（`Controllers/AITextAnalyzeController.cs` で呼び分け。Document Intelligence を設定すればそちらが使われる）。追加の Azure リソースは不要。実測 6〜8 秒
- `Analyzer.Remarks` が AI への補足指示（請求元と宛先の区別、担当者の取り方、日付の形式、明細の行の取り方）。精度を直すときはまずここ
- SelectField（取引先 / 担当者）は **`EnumName` ではなく `Candidates` 直書き**（候補マッチングは Candidates を見る。enum だと空になる）。「株式会社 東和機工」のように候補と表記が違って空になったときは、原文を入れる隠しフィールド `SupplierRaw` から法人格・空白を除いて候補に寄せる（`Analyzer_DataImportCompleted`）
- 明細の金額合計と小計が合わないときは Toaster で知らせる（値は AI が読んだものを残す）。明細を手で直すと金額・小計・税・合計を再計算

### ハマった点

- Extras.Server 0.11.0 が引く `Azure.AI.OpenAI 2.1.0` と、`Microsoft.Extensions.AI.OpenAI 10.10.0` が引く `OpenAI 2.13.0` の組み合わせで、項目抽出の `CompleteChatAsync` が `MissingMethodException (ChatCompletionOptions.get_SerializedAdditionalRawData)` になる。Server の csproj で `Azure.AI.OpenAI` を `2.9.0-beta.1`（OpenAI 2.9 以降向け）に上げて解消
- PostgreSQL の `jsonb_to_recordset(...) WITH ORDINALITY AS x(列定義..., ordinality)` は構文エラー（列定義リストと ordinality 名は同時に書けない）。使わないので外した
- AITextAnalyzeController は例外を「AI analysis failed. Retrying may succeed.」に丸めるので、原因はサーバーログ（`Local/clb-server.log` の `AI analysis (file) failed`）で見る
