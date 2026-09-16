// AI OCR 取込デモ用のサンプル請求書 (PNG / PDF) を HTML から生成する。
//   使い方: cd DesignProjects/Project/tools && node ../docs/samples/make_samples.js
//   出力: docs/samples/invoice_*.png / invoice_*.pdf  (Playwright は tools/node_modules のものを使う)
const path = require('path');
const { chromium } = require('playwright');

const OUT = __dirname;

// 取引先 = CLB の Suppliers enum / Pleasanter「請求書」の取引先候補 (東和機工 / 三共ベアリング / 日進電機 / アサヒ油圧) と一致させる
const INVOICES = [
  {
    file: 'invoice_towa', supplier: '株式会社 東和機工', supplierAddr: '大阪府東大阪市高井田本通 3-2-1', tel: '06-6781-xxxx',
    no: 'TW-2026-0913', date: '2026年9月13日', due: '2026年10月31日', subject: '第二工場 Vベルト補充分',
    to: 'コーディア精機 株式会社 御中', person: '御担当: 田中 様', note: '納品書 No. D-20260910-07 に基づくご請求です。振込手数料は貴社にてご負担ください。',
    lines: [
      ['Vベルト A-45', 10, '本', 980],
      ['Vベルト B-60', 4, '本', 1450],
      ['テンショナー TN-2 (調整用)', 1, '個', 6200],
    ],
    bank: '三井住友銀行 東大阪支店 普通 1234567 カ) トウワキコウ',
  },
  {
    file: 'invoice_nisshin', supplier: '日進電機 株式会社', supplierAddr: '愛知県名古屋市中区栄 2-10-15', tel: '052-241-xxxx',
    no: 'NS-26090042', date: '2026/09/12', due: '2026/10/20', subject: '搬送機02 モーター交換一式',
    to: 'コーディア精機 株式会社 御中', person: '御担当: 鈴木 様', note: '至急対応分。出張作業費は別途お見積りいたします。',
    lines: [
      ['三相モーター 1.5kW (4P・全閉外扇)', 1, '台', 52000],
      ['リレー 24V', 2, '個', 1600],
      ['近接センサ PX-10', 1, '個', 4800],
      ['取付・結線工事', 1, '式', 18000],
    ],
    bank: '三菱UFJ銀行 名古屋営業部 普通 7654321 ニッシンデンキ (カ',
  },
  {
    file: 'invoice_asahi', supplier: 'アサヒ油圧 株式会社', supplierAddr: '神奈川県川崎市川崎区浜町 1-8-3', tel: '044-322-xxxx',
    no: 'AH-260905-118', date: '2026-09-05', due: '2026-09-30', subject: 'コンプレッサー定期消耗品',
    to: 'コーディア精機 株式会社 御中', person: '御担当: 佐藤 様', note: '毎月定期のご請求です。',
    lines: [
      ['エアフィルタ エレメント 1型', 2, '個', 3200],
      ['オイルフィルタ 2型', 2, '個', 2600],
      ['リチウムグリース 400g', 6, '本', 850],
    ],
    bank: 'みずほ銀行 川崎支店 普通 2468135 アサヒユアツ (カ',
  },
  // ---- 以下は別レイアウト (style: 'blue') と明細の多いもの。OCR が 1 種類の帳票に依存していないことを見せる用 ----
  {
    file: 'invoice_sankyo', style: 'blue', supplier: '三共ベアリング 株式会社', supplierAddr: '兵庫県神戸市中央区港島南町 4-7-2', tel: '078-303-xxxx',
    no: 'SB-2609-0771', date: '2026年9月14日', due: '2026年10月15日', subject: 'CNC-002 主軸ベアリング交換部品',
    to: 'コーディア精機 株式会社 御中', person: '御担当: 山田 様', note: '交換作業完了分。ベアリングはメーカー保証書を同封しています。',
    lines: [
      ['深溝玉軸受 6204ZZ', 4, '個', 1200],
      ['深溝玉軸受 6305ZZ', 2, '個', 1850],
      ['リチウムグリース 400g', 2, '本', 850],
      ['ベアリング圧入工賃', 1, '式', 12000],
    ],
    bank: '神戸銀行 ポートアイランド支店 普通 1122334 サンキヨウベアリング (カ',
  },
  {
    file: 'invoice_towa2', style: 'blue', supplier: '株式会社 東和機工', supplierAddr: '大阪府東大阪市高井田本通 3-2-1', tel: '06-6781-xxxx',
    no: 'TW-2026-0921', date: '2026年9月21日', due: '2026年10月31日', subject: '第一工場 搬送ライン 消耗部品一式',
    to: 'コーディア精機 株式会社 御中', person: '御担当: 佐藤 様', note: '9月度 定期納品分。次回納品は 10 月第 2 週を予定しています。',
    lines: [
      ['Vベルト A-45', 6, '本', 980],
      ['Vベルト B-60', 6, '本', 1450],
      ['タイミングベルト T5-500', 2, '本', 3400],
      ['プーリー 5T-20 (アルミ)', 2, '個', 2750],
      ['テンショナー TN-2 (調整用)', 1, '個', 6200],
      ['チェーン RS40 (3m)', 1, '本', 4100],
      ['ジョイントリンク RS40', 4, '個', 180],
    ],
    bank: '三井住友銀行 東大阪支店 普通 1234567 カ) トウワキコウ',
  },
  {
    file: 'invoice_asahi2', supplier: 'アサヒ油圧 株式会社', supplierAddr: '神奈川県川崎市川崎区浜町 1-8-3', tel: '044-322-xxxx',
    no: 'AH-260930-131', date: '2026-09-30', due: '2026-10-31', subject: '9月分 コンプレッサー保守 (定期契約)',
    to: 'コーディア精機 株式会社 御中', person: '御担当: 鈴木 様', note: '定期保守契約 (年間) の 9 月分です。出張費は契約に含まれます。',
    lines: [
      ['月次点検作業 (コンプレッサー 3 台)', 1, '式', 24000],
      ['エアフィルタ エレメント 1型', 3, '個', 3200],
      ['オイルフィルタ 2型', 3, '個', 2600],
      ['コンプレッサーオイル 20L', 1, '缶', 18500],
      ['ドレントラップ DT-10', 1, '個', 7800],
    ],
    bank: 'みずほ銀行 川崎支店 普通 2468135 アサヒユアツ (カ',
  },
  {
    file: 'invoice_nisshin2', supplier: '日進電機 株式会社', supplierAddr: '愛知県名古屋市中区栄 2-10-15', tel: '052-241-xxxx',
    no: 'NS-26090058', date: '2026/09/18', due: '2026/10/31', subject: '塗装ロボット センサ予備品',
    to: 'コーディア精機 株式会社 御中', person: '御担当: 山田 様', note: '',
    lines: [
      ['近接センサ PX-10', 2, '個', 4800],
      ['温度センサ TH-20', 1, '個', 6500],
      ['センサケーブル 5m (M12 コネクタ)', 3, '本', 1900],
    ],
    bank: '三菱UFJ銀行 名古屋営業部 普通 7654321 ニッシンデンキ (カ',
  },
];

