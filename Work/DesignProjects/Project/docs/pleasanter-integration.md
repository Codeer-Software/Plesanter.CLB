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
