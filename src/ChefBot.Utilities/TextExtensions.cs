using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ChefBot.Utilities;

/// <summary>Puts free text, sign-in names and web addresses into one comparable form.</summary>
public static class TextExtensions
{
    private static readonly Regex NonAlphanumeric = new("[^a-z0-9]+", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>
    /// Lower-cases, strips accents and punctuation, and collapses whitespace,
    /// so "Jalapeño, diced" and "jalapeno diced" compare equal.
    /// </summary>
    public static string NormalizeText(this string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        var decomposed = text.ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(character);
            }
        }

        return NonAlphanumeric.Replace(builder.ToString(), " ").Trim();
    }

    /// <summary>Sign-in names are compared trimmed and lower-case.</summary>
    public static string NormalizeUsername(this string? username) => (username ?? string.Empty).Trim().ToLowerInvariant();

    /// <summary>True for an absolute http or https address.</summary>
    public static bool IsHttpAddress(this string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}
