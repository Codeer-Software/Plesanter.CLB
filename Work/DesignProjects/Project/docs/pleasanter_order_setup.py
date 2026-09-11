# -*- coding: utf-8 -*-
"""Pleasanter にデモ用サイト「部品マスタ」「発注」「発注明細」を API で作成し、サンプルデータを投入する。
   Pleasanter 本体は無改造。API キーは Local/pleasanter-api-key.txt から読む。
   (設備台帳 / 点検履歴は docs/pleasanter_setup.py)"""
import json, io, urllib.request, datetime as dt
BASE = 'http://localhost:59803/api'
KEY = io.open(r'C:\GitHub\Plesanter.CLB\Work\Local\pleasanter-api-key.txt', encoding='utf-8').read().strip()

def post(path, body):
    body = dict(body); body['ApiVersion'] = 1.1; body['ApiKey'] = KEY
    req = urllib.request.Request(BASE + path, data=json.dumps(body, ensure_ascii=False).encode('utf-8'),
                                 headers={'Content-Type': 'application/json'}, method='POST')
    with urllib.request.urlopen(req) as r:
        res = json.loads(r.read().decode('utf-8'))
    if res.get('StatusCode') != 200:
        raise SystemExit('API error %s: %s' % (path, json.dumps(res, ensure_ascii=False)))
    return res

PEOPLE = "山田\n佐藤\n鈴木\n田中"
SUPPLIERS = "東和機工\n三共ベアリング\n日進電機\nアサヒ油圧"
CATEGORIES = "ベアリング\nベルト\nフィルタ\nセンサ\nモーター\n油脂\n電装"
STATUS_ORDER = ("100,下書き,下,,background-color:#6c757d;color:#fff\n"
                "200,発注済,発,,background-color:#0d6efd;color:#fff\n"
                "300,入荷済,入,,background-color:#28a745;color:#fff\n"
                "400,取消,取,,background-color:#dc3545;color:#fff")

def site_settings(columns, grid, filters, editor, title_cols=("Title",)):
    return {"Columns": columns, "GridColumns": grid, "FilterColumns": filters,
            "EditorColumnHash": {"General": editor}, "TitleColumns": list(title_cols), "GridPageSize": 50}

# 1) 部品マスタ
part_ss = site_settings(
    columns=[
        {"ColumnName": "Title", "LabelText": "品名"},
        {"ColumnName": "ClassA", "LabelText": "品番"},
        {"ColumnName": "ClassB", "LabelText": "カテゴリ", "ChoicesText": CATEGORIES},
        {"ColumnName": "ClassC", "LabelText": "メーカー"},
        {"ColumnName": "ClassD", "LabelText": "単位"},
        {"ColumnName": "NumA", "LabelText": "単価", "DecimalPlaces": 0, "Unit": "円"},
        {"ColumnName": "NumB", "LabelText": "在庫数", "DecimalPlaces": 0},
        {"ColumnName": "DescriptionA", "LabelText": "備考"},
    ],
    grid=["ClassA", "Title", "ClassB", "ClassC", "NumA", "NumB", "Updator", "UpdatedTime"],
    filters=["ClassB", "ClassC"],
    editor=["ClassA", "Title", "ClassB", "ClassC", "ClassD", "NumA", "NumB", "DescriptionA"])
r = post('/items/0/createsite', {"Title": "部品マスタ", "ReferenceType": "Results", "SiteSettings": part_ss})
PART_SITE = r['Id']; print('部品マスタ SiteId =', PART_SITE)

