// 請求書 AI 取込: 請求書の画像 / PDF を AITextAnalyzerField (Analyzer) で読み取り → 画面で確認 → [Pleasanter に登録] で
// PleasanterInvoiceRepository (InsertInvoice + InsertInvoiceLines を同一トランザクションで実行) に渡して Pleasanter の「請求書」「請求明細」に書く。
// 参照: PleasanterInvoice (クエリモジュール。登録後の ResultId 引き直し)

void OnAfterInitialization()
{
    Clear();
}

void Clear()
{
    InvoiceNo.Value = "";
    Supplier.Value = "";
    SupplierRaw.Value = "";
    InvoiceDate.Value = null;
    DueDate.Value = null;
    Title.Value = "";
    Owner.Value = "";
    Note.Value = "";
    Subtotal.Value = null;
    Tax.Value = null;
    Total.Value = null;
    Items.DeleteAllRows();
    ResultInfo.Text = "";
    PleasanterLink.IsVisible = false;
}

void ClearButton_OnClick()
{
    Clear();
}

// AI 取込完了: 明細から金額を補完し、請求書の合計欄と突き合わせる (値は AI が読んだものを残し、食い違いだけ知らせる)
void Analyzer_DataImportCompleted()
{
    // 取引先: 候補と一致しなかったとき (「株式会社 東和機工」など) は原文から法人格・空白を除いて候補に寄せる (候補は Supplier の Candidates と同じ)
    if (string.IsNullOrEmpty(Supplier.Value) && !string.IsNullOrEmpty(SupplierRaw.Value))
    {
        var raw = SupplierRaw.Value.Replace("株式会社", "").Replace("(株)", "").Replace("（株）", "").Replace("有限会社", "").Replace(" ", "").Replace("　", "");
        foreach (var candidate in new[] { "東和機工", "三共ベアリング", "日進電機", "アサヒ油圧" })
        {
            if (raw.Contains(candidate) || candidate.Contains(raw))
            {
                Supplier.Value = candidate;
                break;
            }
        }
    }
    decimal lineSum = 0;
    foreach (var row in Items.Rows)
    {
        if (row.Amount.Value == null && row.Quantity.Value != null && row.UnitPrice.Value != null)
        {
            row.Amount.Value = (decimal)row.Quantity.Value * (decimal)row.UnitPrice.Value;
        }
        lineSum += row.Amount.Value ?? 0;
    }
    if (Subtotal.Value == null && Items.Rows.Count > 0) Subtotal.Value = lineSum;
    if (Tax.Value == null && Subtotal.Value != null) Tax.Value = Math.Floor((decimal)Subtotal.Value / 10);
    if (Total.Value == null && Subtotal.Value != null) Total.Value = (decimal)Subtotal.Value + (Tax.Value ?? 0);
    ResultInfo.Text = "";
    PleasanterLink.IsVisible = false;

    if (Items.Rows.Count > 0 && Subtotal.Value != null && lineSum != (decimal)Subtotal.Value)
    {
        Toaster.Warn("明細の金額合計 (" + lineSum.ToString("#,##0") + " 円) と小計 (" + ((decimal)Subtotal.Value).ToString("#,##0") + " 円) が一致しません。明細を確認してください");
    }
    else
    {
        Toaster.Info("AI 取込が完了しました。内容を確認して［Pleasanter に登録］してください");
    }
}

// 明細を手で直したら金額と合計を再計算
void Items_OnDataChanged()
{
    decimal subtotal = 0;
    foreach (var row in Items.Rows)
    {
        if (row.Quantity.Value != null && row.UnitPrice.Value != null)
        {
            row.Amount.Value = (decimal)row.Quantity.Value * (decimal)row.UnitPrice.Value;
        }
        subtotal += row.Amount.Value ?? 0;
    }
    Subtotal.Value = subtotal;
    Tax.Value = Math.Floor(subtotal / 10);
    Total.Value = subtotal + (Tax.Value ?? 0);
}

DateTime? ToDateTime(DateOnly? d)
{
    if (d == null) return null;
    return ((DateOnly)d).ToDateTime(TimeOnly.MinValue);
}

string JsonText(string s)
{
    if (s == null) return "\"\"";
    return "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "").Replace("\n", "\\n") + "\"";
}

// [Pleasanter に登録] → 請求書 + 明細を 1 トランザクションで追加
void SaveButton_OnClick()
{
    if (string.IsNullOrEmpty(InvoiceNo.Value) || string.IsNullOrEmpty(Supplier.Value) || string.IsNullOrEmpty(Title.Value) || InvoiceDate.Value == null)
    {
        Toaster.Warn("請求書番号・取引先・件名・請求日を入力してください");
        return;
    }
    var json = "[";
    var first = true;
    foreach (var row in Items.Rows)
    {
        if (string.IsNullOrEmpty(row.Description.Value)) continue;
        if (!first) json += ",";
        first = false;
        json += "{\"description\":" + JsonText(row.Description.Value)
              + ",\"quantity\":" + (row.Quantity.Value ?? 0)
              + ",\"unit\":" + JsonText(row.Unit.Value)
              + ",\"unit_price\":" + (row.UnitPrice.Value ?? 0)
              + ",\"amount\":" + (row.Amount.Value ?? 0)
              + ",\"note\":" + JsonText(row.Note.Value) + "}";
    }
    json += "]";

    using var scope = LoadingService.StartLoading(300);
    var repo = new PleasanterInvoiceRepository();
    repo.InvoiceNo.Value = InvoiceNo.Value;
    repo.Title.Value = Title.Value;
    repo.Supplier.Value = Supplier.Value;
    repo.Owner.Value = Owner.Value ?? "";
    repo.InvoiceDate.Value = ToDateTime(InvoiceDate.Value);
    repo.DueDate.Value = ToDateTime(DueDate.Value);
    repo.Subtotal.Value = Subtotal.Value;
    repo.Tax.Value = Tax.Value;
    repo.Total.Value = Total.Value;
    repo.Note.Value = Note.Value ?? "";
    repo.SourceFile.Value = "CLB 請求書 AI 取込";
    repo.LinesJson.Value = json;
    repo.LoginId.Value = CurrentUser.ユーザー識別名.Value;
    if (repo.Submit() != true)
    {
        Toaster.Error("Pleasanter への登録に失敗しました");
        return;
    }

    // 登録した請求書の ResultId を請求書番号から引いて、Pleasanter のレコード画面へのリンクを出す
    var searcher = new ModuleSearcher<PleasanterInvoice>();
    searcher.AddEquals(e => e.InvoiceNo.Value, InvoiceNo.Value);
    searcher.OrderByDescending(e => e.Id);
    var saved = searcher.ExecuteFirstOrDefault();
    var lineCount = Items.Rows.Count;
    if (saved != null)
    {
        ResultInfo.Text = "Pleasanter に登録しました: 請求書 " + InvoiceNo.Value + " (ResultId " + saved.Id.Value + ") / 明細 " + lineCount + " 行";
        PleasanterLink.SetUrl("http://localhost:59803/items/" + saved.Id.Value);
        PleasanterLink.IsVisible = true;
    }
    else
    {
        ResultInfo.Text = "Pleasanter に登録しました: 請求書 " + InvoiceNo.Value + " / 明細 " + lineCount + " 行";
    }
    Toaster.Success("Pleasanter の「請求書」「請求明細」に登録しました (明細 " + lineCount + " 行)");
}
