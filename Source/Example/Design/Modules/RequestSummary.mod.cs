//依頼の金額を 案件 × 状況 でまとめる。2 つ目の軸 (状況) を列にする (Show の第 2 引数 = 行にする軸の数)
void DetailLayoutDesign_OnAfterInitialization()
{
    var agg = new ModuleAggregator<Request>();
    agg.GroupBy(e => e.Project);
    agg.GroupBy(e => e.Status);
    var amount = agg.Sum(e => e.Amount);
    agg.OrderByMeasureDescending(amount);
    Amounts.Show(agg, 1);
}
