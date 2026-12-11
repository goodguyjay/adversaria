using System.Security.Cryptography;

namespace Adversaria.Core.Storage;

/// <summary>Generates the short prefixed ids used for books, annotations and replies.</summary>
public static class Ids
{
    private const string Alphabet = "0123456789abcdefghijklmnopqrstuvwxyz";
    private const int RandomLength = 10;

    /// <summary>Creates a new book id such as <c>b_01h8x3n9k2</c>.</summary>
    public static string NewBookId() => New("b_");

    /// <summary>Creates a new annotation id such as <c>a_01h8x3nak7</c>.</summary>
    public static string NewAnnotationId() => New("a_");

    /// <summary>Creates a new reply id such as <c>r_01h8x3nb01</c>.</summary>
    public static string NewReplyId() => New("r_");

    /// <summary>Returns the prefix followed by a random lowercase base-36 suffix.</summary>
    private static string New(string prefix)
    {
        Span<char> suffix = stackalloc char[RandomLength];
        for (var i = 0; i < suffix.Length; i++)
            suffix[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];

        return prefix + new string(suffix);
    }
}
