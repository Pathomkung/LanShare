using System.Globalization;

namespace LanShare;

internal sealed class DisplayLanguage
{
    internal static DisplayLanguage Thai { get; } = new("th-TH");
    internal static DisplayLanguage English { get; } = new("en-US");

    private DisplayLanguage(string culture) => Culture = CultureInfo.GetCultureInfo(culture);

    internal CultureInfo Culture { get; }
    internal string Code => Culture.TwoLetterISOLanguageName;
    internal string ShortCode => Code.ToUpperInvariant();
    internal DisplayLanguage Other => this == Thai ? English : Thai;
    internal string SwitchHint => Text("สลับเป็นภาษาอังกฤษ (English)", "Switch to Thai (ไทย)");

    internal static DisplayLanguage? FromCode(string? code) => code switch
    {
        "th" => Thai,
        "en" => English,
        _ => null
    };

    internal string Text(string thai, string english) => this == Thai ? thai : english;
}
