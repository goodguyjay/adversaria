namespace Adversaria.Core.Catalog;

/// <summary>ISBN detection and normalization.</summary>
public static class Isbn
{
    /// <summary>
    /// Recognizes an ISBN-10 or ISBN-13 (hyphens and spaces allowed, checksum verified) and returns
    /// it as a normalized ISBN-13.
    /// </summary>
    public static bool TryNormalize(string? text, out string isbn13)
    {
        isbn13 = "";
        if (string.IsNullOrWhiteSpace(text))
            return false;

        var digits = new string(
            text.Where(c => c is not ('-' or ' ')).ToArray()
        ).ToUpperInvariant();
        if (digits.Length == 13 && digits.All(char.IsAsciiDigit) && Isbn13Valid(digits))
        {
            isbn13 = digits;
            return true;
        }

        if (digits.Length == 10 && Isbn10Valid(digits))
        {
            var body = "978" + digits[..9];
            isbn13 = body + Isbn13CheckDigit(body);
            return true;
        }

        return false;
    }

    /// <summary>Returns whether a 13-digit string has a correct check digit.</summary>
    private static bool Isbn13Valid(string digits) => Isbn13CheckDigit(digits[..12]) == digits[12];

    /// <summary>Computes the ISBN-13 check digit for the first twelve digits.</summary>
    private static char Isbn13CheckDigit(string first12)
    {
        var sum = 0;
        for (var i = 0; i < 12; i++)
            sum += (first12[i] - '0') * (i % 2 == 0 ? 1 : 3);

        return (char)('0' + (10 - sum % 10) % 10);
    }

    /// <summary>Returns whether a 10-character string is a valid ISBN-10 (check digit may be X).</summary>
    private static bool Isbn10Valid(string text)
    {
        var sum = 0;
        for (var i = 0; i < 10; i++)
        {
            int value;
            if (text[i] == 'X' && i == 9)
                value = 10;
            else if (char.IsAsciiDigit(text[i]))
                value = text[i] - '0';
            else
                return false;

            sum += value * (10 - i);
        }

        return sum % 11 == 0;
    }
}
