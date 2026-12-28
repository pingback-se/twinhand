using System.Globalization;

namespace Twinhand
{
    // Svenska på svenska datorer, annars engelska.
    public static class Sprak
    {
        public static bool Svenska = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "sv";
        public static string S(string sv, string en) { return Svenska ? sv : en; }
        public const string Namn = "Twinhand";
        public const string Filandelse = ".twinhand";
        public const string Version = "1.5.0";
    }
}