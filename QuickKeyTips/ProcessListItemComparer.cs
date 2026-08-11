using System;
using System.Collections;
using System.Windows.Forms;

namespace QuickKeyTips;

public sealed class ProcessListItemComparer : IComparer
{
    public const int ColumnCount = 2;

    public ProcessListItemComparer(int columnIndex, SortOrder direction)
    {
        if (columnIndex < 0 || columnIndex >= ColumnCount)
        {
            throw new ArgumentOutOfRangeException(nameof(columnIndex));
        }

        if (direction is not SortOrder.Ascending and not SortOrder.Descending)
        {
            throw new ArgumentOutOfRangeException(nameof(direction));
        }

        ColumnIndex = columnIndex;
        Direction = direction;
    }

    public int ColumnIndex { get; }

    public SortOrder Direction { get; }

    public int Compare(object? x, object? y)
    {
        if (ReferenceEquals(x, y))
        {
            return 0;
        }

        if (x is not ListViewItem left)
        {
            return Direction == SortOrder.Ascending ? -1 : 1;
        }

        if (y is not ListViewItem right)
        {
            return Direction == SortOrder.Ascending ? 1 : -1;
        }

        string leftText = GetText(left, ColumnIndex);
        string rightText = GetText(right, ColumnIndex);
        int result = StringComparer.CurrentCultureIgnoreCase.Compare(leftText, rightText);
        if (result == 0 && ColumnIndex != 0)
        {
            result = StringComparer.CurrentCultureIgnoreCase.Compare(left.Text, right.Text);
        }

        return Direction == SortOrder.Descending ? -result : result;
    }

    private static string GetText(ListViewItem item, int columnIndex)
    {
        return columnIndex < item.SubItems.Count
            ? item.SubItems[columnIndex].Text
            : string.Empty;
    }
}
