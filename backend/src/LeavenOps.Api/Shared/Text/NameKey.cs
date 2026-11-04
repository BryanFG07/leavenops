using System.Globalization;
using System.Text;

namespace LeavenOps.Api.Shared.Text;

// Catalog names are unique ignoring case, accents and repeated spaces:
// "Azúcar  Estándar" and "azucar estandar" share the same key.
public static class NameKey
{
    public static string Clean(string? value) =>
        string.Join(' ', (value ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    public static string From(string? value)
    {
        var decomposed = Clean(value).ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(c);
            }
        }
        return builder.ToString().Normalize(NormalizationForm.FormC);
    }
}
