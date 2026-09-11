# -*- coding: utf-8 -*-
"""Pleasanter にデモ用サイト「設備台帳」「点検履歴」を API で作成し、サンプルデータを投入する。
   Pleasanter 本体は無改造。API キーは Local/pleasanter-api-key.txt から読む。"""
import json, sys, io, urllib.request, datetime as dt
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
STATUS_EQ = "100,正常,正,,background-color:#28a745;color:#fff\n200,要点検,要,,background-color:#ffc107;color:#000\n300,故障,故,,background-color:#dc3545;color:#fff\n400,停止中,停,,background-color:#6c757d;color:#fff"
STATUS_INS = "100,正常,正,,background-color:#28a745;color:#fff\n200,注意,注,,background-color:#ffc107;color:#000\n300,異常,異,,background-color:#dc3545;color:#fff"

def site_settings(columns, grid, filters, editor, title_cols=("Title",)):
    return {"Columns": columns, "GridColumns": grid, "FilterColumns": filters,
            "EditorColumnHash": {"General": editor}, "TitleColumns": list(title_cols), "GridPageSize": 50}

# 1) 設備台帳
eq_ss = site_settings(
    columns=[
        {"ColumnName": "Title", "LabelText": "設備名"},
        {"ColumnName": "ClassA", "LabelText": "設備ID"},
        {"ColumnName": "ClassB", "LabelText": "設備種別", "ChoicesText": "CNC\nコンプレッサー\n搬送機\nプレス機\nロボット\n検査装置"},
        {"ColumnName": "Status", "LabelText": "状態", "ChoicesText": STATUS_EQ},
        {"ColumnName": "ClassC", "LabelText": "担当者", "ChoicesText": PEOPLE},
        {"ColumnName": "ClassD", "LabelText": "設置場所", "ChoicesText": "第一工場\n第二工場"},
        {"ColumnName": "DateA", "LabelText": "最終点検日", "EditorFormat": "Ymd", "GridFormat": "Ymd"},
        {"ColumnName": "NumA", "LabelText": "温度", "DecimalPlaces": 1, "Unit": "℃"},
        {"ColumnName": "NumB", "LabelText": "X座標", "DecimalPlaces": 0},
        {"ColumnName": "NumC", "LabelText": "Y座標", "DecimalPlaces": 0},
        {"ColumnName": "DescriptionA", "LabelText": "備考"},
    ],
    grid=["ClassA", "Title", "ClassB", "Status", "ClassC", "ClassD", "DateA", "NumA", "Updator", "UpdatedTime"],
    filters=["ClassB", "Status", "ClassC", "ClassD"],
    editor=["ClassA", "Title", "ClassB", "Status", "ClassC", "ClassD", "DateA", "NumA", "NumB", "NumC", "DescriptionA"])
r = post('/items/0/createsite', {"Title": "設備台帳", "ReferenceType": "Results", "SiteSettings": eq_ss})
EQ_SITE = r['Id']; print('設備台帳 SiteId =', EQ_SITE)

# 2) 点検履歴 (設備 = 設備台帳へのリンク列)
ins_ss = site_settings(
    columns=[
        {"ColumnName": "Title", "LabelText": "件名"},
        {"ColumnName": "ClassA", "LabelText": "設備", "ChoicesText": "[[%d]]" % EQ_SITE},
        {"ColumnName": "DateA", "LabelText": "点検日時", "EditorFormat": "Ymdahm", "GridFormat": "Ymdahm"},
        {"ColumnName": "ClassB", "LabelText": "担当者", "ChoicesText": PEOPLE},
        {"ColumnName": "Status", "LabelText": "結果", "ChoicesText": STATUS_INS},
        {"ColumnName": "NumA", "LabelText": "温度", "DecimalPlaces": 1, "Unit": "℃"},
        {"ColumnName": "DescriptionA", "LabelText": "コメント"},
    ],
    grid=["ClassA", "DateA", "ClassB", "Status", "NumA", "DescriptionA", "Updator", "UpdatedTime"],
    filters=["ClassA", "ClassB", "Status"],
    editor=["Title", "ClassA", "DateA", "ClassB", "Status", "NumA", "DescriptionA"])
r = post('/items/0/createsite', {"Title": "点検履歴", "ReferenceType": "Results", "SiteSettings": ins_ss})
INS_SITE = r['Id']; print('点検履歴 SiteId =', INS_SITE)