# 2) 発注 (ヘッダ)
order_ss = site_settings(
    columns=[
        {"ColumnName": "Title", "LabelText": "件名"},
        {"ColumnName": "ClassA", "LabelText": "発注番号"},
        {"ColumnName": "ClassB", "LabelText": "仕入先", "ChoicesText": SUPPLIERS},
        {"ColumnName": "ClassC", "LabelText": "担当者", "ChoicesText": PEOPLE},
        {"ColumnName": "Status", "LabelText": "状態", "ChoicesText": STATUS_ORDER},
        {"ColumnName": "DateA", "LabelText": "発注日", "EditorFormat": "Ymd", "GridFormat": "Ymd"},
        {"ColumnName": "DateB", "LabelText": "納期", "EditorFormat": "Ymd", "GridFormat": "Ymd"},
        {"ColumnName": "NumA", "LabelText": "小計", "DecimalPlaces": 0, "Unit": "円"},
        {"ColumnName": "NumB", "LabelText": "消費税", "DecimalPlaces": 0, "Unit": "円"},
        {"ColumnName": "NumC", "LabelText": "合計", "DecimalPlaces": 0, "Unit": "円"},
        {"ColumnName": "DescriptionA", "LabelText": "備考"},
    ],
    grid=["ClassA", "Title", "ClassB", "ClassC", "Status", "DateA", "DateB", "NumC", "Updator", "UpdatedTime"],
    filters=["ClassB", "ClassC", "Status"],
    editor=["ClassA", "Title", "ClassB", "ClassC", "Status", "DateA", "DateB", "NumA", "NumB", "NumC", "DescriptionA"])
r = post('/items/0/createsite', {"Title": "発注", "ReferenceType": "Results", "SiteSettings": order_ss})
ORDER_SITE = r['Id']; print('発注 SiteId =', ORDER_SITE)

# 3) 発注明細 (発注・部品はリンク列)
line_ss = site_settings(
    columns=[
        {"ColumnName": "Title", "LabelText": "品名"},
        {"ColumnName": "ClassA", "LabelText": "発注", "ChoicesText": "[[%d]]" % ORDER_SITE},
        {"ColumnName": "ClassB", "LabelText": "部品", "ChoicesText": "[[%d]]" % PART_SITE},
        {"ColumnName": "NumA", "LabelText": "数量", "DecimalPlaces": 0},
        {"ColumnName": "NumB", "LabelText": "単価", "DecimalPlaces": 0, "Unit": "円"},
        {"ColumnName": "NumC", "LabelText": "金額", "DecimalPlaces": 0, "Unit": "円"},
        {"ColumnName": "DescriptionA", "LabelText": "備考"},
    ],
    grid=["ClassA", "ClassB", "Title", "NumA", "NumB", "NumC", "Updator", "UpdatedTime"],
    filters=["ClassA", "ClassB"],
    editor=["ClassA", "ClassB", "Title", "NumA", "NumB", "NumC", "DescriptionA"])
r = post('/items/0/createsite', {"Title": "発注明細", "ReferenceType": "Results", "SiteSettings": line_ss})
LINE_SITE = r['Id']; print('発注明細 SiteId =', LINE_SITE)

# 4) 部品サンプル (品番, 品名, カテゴリ, メーカー, 単位, 単価, 在庫)
PARTS = [
    ("BRG-6204", "深溝玉軸受 6204ZZ",        "ベアリング", "三共ベアリング", "個", 1200,  40),
    ("BRG-6305", "深溝玉軸受 6305ZZ",        "ベアリング", "三共ベアリング", "個", 1850,  24),
    ("BLT-A45",  "Vベルト A-45",             "ベルト",     "東和機工",       "本", 980,   30),
    ("BLT-B60",  "Vベルト B-60",             "ベルト",     "東和機工",       "本", 1450,  12),
    ("FLT-AIR1", "エアフィルタ エレメント 1型", "フィルタ",  "アサヒ油圧",     "個", 3200,  8),
    ("FLT-OIL2", "オイルフィルタ 2型",        "フィルタ",   "アサヒ油圧",     "個", 2600,  15),
    ("SNS-PX10", "近接センサ PX-10",          "センサ",     "日進電機",       "個", 4800,  6),
    ("SNS-TH20", "温度センサ TH-20",          "センサ",     "日進電機",       "個", 6500,  4),
    ("MTR-0.4K", "三相モーター 0.4kW",        "モーター",   "日進電機",       "台", 28000, 2),
    ("MTR-1.5K", "三相モーター 1.5kW",        "モーター",   "日進電機",       "台", 52000, 1),
    ("GRS-LT2",  "リチウムグリース 400g",     "油脂",       "アサヒ油圧",     "本", 850,   36),
    ("ELC-RLY24","リレー 24V",                "電装",       "日進電機",       "個", 1600,  20),
]
part_ids = {}
for code, name, cat, maker, unit, price, stock in PARTS:
    r = post('/items/%d/create' % PART_SITE, {
        "Title": name,
        "ClassHash": {"ClassA": code, "ClassB": cat, "ClassC": maker, "ClassD": unit},
        "NumHash": {"NumA": price, "NumB": stock}})
    part_ids[code] = r['Id']
