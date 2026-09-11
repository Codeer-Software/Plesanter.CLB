// 発注明細の 1 行 (メモリ上)。部品を選ぶと部品マスタ (PleasanterPart) から品番・単位・在庫・単価を引いて金額を計算する。

void Part_OnDataChanged()
{
    if (string.IsNullOrEmpty(Part.Value))
    {
        PartCode.Value = "";
        PartName.Value = "";
        Unit.Value = "";
        Stock.Value = null;
        Recalc();
        return;
    }
    var searcher = new ModuleSearcher<PleasanterPart>();
    searcher.AddEquals(e => e.Id.Value, Part.Value);
    var part = searcher.ExecuteFirstOrDefault();
    if (part == null) return;
    PartCode.Value = part.Code.Value;
    PartName.Value = part.Name.Value;
    Unit.Value = part.Unit.Value;
    Stock.Value = part.Stock.Value;
    UnitPrice.Value = part.UnitPrice.Value;
    if (Quantity.Value == null || Quantity.Value == 0) Quantity.Value = 1;
    Recalc();
}

void Quantity_OnDataChanged() { Recalc(); }
void UnitPrice_OnDataChanged() { Recalc(); }

void Recalc()
{
    Amount.Value = (Quantity.Value ?? 0) * (UnitPrice.Value ?? 0);
}
