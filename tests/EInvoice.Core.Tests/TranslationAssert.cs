using System.Collections;
using System.Globalization;
using System.Resources;
using System.Text.RegularExpressions;

namespace EInvoice.Tests;

/// <summary>Checks that the English and German texts belong together.</summary>
internal static class TranslationAssert
{
    public static void IsComplete(ResourceManager resources)
    {
        var english = Texts(resources, CultureInfo.InvariantCulture);
        var german = Texts(resources, CultureInfo.GetCultureInfo("de"));

        Assert.Equal(english.Keys.Order(), german.Keys.Order());
        Assert.All(english, text => Assert.Equal(Placeholders(text.Value), Placeholders(german[text.Key])));
    }

    private static Dictionary<string, string> Texts(ResourceManager resources, CultureInfo culture) =>
        resources.GetResourceSet(culture, createIfNotExists: true, tryParents: false)!
            .Cast<DictionaryEntry>()
            .ToDictionary(e => (string)e.Key, e => (string)e.Value!);

    private static IEnumerable<string> Placeholders(string text) => Regex.Matches(text, @"\{\d\}").Select(m => m.Value).Distinct().Order();
}
