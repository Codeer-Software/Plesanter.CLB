# Pleasanter の AI連携 (OpenAI Vector Store) の初期同期を代行する。
#  1) 各サイトの AiProvider 設定 (Format / ConnectionSetting) を決め、Sites.SiteSettings に AiProviders を足す SQL を生成 (q11.sql)
#  2) 既存レコードを Pleasanter と同じ書式・同じファイル名 (pleasanter-<tenant>-<site>-<providerId>-result-<id>.md) で Markdown 化し、
#     OutputFilePath 配下に書き出したうえで Azure OpenAI の files → vector_stores/{id}/files に投入する
# 以後の追加・更新・削除は Pleasanter 本体の AI連携 (同じファイル名で置き換え) が引き継ぐ。
import io, json, os, sys, time, urllib.request, urllib.error, mimetypes, uuid

SP = os.path.dirname(os.path.abspath(__file__))
EP = os.environ['AZURE_OPENAI_API_ENDPOINT'].rstrip('/')
KEY = os.environ['AZURE_OPENAI_API_KEY']
VS = os.environ['AZURE_OPENAI_VECTOR_STORE_ID']   # 同期先の Vector Store ID (vs_...)
OUT_ROOT = r'C:\GitHub\Plesanter.CLB\Work\Local\PleasanterRag'
TENANT = 1
PROVIDER_ID = 1
PLEASANTER_URL = 'http://localhost:59803'
V1 = f'{EP}/openai/v1'   # Azure OpenAI の v1 互換エンドポイント

rows = json.load(io.open(os.path.join(SP, 'q8.json'), encoding='utf-8'))['results'][0]['rows']
sites = json.load(io.open(os.path.join(SP, 'q10.json'), encoding='utf-8'))['results'][0]['rows']
by_site = {}
for r in rows:
    by_site.setdefault(r['SiteId'], []).append(r)
title_of = {r['ResultId']: r['Title'] for r in rows}

STATUS = {
    1: {100: '正常', 200: '要点検', 300: '故障', 400: '停止中'},
    2: {100: '正常', 200: '注意', 300: '異常'},
    55: {100: '下書き', 200: '発注済', 300: '入荷済', 400: '取消'},
}

# Pleasanter の Format ([列名] は表示値に置換、{Url} はレコード URL)。サイトごとに業務列を並べる
FORMATS = {
    1: """# 設備台帳: [Title]（設備ID [ClassA]）

| 項目 | 値 |
|------|----|
| 設備種別 | [ClassB] |
| 状態 | [Status] |
| 担当者 | [ClassC] |
| 設置場所 | [ClassD] |
| 最終点検日 | [DateA] |
| 温度 | [NumA] |
| 更新日時 | [UpdatedTime] |

## 備考

[DescriptionA]

## コメント

[Comments]

---

URL: {Url}
""",
    2: """# 点検履歴: [ClassA] の点検（[DateA]）

| 項目 | 値 |
|------|----|
| 設備 | [ClassA] |
| 点検日時 | [DateA] |
| 担当者 | [ClassB] |
| 結果 | [Status] |
| 温度 | [NumA] |

## コメント（点検内容）

[DescriptionA]

## コメント

[Comments]

---

URL: {Url}
""",
    54: """# 部品マスタ: [Title]（品番 [ClassA]）

| 項目 | 値 |
|------|----|
| カテゴリ | [ClassB] |
| メーカー | [ClassC] |
| 単位 | [ClassD] |
| 単価 | [NumA] |
| 在庫 | [NumB] |

## コメント

[Comments]

---

URL: {Url}
""",
    55: """# 発注: [Title]（発注番号 [ClassA]）

| 項目 | 値 |
|------|----|
| 仕入先 | [ClassB] |
| 担当 | [ClassC] |
| 状態 | [Status] |
| 発注日 | [DateA] |
| 納期 | [DateB] |
| 小計 | [NumA] |
| 税 | [NumB] |
| 合計 | [NumC] |

## 備考

[DescriptionA]

## コメント

[Comments]

---

URL: {Url}
""",
    56: """# 発注明細: [Title]（発注 [ClassA] / 部品 [ClassB]）

| 項目 | 値 |
|------|----|
| 発注 | [ClassA] |
| 部品 | [ClassB] |
| 数量 | [NumA] |
| 単価 | [NumB] |
| 金額 | [NumC] |

## 備考

[DescriptionA]

## コメント

[Comments]

---

URL: {Url}
""",
}
LINK_COLS = {2: ['ClassA'], 56: ['ClassA', 'ClassB']}

def fmt_date(v):
    if not v: return ''
    return v.split(' ')[0] if ' 0:00:00' in v else v

def fmt_num(v):
    if v is None or v == '': return ''
    try:
        f = float(v)
        return str(int(f)) if f == int(f) else str(f)
    except: return str(v)

def display(site, r, col):
    v = r.get(col)
    if col == 'Status':
        return STATUS.get(site, {}).get(v, str(v or ''))
    if col in LINK_COLS.get(site, []):
        try: return title_of.get(int(v), str(v or ''))
        except: return str(v or '')
    if col.startswith('Date'): return fmt_date(v)
    if col.startswith('Num'): return fmt_num(v)
    if col == 'Comments':
        try:
            cs = json.loads(v) if v else []
            return '\n'.join(f"- {c.get('Body','')}" for c in cs) if cs else ''
        except: return v or ''
    if col == 'UpdatedTime': return v or ''
    return '' if v is None else str(v)

