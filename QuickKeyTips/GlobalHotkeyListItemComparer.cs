using System;
using System.Collections;
using System.Globalization;
using System.Windows.Forms;

namespace QuickKeyTips;

public sealed class GlobalHotkeyListItemComparer : IComparer
{
    public const int ColumnCount = 6;

    public GlobalHotkeyListItemComparer(int columnIndex, SortOrder direction)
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

        int result = ColumnIndex switch
        {
            2 or 3 => CompareNumber(GetText(left, ColumnIndex), GetText(right, ColumnIndex), false),
            4 => CompareNumber(GetText(left, ColumnIndex), GetText(right, ColumnIndex), true),
            _ => StringComparer.CurrentCultureIgnoreCase.Compare(
                GetText(left, ColumnIndex),
                GetText(right, ColumnIndex))
        };
        if (result == 0 && ColumnIndex != 0)
        {
            result = StringComparer.CurrentCultureIgnoreCase.Compare(left.Text, right.Text);
        }

        return Direction == SortOrder.Descending ? -result : result;
    }

    private static int CompareNumber(string left, string right, bool hexadecimal)
    {
        bool leftValid = TryParseNumber(left, hexadecimal, out ulong leftValue);
        bool rightValid = TryParseNumber(right, hexadecimal, out ulong rightValue);
        if (leftValid && rightValid)
        {
            return leftValue.CompareTo(rightValue);
        }

        if (leftValid != rightValid)
        {
            return leftValid ? 1 : -1;
        }

        return StringComparer.OrdinalIgnoreCase.Compare(left, right);
    }

    private static bool TryParseNumber(string text, bool hexadecimal, out ulong value)
    {
        if (hexadecimal && text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            return ulong.TryParse(
                text.AsSpan(2),
                NumberStyles.AllowHexSpecifier,
                CultureInfo.InvariantCulture,
                out value);
        }

        return ulong.TryParse(
            text,
            NumberStyles.None,
            CultureInfo.InvariantCulture,
            out value);
    }

    private static string GetText(ListViewItem item, int columnIndex)
    {
        return columnIndex < item.SubItems.Count
            ? item.SubItems[columnIndex].Text
            : string.Empty;
    }
}
