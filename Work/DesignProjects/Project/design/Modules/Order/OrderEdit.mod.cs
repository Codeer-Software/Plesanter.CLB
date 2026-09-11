// 発注入力 (ヘッダ + 明細を 1 画面で編集し、1 回の保存で Pleasanter の「発注」「発注明細」に書く)
// 参照: PleasanterOrder / PleasanterOrderLine / PleasanterPart (クエリモジュール)
// 更新: PleasanterOrderRepository (SaveOrderHeader + SaveOrderLines を同一トランザクションで実行)
// URL: /Main/OrderEdit?id=<発注の ResultId>  (id なしなら新規)

void OnAfterInitialization()
{
    var query = NavigationService.GetUniqueQueryParameters();
    if (query.ContainsKey("id") && !string.IsNullOrEmpty(query["id"]))
    {
        Load(query["id"]);
    }
    else
    {
        NewOrder();
    }
}

void NewOrder()
{
    OrderId.Value = "";
    OrderNo.Value = "PO-" + DateTime.Now.ToString("yyyyMMdd-HHmm");
    Status.Value = OrderStatus.Draft;
    OrderDate.Value = DateOnly.FromDateTime(DateTime.Today);
    DueDate.Value = DateOnly.FromDateTime(DateTime.Today.AddDays(14));
    Title.Value = "";
    Supplier.Value = "";
    Owner.Value = "";
    Note.Value = "";
    Items.DeleteAllRows();
    Recalc();
    UpdatedInfo.Text = "新規 (まだ Pleasanter には保存されていません)";
}

// 既存の発注を Pleasanter から読み込む
void Load(string id)
{
    var searcher = new ModuleSearcher<PleasanterOrder>();
    searcher.AddEquals(e => e.Id.Value, id);
    var order = searcher.ExecuteFirstOrDefault();
    if (order == null)
    {
        Toaster.Warn("発注が見つかりません (Pleasanter 側で削除された可能性があります)");
        NewOrder();
        return;
    }
    OrderId.Value = id;
    OrderNo.Value = order.OrderNo.Value;
    Title.Value = order.Title.Value;
    Supplier.Value = order.Supplier.Value;
    Owner.Value = order.Owner.Value;
    Status.Value = order.Status.Value;
    OrderDate.Value = ToDateOnly(order.OrderDate.Value);
    DueDate.Value = ToDateOnly(order.DueDate.Value);
    Note.Value = order.Note.Value;

    Items.DeleteAllRows();
    var lineSearcher = new ModuleSearcher<PleasanterOrderLine>();
    lineSearcher.AddEquals(e => e.OrderId.Value, id);
    foreach (var line in lineSearcher.Execute())
    {
        var row = new OrderLineRow();
        row.LineId.Value = line.Id.Value;
        row.Part.Value = line.PartId.Value;
        row.PartCode.Value = line.PartCode.Value;
        row.PartName.Value = line.PartName.Value;
        row.Unit.Value = line.Unit.Value;
        row.Stock.Value = line.Stock.Value;
        row.Quantity.Value = line.Quantity.Value;
        row.UnitPrice.Value = line.UnitPrice.Value;
        row.Amount.Value = line.Amount.Value;
        row.Note.Value = line.Note.Value;
        Items.AddRow(row);
    }
    Recalc();
    var updated = order.UpdatedTime.Value == null ? "-" : order.UpdatedTime.Value.ToString("yyyy/MM/dd HH:mm");
    UpdatedInfo.Text = "Pleasanter 最終更新: " + updated + "  " + (order.UpdatorName.Value ?? "") + "  (Ver " + order.Ver.Value + ")";
}

void Items_OnDataChanged() { Recalc(); }

// 明細から小計 / 消費税 / 合計を再計算
void Recalc()
{
    decimal subtotal = 0;
    foreach (var row in Items.Rows)
    {
        var amount = (row.Quantity.Value ?? 0) * (row.UnitPrice.Value ?? 0);
        row.Amount.Value = amount;
        subtotal += amount;
    }
    var tax = (long)(subtotal / 10);
    Subtotal.Value = subtotal;
    Tax.Value = tax;
    Total.Value = subtotal + tax;
}

DateOnly? ToDateOnly(DateTime? d)
{
    if (d == null) return null;
    return DateOnly.FromDateTime((DateTime)d);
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

// [Pleasanter に保存] → ヘッダ + 明細を 1 トランザクションで書く
void SaveButton_OnClick()
{
    if (string.IsNullOrEmpty(Title.Value) || string.IsNullOrEmpty(Supplier.Value) || string.IsNullOrEmpty(Owner.Value) || OrderDate.Value == null)
    {
        Toaster.Warn("件名・仕入先・担当者・発注日を入力してください");
        return;
    }
    if (Items.Rows.Count == 0)
    {
        Toaster.Warn("明細を 1 行以上入力してください");
        return;
    }
    Recalc();
    var json = "[";
    var first = true;
    foreach (var row in Items.Rows)
    {
        if (string.IsNullOrEmpty(row.Part.Value))
        {
            Toaster.Warn("部品が選ばれていない明細があります");
            return;
        }
        if ((row.Quantity.Value ?? 0) <= 0)
        {
            Toaster.Warn(row.PartName.Value + " の数量を入力してください");
            return;
        }
        if (!first) json += ",";
        first = false;
        json += "{\"line_id\":" + JsonText(row.LineId.Value ?? "")
              + ",\"part_id\":" + JsonText(row.Part.Value)
              + ",\"quantity\":" + (row.Quantity.Value ?? 0)
              + ",\"unit_price\":" + (row.UnitPrice.Value ?? 0)
              + ",\"amount\":" + (row.Amount.Value ?? 0)
              + ",\"note\":" + JsonText(row.Note.Value) + "}";
    }
    json += "]";

    using var scope = LoadingService.StartLoading(300);
    var repo = new PleasanterOrderRepository();
    repo.OrderId.Value = OrderId.Value ?? "";
    repo.OrderNo.Value = OrderNo.Value;
    repo.Title.Value = Title.Value;
    repo.Supplier.Value = Supplier.Value;
    repo.Owner.Value = Owner.Value;
    repo.Status.Value = Status.Value;
    repo.OrderDate.Value = ToDateTime(OrderDate.Value);
    repo.DueDate.Value = ToDateTime(DueDate.Value);
    repo.Subtotal.Value = Subtotal.Value;
    repo.Tax.Value = Tax.Value;
    repo.Total.Value = Total.Value;
    repo.Note.Value = Note.Value;
    repo.LinesJson.Value = json;
    repo.LoginId.Value = CurrentUser.ユーザー識別名.Value;
    if (repo.Submit() != true)
    {
        Toaster.Error("Pleasanter への保存に失敗しました");
        return;
    }
    Toaster.Success("Pleasanter の「発注」「発注明細」に保存しました (明細 " + Items.Rows.Count + " 行)");

    // 新規なら発注番号から ResultId を引いて、以後は更新モードにする
    if (string.IsNullOrEmpty(OrderId.Value))
    {
        var searcher = new ModuleSearcher<PleasanterOrder>();
        searcher.AddEquals(e => e.OrderNo.Value, OrderNo.Value);
        var saved = searcher.ExecuteFirstOrDefault();
        if (saved != null)
        {
            NavigationService.ReplaceTo(NavigationService.GetModuleUrl("OrderEdit") + "?id=" + saved.Id.Value);
            Load(saved.Id.Value);
            return;
        }
    }
    Load(OrderId.Value);
}
