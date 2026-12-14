namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server
{
    /// <summary>
    /// 条件の構文木 (<see cref="FilterNode"/>) を、読んだ行でメモリで評価する。Sheets API には行を絞る条件が無いので、条件はいつも全部ここで評価する。
    /// </summary>
    static class SheetsFilter
    {
        /// <summary>
        /// 読んだ行 (列名 → .NET の値) で条件を評価する。3 値の論理 (空の値との比較は不明)。
        /// 文字の一致は大文字・小文字を区別し (序数)、部分一致は区別しない。空のセルと "" は null (読んだ時点で null)。
        /// </summary>
        internal static bool? Evaluate(FilterNode node, SheetsTableDefinition definition, Dictionary<string, object?> row)
        {
            switch (node)
            {
                case ConstNode constant:
                    return constant.Value;
                case NotNode not:
                    return !Evaluate(not.Child, definition, row);
                case AndNode and:
                    {
                        bool? result = true;
                        foreach (var child in and.Children)
                        {
                            var value = Evaluate(child, definition, row);
                            if (value == false) return false;
                            if (value == null) result = null;
                        }
                        return result;
                    }
                case OrNode or:
                    {
                        bool? result = false;
                        foreach (var child in or.Children)
                        {
                            var value = Evaluate(child, definition, row);
                            if (value == true) return true;
                            if (value == null) result = null;
                        }
                        return result;
                    }
                case ValuesNode values:
                    return values.Contains(SheetsValues.ToComparable(row.GetValueOrDefault(values.Column)));
                case PredicateNode predicate:
                    return EvaluatePredicate(predicate, definition, row);
                default:
                    throw new InvalidOperationException("Unexpected condition node: " + node.GetType().Name);
            }
        }

        static bool? EvaluatePredicate(PredicateNode predicate, SheetsTableDefinition definition, Dictionary<string, object?> row)
        {
            var column = definition.FindColumn(predicate.Column)!;
            var value = row.GetValueOrDefault(predicate.Column);
            switch (predicate.Operator)
            {
                case PredicateOperator.IsNull:
                    return value == null;
                case PredicateOperator.IsNotNull:
                    return value != null;
            }
            if (value == null || predicate.Value == null) return null;
            if (predicate.Operator == PredicateOperator.Like)
            {
                var text = value as string ?? SheetsValues.KeyText(value);
                var pattern = predicate.Value as string ?? SheetsValues.KeyText(predicate.Value);
                return text.Contains(pattern, StringComparison.OrdinalIgnoreCase);
            }
            //列の型で表せない値との比較は不明にする
            if (!SheetsValues.TryConvert(column.Type, predicate.Value, out var right)) return null;
            var compare = SheetsValues.Compare(value, right);
            return predicate.Operator switch
            {
                PredicateOperator.Equal => compare == 0,
                PredicateOperator.NotEqual => compare != 0,
                PredicateOperator.LessThan => compare < 0,
                PredicateOperator.LessThanOrEqual => compare <= 0,
                PredicateOperator.GreaterThan => compare > 0,
                PredicateOperator.GreaterThanOrEqual => compare >= 0,
                _ => null,
            };
        }
    }
}
