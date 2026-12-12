namespace ChefBot.Recipes.Extensions;

/// <summary>Comparing recipe page addresses, as recipes and staged recipes keep them.</summary>
internal static class PageAddressExtensions
{
    /// <summary>A page address as recipes keep it: absolute, without a <c>#fragment</c>.</summary>
    public static string ToSourceAddress(this Uri url) => url.GetLeftPart(UriPartial.Query);

    /// <summary>Whether two page addresses are the same page, ignoring case and a leading www. in the host, and a trailing slash.</summary>
    public static bool IsSamePageAs(this string? first, string? second) =>
        Uri.TryCreate(first, UriKind.Absolute, out var a) && Uri.TryCreate(second, UriKind.Absolute, out var b)
        && string.Equals(Normal(a), Normal(b), StringComparison.Ordinal);

    private static string Normal(Uri url) =>
        $"{(url.Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? url.Host[4..] : url.Host).ToLowerInvariant()}{url.AbsolutePath.TrimEnd('/')}{url.Query}";
}
