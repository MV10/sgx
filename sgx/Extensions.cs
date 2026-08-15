namespace sgx;

public static class Extensions
{
    // String-conversion helper: parse an enum by name, case-insensitive,
    // returning the supplied default if the text is not a valid member.
    public static T ToEnum<T>(this string? textValue, T defaultValue)
        where T : struct, Enum
        => Enum.TryParse<T>(textValue, true, out var parsed) && Enum.IsDefined(parsed)
            ? parsed
            : defaultValue;

    // String-conversion helper
    public static int ToInt32(this string? textValue, int defaultValue)
        => int.TryParse(textValue, out var parsed) ? parsed : defaultValue;

    // String-conversion helper
    public static double ToDouble(this string? textValue, double defaultValue)
        => double.TryParse(textValue, out var parsed) ? parsed : defaultValue;

    // True when a list entry is a directory wildcard (path ending in '*').
    public static bool IsWildcardPath(this string pathname)
        => pathname.EndsWith('*');
}
