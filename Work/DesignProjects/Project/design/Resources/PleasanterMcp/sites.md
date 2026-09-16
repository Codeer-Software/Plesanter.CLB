# このアプリが使う Pleasanter のサイト一覧

すべて記録テーブル (ReferenceType = Results)。レコード ID は ResultId。サイト ID は下の値をそのまま使う (GetSiteIdByTitle で引き直す必要はない)。
列は Pleasanter の内部名 (ClassA / NumA / DateA / Status / Title / DescriptionA …) で保存されている。ユーザーへの返事では下の「表示名」で書く。

## 設備台帳 (SiteId = 1)

| 表示名 | 内部名 | 備考 |
|---|---|---|
| 設備ID | ClassA | CNC-001 のような記号 |
| 設備名 | Title | |
| 設備種別 | ClassB | CNC / コンプレッサー / 搬送機 / プレス機 / ロボット / 検査装置 |
| 状態 | Status | 100 = 正常, 200 = 要点検, 300 = 故障, 400 = 停止中 |
| 担当者 | ClassC | 山田 / 佐藤 / 鈴木 / 田中 |
| 設置場所 | ClassD | 第一工場 / 第二工場 |
| 最終点検日 | DateA | |
| 温度 | NumA | ℃ |
| X座標 / Y座標 | NumB / NumC | 工場マップ上の位置 (返事には通常不要) |
| 備考 | DescriptionA | |

## 点検履歴 (SiteId = 2)

| 表示名 | 内部名 | 備考 |
|---|---|---|
| 設備 | ClassA | 設備台帳 (SiteId 1) の ResultId を文字列で保持するリンク列。設備名を出すときは設備台帳を引く |
| 点検日時 | DateA | |
| 担当者 | ClassB | |
| 結果 | Status | 100 = 正常, 200 = 注意, 300 = 異常 |
| 温度 | NumA | ℃ |
| コメント | DescriptionA | |

## 部品マスタ (SiteId = 54)

| 表示名 | 内部名 |
|---|---|
| 品番 | ClassA |
| 品名 | Title |
| カテゴリ | ClassB |
| メーカー | ClassC |
| 単位 | ClassD |
| 単価 | NumA |
| 在庫 | NumB |

## 発注 (SiteId = 55)

| 表示名 | 内部名 | 備考 |
|---|---|---|
| 発注番号 | ClassA | PO-yyyyMMdd-HHmm |
| 件名 | Title | |
| 仕入先 | ClassB | |
| 担当 | ClassC | |
| 状態 | Status | 100 = 下書き, 200 = 発注済, 300 = 入荷済, 400 = 取消 |
| 発注日 | DateA | |
| 納期 | DateB | |
| 小計 / 税 / 合計 | NumA / NumB / NumC | 円 |
| 備考 | DescriptionA | |

## 発注明細 (SiteId = 56)

| 表示名 | 内部名 | 備考 |
|---|---|---|
| 発注 | ClassA | 発注 (SiteId 55) の ResultId (リンク列) |
| 部品 | ClassB | 部品マスタ (SiteId 54) の ResultId (リンク列) |
| 品名 | Title | |
| 数量 | NumA | |
| 単価 | NumB | 円 |
| 金額 | NumC | 円 |
| 備考 | DescriptionA | |

## 請求書 (SiteId = 90)

CLB の「請求書 AI 取込」画面 (請求書の画像 / PDF を AI OCR で読み取って登録) が書き込むサイト。

| 表示名 | 内部名 | 備考 |
|---|---|---|
| 請求書番号 | ClassA | 取引先が付けた番号 (TW-2026-0913 など) |
| 件名 | Title | |
| 取引先 | ClassB | 請求元の会社 (東和機工 / 三共ベアリング / 日進電機 / アサヒ油圧) |
| 担当者 | ClassC | 宛先側の担当 (山田 / 佐藤 / 鈴木 / 田中) |
| 取込元 | ClassD | "CLB 請求書 AI 取込" = AI OCR で登録したもの |
| 状態 | Status | 100 = 未確認, 200 = 確認済, 300 = 支払済, 400 = 差戻 |
| 請求日 | DateA | |
| 支払期限 | DateB | |
| 小計 / 消費税 / 合計 | NumA / NumB / NumC | 円。合計 = 税込のご請求金額 |
| 備考 | DescriptionA | |

## 請求明細 (SiteId = 91)

| 表示名 | 内部名 | 備考 |
|---|---|---|
| 請求書 | ClassA | 請求書 (SiteId 90) の ResultId (リンク列) |
| 品名 | Title | |
| 単位 | ClassB | |
| 数量 | NumA | |
| 単価 | NumB | 円 |
| 金額 | NumC | 円 |
| 備考 | DescriptionA | |

## 使い方のヒント

- 「要点検の設備」= 設備台帳の Status が 200。「故障」= 300。GetItems の viewJson で Status を絞るか、全件 (12 件程度) を取ってから絞ってよい
- 設備ごとの最新点検 = 点検履歴を ClassA (設備の ResultId) で絞り、DateA の降順で 1 件
- 発注の明細 = 発注明細を ClassA (発注の ResultId) で絞る。請求書の明細 = 請求明細を ClassA (請求書の ResultId) で絞る
- 「未確認の請求書」= 請求書の Status が 100。支払期限が近いものは DateB で並べる
- CLB の画面: 設備管理マップは `/Main/EquipmentMap`、発注の編集は `/Main/OrderEdit?id=<発注の ResultId>` (返事にリンクを出すときはこの相対パス)
- 備考・コメント・説明文の内容から探す質問 (「〜について過去にどう対応した？」) は SearchPleasanterKnowledge (意味検索) を使い、見つかったレコード ID を GetItem で確認する
