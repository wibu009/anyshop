using System.Collections;

namespace AnyShop.Common.Application.Spreadsheets;

/// <summary>The texts of one row.</summary>
public sealed class SheetRow : IReadOnlyList<string>
{
    private readonly List<string> _cells = [];
    private readonly HashSet<int> _numbers = [];

    public int Count => _cells.Count;

    public string this[int index] => _cells[index];

    /// <summary>
    /// The file has a real number there. Its text has a point before the decimals and nothing between thousands, while in a
    /// text, 1.234 can mean either.
    /// </summary>
    public bool IsNumber(int column) => _numbers.Contains(column);

    public IEnumerator<string> GetEnumerator() => _cells.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    internal void Set(int column, string text, bool isNumber)
    {
        while (_cells.Count <= column)
        {
            _cells.Add("");
        }

        _cells[column] = text;
        if (isNumber)
        {
            _numbers.Add(column);
        }
    }
}
