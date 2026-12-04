namespace StockFisch.Api.Parts;

/// <summary>
/// Natural order for article numbers: a run of ASCII digits compares by its number value, letters compare
/// ignoring case, and other characters compare by character code. Other characters come before digits,
/// digits before letters. Values equal this way are ordered by string.CompareOrdinal.
/// </summary>
public sealed class NaturalArticleNumberComparer : IComparer<string>
{
    public static readonly NaturalArticleNumberComparer Instance = new();

    private enum TokenClass { Other = 0, Digits = 1, Letter = 2 }

    public int Compare(string? x, string? y)
    {
        if (ReferenceEquals(x, y)) return 0;
        if (x is null) return -1;
        if (y is null) return 1;

        int i = 0, j = 0;
        while (i < x.Length && j < y.Length)
        {
            var (classX, startX, endX) = NextToken(x, i);
            var (classY, startY, endY) = NextToken(y, j);

            int result;
            if (classX != classY)
            {
                result = classX.CompareTo(classY);
            }
            else if (classX == TokenClass.Digits)
            {
                result = CompareDigitRuns(x.AsSpan(startX, endX - startX), y.AsSpan(startY, endY - startY));
            }
            else if (classX == TokenClass.Letter)
            {
                result = char.ToUpperInvariant(x[startX]).CompareTo(char.ToUpperInvariant(y[startY]));
            }
            else
            {
                result = x[startX].CompareTo(y[startY]);
            }

            if (result != 0) return result;
            i = endX;
            j = endY;
        }

        // All tokens so far equal: the value with fewer tokens comes first.
        bool xDone = i >= x.Length, yDone = j >= y.Length;
        if (xDone && !yDone) return -1;
        if (!xDone && yDone) return 1;

        return Math.Sign(string.CompareOrdinal(x, y));
    }

    private static (TokenClass Class, int Start, int End) NextToken(string s, int start)
    {
        var c = s[start];
        if (IsAsciiDigit(c))
        {
            var end = start + 1;
            while (end < s.Length && IsAsciiDigit(s[end])) end++;
            return (TokenClass.Digits, start, end);
        }
        return (char.IsLetter(c) ? TokenClass.Letter : TokenClass.Other, start, start + 1);
    }

    private static bool IsAsciiDigit(char c) => c is >= '0' and <= '9';

    private static int CompareDigitRuns(ReadOnlySpan<char> a, ReadOnlySpan<char> b)
    {
        a = a.TrimStart('0');
        b = b.TrimStart('0');
        if (a.Length != b.Length) return a.Length.CompareTo(b.Length);
        return Math.Sign(a.SequenceCompareTo(b));
    }
}