# 3) 設備サンプル (設備ID, 設備名, 種別, 状態, 担当, 場所, 最終点検日, 温度, X, Y, 備考)
EQUIPMENT = [
    ("CNC-001", "CNC加工機1号",   "CNC",          100, "山田", "第一工場", "2026/09/09", 65.2, 120, 140, "定期点検済み"),
    ("CNC-002", "CNC加工機2号",   "CNC",          200, "山田", "第一工場", "2026/09/03", 72.4, 200, 140, "主軸の温度が高め。要点検"),
    ("RBT-001", "組立ロボット01", "ロボット",     100, "田中", "第一工場", "2026/09/09", 47.3, 370, 140, ""),
    ("CNV-001", "搬送機01",       "搬送機",       100, "鈴木", "第一工場", "2026/09/07", 41.5, 120, 280, ""),
    ("CNV-002", "搬送機02",       "搬送機",       300, "鈴木", "第一工場", "2026/08/30", 88.9, 380, 280, "モーター異音。部品手配中"),
    ("CMP-001", "コンプレッサー01", "コンプレッサー", 100, "佐藤", "第一工場", "2026/09/08", 58.0, 100, 440, ""),
    ("INS-001", "検査装置01",     "検査装置",     100, "田中", "第一工場", "2026/09/05", 36.8, 370, 440, ""),
    ("CNC-101", "CNC加工機3号",   "CNC",          100, "佐藤", "第二工場", "2026/09/06", 63.0, 650, 140, ""),
    ("PRS-101", "プレス機01",     "プレス機",     400, "田中", "第二工場", "2026/08/20", 25.0, 870, 140, "生産計画により停止中"),
    ("CNV-101", "搬送機03",       "搬送機",       100, "鈴木", "第二工場", "2026/09/08", 43.2, 750, 280, ""),
    ("PNT-101", "塗装ロボット01", "ロボット",     200, "山田", "第二工場", "2026/09/01", 55.6, 650, 440, "塗装ノズルの詰まりを確認"),
    ("CMP-101", "コンプレッサー02", "コンプレッサー", 100, "佐藤", "第二工場", "2026/09/09", 57.1, 870, 440, ""),
]
eq_ids = {}
for code, name, typ, status, owner, place, last, temp, x, y, note in EQUIPMENT:
    r = post('/items/%d/create' % EQ_SITE, {
        "Title": name, "Status": status,
        "ClassHash": {"ClassA": code, "ClassB": typ, "ClassC": owner, "ClassD": place},
        "NumHash": {"NumA": temp, "NumB": x, "NumC": y},
        "DateHash": {"DateA": last},
        "DescriptionHash": {"DescriptionA": note}})
    eq_ids[code] = r['Id']
print('設備', len(eq_ids), '件:', eq_ids)

# 4) 点検履歴サンプル (設備ごとに 3 件。最終点検日から 7 日刻みで過去へ)
RESULT_BY_STATUS = {100: [100, 100, 100], 200: [200, 100, 100], 300: [300, 200, 100], 400: [300, 300, 200]}
COMMENT = {100: ["異常なし", "異常なし。清掃実施", "定期点検実施"], 200: ["温度上昇傾向。経過観察", "軽微な振動あり", "注意項目あり"], 300: ["異常あり。停止して修理手配", "異常音を確認", "異常検知"]}
n = 0
for code, name, typ, status, owner, place, last, temp, x, y, note in EQUIPMENT:
    base = dt.datetime.strptime(last, "%Y/%m/%d").replace(hour=9, minute=30)
    for i, res in enumerate(RESULT_BY_STATUS[status]):
        when = base - dt.timedelta(days=7 * i)
        t = round(temp - 1.5 * i + (0.7 if res == 200 else 0), 1)
        post('/items/%d/create' % INS_SITE, {
            "Title": "%s 点検 %s" % (code, when.strftime("%Y/%m/%d")),
            "Status": res,
            "ClassHash": {"ClassA": str(eq_ids[code]), "ClassB": owner},
            "NumHash": {"NumA": t},
            "DateHash": {"DateA": when.strftime("%Y/%m/%d %H:%M")},
            "DescriptionHash": {"DescriptionA": COMMENT[res][i % 3]}})
        n += 1
print('点検履歴', n, '件')
json.dump({"EquipmentSiteId": EQ_SITE, "InspectionSiteId": INS_SITE, "EquipmentIds": eq_ids},
          io.open(r'C:\GitHub\Plesanter.CLB\Work\Local\pleasanter-demo-sites.json', 'w', encoding='utf-8'), ensure_ascii=False, indent=2)
print('done')
