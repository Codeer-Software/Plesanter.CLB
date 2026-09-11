// 発注一覧 (Pleasanter の「発注」サイトをクエリモジュール PleasanterOrder で参照)。行の [開く] ボタン (PleasanterOrder 側) で発注入力へ。

void StatusFilter_OnDataChanged()
{
    var searcher = new ModuleSearcher<PleasanterOrder>();
    if (!string.IsNullOrEmpty(StatusFilter.Value)) searcher.AddEquals(e => e.Status.Value, StatusFilter.Value);
    Orders.SetAdditionalCondition(searcher);
    Orders.Reload();
}

void NewButton_OnClick()
{
    NavigationService.NavigateTo(NavigationService.GetModuleUrl("OrderEdit"));
}
