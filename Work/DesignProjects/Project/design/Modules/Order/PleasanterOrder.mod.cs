// 発注 (クエリモジュール) の行スクリプト。一覧の [開く] ボタンで発注入力へ遷移する。

void OpenButton_OnClick()
{
    NavigationService.NavigateTo(NavigationService.GetModuleUrl("OrderEdit") + "?id=" + Id.Value);
}