def render(site, r):
    body = FORMATS[site]
    for col in ['Title','ClassA','ClassB','ClassC','ClassD','DateA','DateB','NumA','NumB','NumC','DescriptionA','Comments','Status','UpdatedTime']:
        body = body.replace(f'[{col}]', display(site, r, col))
    body = body.replace('{Url}', f"{PLEASANTER_URL}/items/{r['ResultId']}")
    return body.replace('\r\n', '\n').rstrip('\n') + '\n'

def http(method, url, data=None, headers=None, raw=None, ctype=None):
    h = {'api-key': KEY}
    if headers: h.update(headers)
    body = None
    if data is not None:
        body = json.dumps(data).encode('utf-8'); h['Content-Type'] = 'application/json'
    if raw is not None:
        body = raw; h['Content-Type'] = ctype
    req = urllib.request.Request(url, data=body, method=method, headers=h)
    try:
        with urllib.request.urlopen(req, timeout=120) as res:
            return json.loads(res.read().decode('utf-8'))
    except urllib.error.HTTPError as e:
        raise RuntimeError(f'{method} {url} -> {e.code}: {e.read().decode("utf-8")[:500]}')

def upload(path):
    name = os.path.basename(path)
    boundary = '----' + uuid.uuid4().hex
    content = io.open(path, 'rb').read()
    parts = []
    parts.append(f'--{boundary}\r\nContent-Disposition: form-data; name="purpose"\r\n\r\nassistants\r\n'.encode())
    parts.append(f'--{boundary}\r\nContent-Disposition: form-data; name="file"; filename="{name}"\r\nContent-Type: text/markdown\r\n\r\n'.encode() + content + b'\r\n')
    parts.append(f'--{boundary}--\r\n'.encode())
    res = http('POST', f'{V1}/files', raw=b''.join(parts), ctype=f'multipart/form-data; boundary={boundary}')
    return res['id']

mode = sys.argv[1] if len(sys.argv) > 1 else 'all'

# ---- 1) SiteSettings に AiProviders を足す SQL
if mode in ('sql', 'all'):
    lines = []
    for s in sites:
        site = s['SiteId']
        ss = json.loads(s['SiteSettings'])
        conn = json.dumps({'Endpoint': V1, 'VectorStoreId': VS, 'ApiKey': KEY}, ensure_ascii=False, indent=4)
        ss['AiProviders'] = [{
            'Id': PROVIDER_ID,
            'Title': 'Azure OpenAI Vector Store (CLB デモ)',
            'Format': FORMATS[site],
            'ProviderType': 'OpenAi',
            'ConnectionSetting': conn,
        }]
        ss.pop('AiProvidersAllDisabled', None)
        js = json.dumps(ss, ensure_ascii=False, separators=(',', ':')).replace("'", "''")
        lines.append(f'UPDATE "Sites" SET "SiteSettings" = \'{js}\' WHERE "TenantId"=1 AND "SiteId"={site};')
    io.open(os.path.join(SP, 'q11.sql'), 'w', encoding='utf-8').write('\n'.join(lines) + '\n')
    print('q11.sql written for sites', [s['SiteId'] for s in sites])

# ---- 2) 既存レコードの Markdown 化と Vector Store への投入
if mode in ('seed', 'all'):
    existing = {}
    after = None
    while True:
        url = f'{V1}/files?purpose=assistants&limit=100' + (f'&after={after}' if after else '')
        res = http('GET', url)
        for f in res.get('data', []): existing[f['filename']] = f['id']
        if not res.get('has_more'): break
        after = res['data'][-1]['id']
    print('existing files:', len(existing))
    file_ids = []
    for site, rs in sorted(by_site.items()):
        d = os.path.join(OUT_ROOT, str(TENANT), str(site))
        os.makedirs(d, exist_ok=True)
        for r in rs:
            name = f"pleasanter-{TENANT}-{site}-{PROVIDER_ID}-result-{r['ResultId']}.md"
            path = os.path.join(d, name)
            io.open(path, 'w', encoding='utf-8', newline='\n').write(render(site, r))
            if name in existing:
                continue
            fid = upload(path)
            http('POST', f'{V1}/vector_stores/{VS}/files', data={'file_id': fid})
            file_ids.append(fid)
        print(f'site {site}: {len(rs)} records')
    print('uploaded:', len(file_ids))
    # インデックス完了を待つ
    for _ in range(60):
        vs = http('GET', f'{V1}/vector_stores/{VS}')
        fc = vs.get('file_counts', {})
        print('file_counts:', fc)
        if fc.get('in_progress', 0) == 0: break
        time.sleep(5)
    # 検索テスト
    res = http('POST', f'{V1}/vector_stores/{VS}/search', data={'query': 'ベルトの異音', 'max_num_results': 3})
    for item in res.get('data', []):
        print('HIT', item.get('filename'), round(item.get('score', 0), 3), (item['content'][0]['text'][:80] if item.get('content') else '').replace('\n', ' '))