function yen(n) { return '¥' + n.toLocaleString('ja-JP'); }

function html(inv) {
  const rows = inv.lines.map(([name, qty, unit, price], i) =>
    `<tr><td class="c">${i + 1}</td><td>${name}</td><td class="r">${qty}</td><td class="c">${unit}</td><td class="r">${yen(price)}</td><td class="r">${yen(qty * price)}</td></tr>`).join('');
  const blank = Array.from({ length: Math.max(0, 6 - inv.lines.length) }, () => '<tr class="blank"><td>&nbsp;</td><td></td><td></td><td></td><td></td><td></td></tr>').join('');
  const subtotal = inv.lines.reduce((s, [, q, , p]) => s + q * p, 0);
  const tax = Math.floor(subtotal / 10);
  const total = subtotal + tax;
  return `<!doctype html><html lang="ja"><head><meta charset="utf-8"><style>
  body { font-family: "Yu Gothic", "Meiryo", "BIZ UDPGothic", sans-serif; color: #222; margin: 0; background: #fff; }
  .page { width: 794px; height: 1123px; padding: 56px 64px; box-sizing: border-box; position: relative; }
  h1 { text-align: center; letter-spacing: 16px; font-size: 30px; margin: 0 0 28px; border-bottom: 3px double #333; padding-bottom: 10px; }
  .meta { display: flex; justify-content: space-between; font-size: 13px; }
  .meta .left { width: 55%; } .meta .right { width: 40%; }
  .to { font-size: 18px; font-weight: bold; margin-top: 18px; border-bottom: 1px solid #333; padding-bottom: 4px; }
  .person { margin-top: 6px; }
  .supplier { text-align: left; line-height: 1.6; }
  .supplier .name { font-size: 16px; font-weight: bold; }
  .kv td { padding: 2px 8px 2px 0; }
  .kv td:first-child { color: #555; }
  .subject { margin-top: 26px; font-size: 14px; }
  .total-box { margin-top: 14px; display: inline-block; border: 2px solid #333; padding: 8px 20px; font-size: 22px; font-weight: bold; }
  .total-box small { font-size: 13px; font-weight: normal; margin-right: 18px; }
  table.lines { width: 100%; border-collapse: collapse; margin-top: 22px; font-size: 13px; }
  table.lines th, table.lines td { border: 1px solid #555; padding: 7px 8px; }
  table.lines th { background: #e9eef5; font-weight: bold; }
  table.lines tr.blank td { height: 18px; }
  .c { text-align: center; } .r { text-align: right; }
  table.sum { margin-left: auto; margin-top: 10px; border-collapse: collapse; font-size: 13px; }
  table.sum td { border: 1px solid #555; padding: 6px 14px; }
  table.sum td:first-child { background: #e9eef5; width: 120px; }
  table.sum td:last-child { width: 130px; text-align: right; }
  .note { margin-top: 26px; font-size: 12px; border: 1px solid #999; padding: 10px 12px; min-height: 48px; }
  .note b { display: block; margin-bottom: 4px; }
  .stamp { position: absolute; right: 90px; top: 178px; width: 64px; height: 64px; border: 3px solid #c33; border-radius: 50%; color: #c33; font-size: 13px; display: flex; align-items: center; justify-content: center; text-align: center; transform: rotate(-12deg); opacity: .85; line-height: 1.2; }
  ${inv.style === 'blue' ? `
  h1 { border-bottom: none; background: #1f4e79; color: #fff; padding: 12px 0; letter-spacing: 24px; }
  table.lines th { background: #1f4e79; color: #fff; }
  table.sum td:first-child { background: #dbe7f3; }
  .total-box { border-color: #1f4e79; color: #1f4e79; }
  .meta { flex-direction: row-reverse; }
  .stamp { right: auto; left: 470px; top: 190px; }
  ` : ''}
  </style></head><body><div class="page">
  <h1>請求書</h1>
  <div class="meta">
    <div class="left">
      <div class="to">${inv.to}</div>
      <div class="person">${inv.person}</div>
      <div class="subject">下記のとおりご請求申し上げます。<br>件名: <b>${inv.subject}</b></div>
      <div class="total-box"><small>ご請求金額 (税込)</small>${yen(total)}</div>
    </div>
    <div class="right">
      <table class="kv">
        <tr><td>請求書番号</td><td>${inv.no}</td></tr>
        <tr><td>請求日</td><td>${inv.date}</td></tr>
        <tr><td>お支払期限</td><td>${inv.due}</td></tr>
      </table>
      <div class="supplier" style="margin-top:14px">
        <div class="name">${inv.supplier}</div>
        <div>${inv.supplierAddr}</div>
        <div>TEL ${inv.tel}</div>
        <div>登録番号 T${String(Math.abs(hash(inv.no))).padStart(13, '0').slice(0, 13)}</div>
      </div>
    </div>
  </div>
  <div class="stamp">${inv.supplier.replace(/株式会社|\s/g, '').slice(0, 4)}<br>之印</div>
  <table class="lines">
    <thead><tr><th style="width:36px">No.</th><th>品名・摘要</th><th style="width:60px">数量</th><th style="width:50px">単位</th><th style="width:100px">単価</th><th style="width:120px">金額</th></tr></thead>
    <tbody>${rows}${blank}</tbody>
  </table>
  <table class="sum">
    <tr><td>小計</td><td>${yen(subtotal)}</td></tr>
    <tr><td>消費税 (10%)</td><td>${yen(tax)}</td></tr>
    <tr><td>合計</td><td><b>${yen(total)}</b></td></tr>
  </table>
  <div class="note"><b>備考</b>${inv.note}</div>
  <div style="margin-top:16px;font-size:12px"><b>お振込先</b>　${inv.bank}</div>
  </div></body></html>`;
}

function hash(s) { let h = 0; for (const c of s) h = (h * 31 + c.charCodeAt(0)) | 0; return h; }

(async () => {
  const browser = await chromium.launch();
  const page = await browser.newPage({ viewport: { width: 794, height: 1123 }, deviceScaleFactor: 2 });
  for (const inv of INVOICES) {
    await page.setContent(html(inv), { waitUntil: 'load' });
    await page.screenshot({ path: path.join(OUT, inv.file + '.png'), fullPage: false });
    await page.screenshot({ path: path.join(OUT, inv.file + '.jpg'), type: 'jpeg', quality: 85, fullPage: false });
    await page.pdf({ path: path.join(OUT, inv.file + '.pdf'), width: '794px', height: '1123px', printBackground: true });
    console.log('wrote', inv.file);
  }
  await browser.close();
})();
