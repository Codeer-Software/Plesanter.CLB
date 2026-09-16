# -*- coding: utf-8 -*-
"""Pleasanter にデモ用サイト「請求書」「請求明細」を API で作成する (AI OCR 取込デモの受け皿)。
   Pleasanter 本体は無改造。API キーは Local/pleasanter-api-key.txt から読む。
   レコードは投入しない (CLB の「請求書 AI 取込」画面から登録するのがデモ)。
   (設備台帳 / 点検履歴は docs/pleasanter_setup.py、部品マスタ / 発注 / 発注明細は docs/pleasanter_order_setup.py)"""
import json, io, urllib.request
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
STATUS_INVOICE = ("100,未確認,未,,background-color:#6c757d;color:#fff\n"
                  "200,確認済,確,,background-color:#0d6efd;color:#fff\n"
                  "300,支払済,済,,background-color:#28a745;color:#fff\n"
                  "400,差戻,戻,,background-color:#dc3545;color:#fff")

def site_settings(columns, grid, filters, editor, title_cols=("Title",)):
    return {"Columns": columns, "GridColumns": grid, "FilterColumns": filters,
            "EditorColumnHash": {"General": editor}, "TitleColumns": list(title_cols), "GridPageSize": 50}

# 1) 請求書 (ヘッダ)
inv_ss = site_settings(
    columns=[
        {"ColumnName": "Title", "LabelText": "件名"},
        {"ColumnName": "ClassA", "LabelText": "請求書番号"},
        {"ColumnName": "ClassB", "LabelText": "取引先", "ChoicesText": SUPPLIERS},
        {"ColumnName": "ClassC", "LabelText": "担当者", "ChoicesText": PEOPLE},
        {"ColumnName": "ClassD", "LabelText": "取込元ファイル"},
        {"ColumnName": "Status", "LabelText": "状態", "ChoicesText": STATUS_INVOICE},
        {"ColumnName": "DateA", "LabelText": "請求日", "EditorFormat": "Ymd", "GridFormat": "Ymd"},
        {"ColumnName": "DateB", "LabelText": "支払期限", "EditorFormat": "Ymd", "GridFormat": "Ymd"},
        {"ColumnName": "NumA", "LabelText": "小計", "DecimalPlaces": 0, "Unit": "円"},
        {"ColumnName": "NumB", "LabelText": "消費税", "DecimalPlaces": 0, "Unit": "円"},
        {"ColumnName": "NumC", "LabelText": "合計", "DecimalPlaces": 0, "Unit": "円"},
        {"ColumnName": "DescriptionA", "LabelText": "備考"},
    ],
    grid=["ClassA", "Title", "ClassB", "ClassC", "Status", "DateA", "DateB", "NumC", "Updator", "UpdatedTime"],
    filters=["ClassB", "ClassC", "Status"],
    editor=["ClassA", "Title", "ClassB", "ClassC", "Status", "DateA", "DateB", "NumA", "NumB", "NumC", "ClassD", "DescriptionA"])
r = post('/items/0/createsite', {"Title": "請求書", "ReferenceType": "Results", "SiteSettings": inv_ss})
INVOICE_SITE = r['Id']; print('請求書 SiteId =', INVOICE_SITE)

# 2) 請求明細 (請求書はリンク列)
line_ss = site_settings(
    columns=[
        {"ColumnName": "Title", "LabelText": "品名"},
        {"ColumnName": "ClassA", "LabelText": "請求書", "ChoicesText": "[[%d]]" % INVOICE_SITE},
        {"ColumnName": "ClassB", "LabelText": "単位"},
        {"ColumnName": "NumA", "LabelText": "数量", "DecimalPlaces": 0},
        {"ColumnName": "NumB", "LabelText": "単価", "DecimalPlaces": 0, "Unit": "円"},
        {"ColumnName": "NumC", "LabelText": "金額", "DecimalPlaces": 0, "Unit": "円"},
        {"ColumnName": "DescriptionA", "LabelText": "備考"},
    ],
    grid=["ClassA", "Title", "NumA", "ClassB", "NumB", "NumC", "Updator", "UpdatedTime"],
    filters=["ClassA"],
    editor=["ClassA", "Title", "NumA", "ClassB", "NumB", "NumC", "DescriptionA"])
r = post('/items/0/createsite', {"Title": "請求明細", "ReferenceType": "Results", "SiteSettings": line_ss})
LINE_SITE = r['Id']; print('請求明細 SiteId =', LINE_SITE)

json.dump({"InvoiceSiteId": INVOICE_SITE, "InvoiceLineSiteId": LINE_SITE},
          io.open(r'C:\GitHub\Plesanter.CLB\Work\Local\pleasanter-invoice-sites.json', 'w', encoding='utf-8'), ensure_ascii=False, indent=2)
print('done')
