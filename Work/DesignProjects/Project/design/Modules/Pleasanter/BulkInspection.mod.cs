// 点検一括入力
// 工場を選ぶと設備台帳 (PleasanterEquipment) の設備が行モジュール BulkInspectionRow として並ぶ。
// [Pleasanter に登録] で対象行ごとに PleasanterInspectionRepository.Submit() (点検履歴に追加 + 設備台帳の最終点検日/温度を更新)。
// 結果が「異常」の設備は PleasanterEquipmentRepository で状態を「要点検」にする。

void OnAfterInitialization()
{
    InspectedAt.Value = DateTime.Now;
    Location.Value = Factory.Factory1;
    LoadRows();
}

void Location_OnDataChanged() { LoadRows(); }
void Items_OnDataChanged() { UpdateSummary(); }

// 選んだ工場の設備を Pleasanter から読んで行を作る (前回値を既定値に入れる)
void LoadRows()
{
    Items.DeleteAllRows();
    if (!string.IsNullOrEmpty(Location.Value))
    {
        var searcher = new ModuleSearcher<PleasanterEquipment>();
        searcher.AddEquals(e => e.Location.Value, Location.Value);
        foreach (var eq in searcher.Execute())
        {
            var row = new BulkInspectionRow();
            row.Target.Value = eq.Status.Value != EquipmentStatus.Stopped;   // 停止中の設備は既定で対象外
            row.EquipmentId.Value = eq.Id.Value;
            row.Note.Value = eq.Note.Value;
            row.Code.Value = eq.Code.Value;
            row.Name.Value = eq.Name.Value;
            row.Type.Value = eq.Type.Value;
            row.StatusText.Value = eq.StatusText.Value;
            row.LastInspected.Value = eq.LastInspected.Value;
            row.LastTemperature.Value = eq.Temperature.Value;
            row.Result.Value = InspectionResult.Normal;
            row.Temperature.Value = eq.Temperature.Value;
            Items.AddRow(row);
        }
    }
    UpdateSummary();
}

void UpdateSummary()
{
    var target = 0;
    var caution = 0;
    var abnormal = 0;
    foreach (var row in Items.Rows)
    {
        if (row.Target.Value != true) continue;
        target++;
        if (row.Result.Value == InspectionResult.Caution) caution++;
        else if (row.Result.Value == InspectionResult.Abnormal) abnormal++;
    }
    Summary.Text = "対象 " + target + " 台　（注意 " + caution + " / 異常 " + abnormal + "）";
}

void SetAllNormalButton_OnClick()
{
    foreach (var row in Items.Rows)
    {
        if (row.Target.Value == true) row.Result.Value = InspectionResult.Normal;
    }
    UpdateSummary();
}

void RegisterButton_OnClick()
{
    if (string.IsNullOrEmpty(Location.Value) || InspectedAt.Value == null || string.IsNullOrEmpty(Inspector.Value))
    {
        Toaster.Warn("工場・点検日時・点検者を入力してください");
        return;
    }
    var targets = 0;
    foreach (var row in Items.Rows)
    {
        if (row.Target.Value != true) continue;
        targets++;
        if (string.IsNullOrEmpty(row.Result.Value))
        {
            Toaster.Warn(row.Code.Value + " の結果を選んでください");
            return;
        }
        if (row.Result.Value == InspectionResult.Abnormal && string.IsNullOrEmpty(row.Comment.Value))
        {
            Toaster.Warn(row.Code.Value + " は「異常」なのでコメントを入力してください");
            return;
        }
    }
    if (targets == 0)
    {
        Toaster.Warn("対象の設備がありません");
        return;
    }

    using var scope = LoadingService.StartLoading(300);
    var ok = 0;
    var failed = 0;
    var loginId = CurrentUser.ユーザー識別名.Value;
    foreach (var row in Items.Rows)
    {
        if (row.Target.Value != true) continue;
        var repo = new PleasanterInspectionRepository();
        repo.EquipmentId.Value = row.EquipmentId.Value;
        repo.InspectedAt.Value = InspectedAt.Value;
        repo.Inspector.Value = Inspector.Value;
        repo.Result.Value = row.Result.Value;
        repo.Temperature.Value = row.Temperature.Value;
        repo.Comment.Value = row.Comment.Value;
        repo.LoginId.Value = loginId;
        if (repo.Submit() != true)
        {
            failed++;
            continue;
        }
        ok++;
        if (row.Result.Value == InspectionResult.Abnormal)
        {
            // 異常 → 設備台帳の状態を「要点検」に (故障/停止中はそのまま)
            var status = row.StatusText.Value;
            if (status == "正常" || status == "要点検")
            {
                var eqRepo = new PleasanterEquipmentRepository();
                eqRepo.TargetId.Value = row.EquipmentId.Value;
                eqRepo.NewStatus.Value = EquipmentStatus.NeedsInspection;
                eqRepo.NewTemperature.Value = row.Temperature.Value;
                eqRepo.NewNote.Value = row.Note.Value;
                eqRepo.LoginId.Value = loginId;
                eqRepo.Submit();
            }
        }
    }
    if (failed > 0) Toaster.Error(failed + " 件の登録に失敗しました（成功 " + ok + " 件）");
    else Toaster.Success(ok + " 件を Pleasanter の点検履歴に登録しました");
    LoadRows();
}
