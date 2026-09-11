// 設備管理マップ
// 参照: クエリモジュール PleasanterEquipment / PleasanterInspection (Pleasanter の Results を SELECT)
// 更新: リポジトリモジュール PleasanterEquipmentRepository / PleasanterInspectionRepository (SQL 実行フィールドを Submit で実行)
// この画面自身は SQL を持たない。

void OnAfterInitialization()
{
    SelectedId.Value = "-";   // 未選択 (点検履歴を空にする)
    Inspections.Reload();
    ApplyFilter();
}

void FilterFactory_OnDataChanged() { ApplyFilter(); }
void FilterStatus_OnDataChanged() { ApplyFilter(); }
void FilterOwner_OnDataChanged() { ApplyFilter(); }

// 画面上部のフィルタ (工場 / 状態 / 担当者) を ModuleSearcher の条件にする
var CreateFilterSearcher()
{
    var s = new ModuleSearcher<PleasanterEquipment>();
    var factory = FilterFactory.Value ?? "";
    var status = FilterStatus.Value ?? "";
    var owner = FilterOwner.Value ?? "";
    if (factory != "") s.AddEquals(e => e.Location.Value, factory);
    if (status != "") s.AddEquals(e => e.Status.Value, status);
    if (owner != "") s.AddEquals(e => e.Owner.Value, owner);
    return s;
}

// フィルタをマップ・サマリーに反映する
void ApplyFilter()
{
    Map.SetAdditionalCondition(CreateFilterSearcher());
    Map.Reload();
    UpdateSummary();
}

// 状態別の件数 (フィルタ後)
void UpdateSummary()
{
    var searcher = CreateFilterSearcher();
    var rows = searcher.Execute();
    var normal = 0;
    var needs = 0;
    var failure = 0;
    var stopped = 0;
    foreach (var eq in rows)
    {
        var st = eq.Status.Value ?? "";
        if (st == EquipmentStatus.Normal) normal++;
        else if (st == EquipmentStatus.NeedsInspection) needs++;
        else if (st == EquipmentStatus.Failure) failure++;
        else if (st == EquipmentStatus.Stopped) stopped++;
    }
    SummaryNormal.Text = "正常 " + normal;
    SummaryNeeds.Text = "要点検 " + needs;
    SummaryFailure.Text = "故障 " + failure;
    SummaryStopped.Text = "停止中 " + stopped;
}

// マップのマーカークリック → 設備情報と点検履歴を表示
void Map_OnClickMarker(string id)
{
    ShowEquipment(id);
}

// 選択された設備を Pleasanter から読み直して表示する
void ShowEquipment(string id)
{
    if (string.IsNullOrEmpty(id)) return;
    var searcher = new ModuleSearcher<PleasanterEquipment>();
    searcher.AddEquals(e => e.Id.Value, id);
    var eq = searcher.ExecuteFirstOrDefault();
    if (eq == null)
    {
        Toaster.Warn("設備が見つかりません (Pleasanter 側で削除された可能性があります)");
        return;
    }
    SelectedId.Value = id;
    DetailTitle.Text = eq.Code.Value + "  " + eq.Name.Value;
    DetailType.Text = eq.Type.Value ?? "-";
    DetailOwner.Text = eq.Owner.Value ?? "-";
    DetailLocation.Text = eq.Location.Value ?? "-";
    DetailLastInspected.Text = eq.LastInspected.Value == null ? "-" : eq.LastInspected.Value.ToString("yyyy/MM/dd");
    var updated = eq.UpdatedTime.Value == null ? "-" : eq.UpdatedTime.Value.ToString("yyyy/MM/dd HH:mm");
    DetailUpdated.Text = updated + "  " + (eq.UpdatorName.Value ?? "") + "  (Ver " + eq.Ver.Value + ")";
    EditStatus.Value = eq.Status.Value;
    EditTemperature.Value = eq.Temperature.Value;
    EditNote.Value = eq.Note.Value;
    Inspections.Reload();
}

// [更新] → リポジトリ経由で Pleasanter の設備台帳を更新
void UpdateButton_OnClick()
{
    if (SelectedId.Value == "-" || string.IsNullOrEmpty(SelectedId.Value))
    {
        Toaster.Warn("設備を選択してください");
        return;
    }
    if (string.IsNullOrEmpty(EditStatus.Value))
    {
        Toaster.Warn("状態を選択してください");
        return;
    }
    using var scope = LoadingService.StartLoading(300);
    var repo = new PleasanterEquipmentRepository();
    repo.TargetId.Value = SelectedId.Value;
    repo.NewStatus.Value = EditStatus.Value;
    repo.NewTemperature.Value = EditTemperature.Value;
    repo.NewNote.Value = EditNote.Value;
    repo.LoginId.Value = CurrentUser.ユーザー識別名.Value;
    var ok = repo.Submit();
    if (ok != true)
    {
        Toaster.Error("Pleasanter の設備台帳を更新できませんでした");
        return;
    }
    Toaster.Success("Pleasanter の設備台帳を更新しました");
    ShowEquipment(SelectedId.Value);
    ApplyFilter();
}

// [+ 点検登録] → ダイアログで入力 → リポジトリ経由で Pleasanter の点検履歴に追加
void AddInspectionButton_OnClick()
{
    if (SelectedId.Value == "-" || string.IsNullOrEmpty(SelectedId.Value))
    {
        Toaster.Warn("設備を選択してください");
        return;
    }
    var dlg = new InspectionEntry(ModuleLayoutType.Detail);
    dlg.DialogTitle = "点検登録: " + DetailTitle.Text;
    dlg.InspectedAt.Value = DateTime.Now;
    dlg.Inspector.Value = DetailOwner.Text;
    dlg.Temperature.Value = EditTemperature.Value;
    if (dlg.ShowDialog(new PrimaryButton("登録", true), new SecondaryButton("キャンセル")) != "登録") return;
    if (dlg.InspectedAt.Value == null || string.IsNullOrEmpty(dlg.Result.Value))
    {
        Toaster.Warn("点検日時と結果は必須です");
        return;
    }
    using var scope = LoadingService.StartLoading(300);
    var repo = new PleasanterInspectionRepository();
    repo.EquipmentId.Value = SelectedId.Value;
    repo.InspectedAt.Value = dlg.InspectedAt.Value;
    repo.Inspector.Value = dlg.Inspector.Value;
    repo.Result.Value = dlg.Result.Value;
    repo.Temperature.Value = dlg.Temperature.Value;
    repo.Comment.Value = dlg.Comment.Value;
    repo.LoginId.Value = CurrentUser.ユーザー識別名.Value;
    var ok = repo.Submit();
    if (ok != true)
    {
        Toaster.Error("Pleasanter の点検履歴に登録できませんでした");
        return;
    }
    Toaster.Success("Pleasanter の点検履歴に登録しました");
    ShowEquipment(SelectedId.Value);
    ApplyFilter();
}