print('部品', len(part_ids), '件')

# 5) 発注サンプル (発注番号, 件名, 仕入先, 担当, 状態, 発注日, 納期, 備考, 明細[(品番, 数量)])
ORDERS = [
    ("PO-2026-0001", "CNC-002 主軸ベアリング交換部品", "三共ベアリング", "山田", 300, "2026/08/20", "2026/08/27", "交換完了", [("BRG-6204", 4), ("BRG-6305", 2), ("GRS-LT2", 2)]),
    ("PO-2026-0002", "搬送機02 モーター交換",         "日進電機",       "鈴木", 200, "2026/09/01", "2026/09/12", "異音対応。至急", [("MTR-1.5K", 1), ("ELC-RLY24", 2)]),
    ("PO-2026-0003", "コンプレッサー定期消耗品",      "アサヒ油圧",     "佐藤", 200, "2026/09/05", "2026/09/19", "", [("FLT-AIR1", 2), ("FLT-OIL2", 2), ("GRS-LT2", 6)]),
    ("PO-2026-0004", "第二工場 Vベルト補充",          "東和機工",       "田中", 100, "2026/09/10", "2026/09/24", "在庫補充", [("BLT-A45", 10), ("BLT-B60", 4)]),
    ("PO-2026-0005", "塗装ロボット センサ予備",       "日進電機",       "山田", 100, "2026/09/10", "2026/10/01", "", [("SNS-PX10", 2), ("SNS-TH20", 1)]),
]
price_of = {code: price for code, name, cat, maker, unit, price, stock in PARTS}
name_of = {code: name for code, name, cat, maker, unit, price, stock in PARTS}
order_ids = {}
n_lines = 0
for no, title, supplier, owner, status, odate, due, note, lines in ORDERS:
    subtotal = sum(price_of[c] * q for c, q in lines)
    tax = int(subtotal * 0.1)
    r = post('/items/%d/create' % ORDER_SITE, {
        "Title": title, "Status": status,
        "ClassHash": {"ClassA": no, "ClassB": supplier, "ClassC": owner},
        "NumHash": {"NumA": subtotal, "NumB": tax, "NumC": subtotal + tax},
        "DateHash": {"DateA": odate, "DateB": due},
        "DescriptionHash": {"DescriptionA": note}})
    order_ids[no] = r['Id']
    for code, qty in lines:
        post('/items/%d/create' % LINE_SITE, {
            "Title": name_of[code],
            "ClassHash": {"ClassA": str(order_ids[no]), "ClassB": str(part_ids[code])},
            "NumHash": {"NumA": qty, "NumB": price_of[code], "NumC": price_of[code] * qty}})
        n_lines += 1
print('発注', len(order_ids), '件 / 明細', n_lines, '件')
json.dump({"PartSiteId": PART_SITE, "OrderSiteId": ORDER_SITE, "OrderLineSiteId": LINE_SITE,
           "PartIds": part_ids, "OrderIds": order_ids},
          io.open(r'C:\GitHub\Plesanter.CLB\Work\Local\pleasanter-order-sites.json', 'w', encoding='utf-8'), ensure_ascii=False, indent=2)
print('done')
