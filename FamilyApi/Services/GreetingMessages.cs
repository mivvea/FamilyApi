using FamilyApi.DataModels;
using System.Net;

namespace FamilyApi.Services
{
    // The wording and look of the holiday emails
    public static class GreetingMessages
    {
        public const string Christmas = "christmas";
        public const string Birthday = "birthday";
        public const string Anniversary = "anniversary";

        public static bool IsKnown(string? kind) => kind is Christmas or Birthday or Anniversary;

        public static (string Subject, string Html) Build(string kind, User user, int year, string siteUrl, string signature, FamilyGroup? group = null, string? note = null)
        {
            var name = WebUtility.HtmlEncode(user.Name);
            var from = WebUtility.HtmlEncode(signature);
            // An optional personal line from whoever sends it
            var noteHtml = string.IsNullOrWhiteSpace(note) ? "" : $"<p style=\"margin:0 0 24px;font-size:17px;font-style:italic;line-height:1.5;\">“{WebUtility.HtmlEncode(note.Trim())}”</p>";
            // The website opens the matching themed video from this link
            var link = $"{siteUrl.TrimEnd('/')}/?theme={kind}&year={year}#/love";

            if (kind == Christmas)
            {
                return ($"Merry Christmas, {user.Name} 🎄", Wrap(
                    "#0f3d2e", "#fff7e6", "#e8c473", "🎄",
                    $"Merry Christmas, {name}!",
                    "Wishing you a warm, quiet and happy Christmas. We put together a little Christmas video of our year, just for you.",
                    link, "Watch our year", from, noteHtml));
            }

            if (kind == Anniversary)
            {
                var years = DateRules.YearsTo(group?.EffectiveAnniversary, year);
                var together = years is > 0 and < 100 ? $"{years} {(years == 1 ? "year" : "years")} together" : "Another year together";
                var where = group == null ? "" : $" in {WebUtility.HtmlEncode(group.Name)}";
                return ("Happy anniversary 💞", Wrap(
                    "#7a1238", "#fff1f3", "#ff8fab", "💞",
                    $"Happy anniversary, {name}!",
                    $"{together}{where}. We made a little video with the moments we kept. Come and relive them.",
                    link, "Watch our year", from, noteHtml));
            }

            var age = DateRules.YearsTo(user.Birthday, year);
            var years = age is > 0 and < 120 ? $" Another year, {age} in total, and we are so glad you are here." : "";
            return ($"Happy birthday, {user.Name} 🎂", Wrap(
                "#5b1a8b", "#fff4fb", "#ffd166", "🎂",
                $"Happy birthday, {name}!",
                $"Today is all about you.{years} We made a birthday video with our favourite moments.",
                link, "Open your birthday video", from, noteHtml));
        }

        private static string Wrap(string background, string ink, string accent, string icon, string headline, string text, string link, string button, string signature, string noteHtml) => $$"""
            <div style="margin:0;padding:24px 12px;background:{{background}};font-family:Georgia,'Times New Roman',serif;">
              <div style="max-width:480px;margin:0 auto;padding:32px 24px;text-align:center;color:{{ink}};">
                <div style="font-size:64px;line-height:1;">{{icon}}</div>
                <h1 style="margin:16px 0 8px;font-size:30px;color:{{accent}};">{{headline}}</h1>
                <p style="margin:0 0 24px;font-size:17px;line-height:1.5;">{{text}}</p>
                {{noteHtml}}
                <a href="{{link}}" style="display:inline-block;padding:14px 28px;border-radius:999px;background:{{accent}};color:{{background}};font-weight:bold;text-decoration:none;">{{button}}</a>
                <p style="margin:28px 0 0;font-size:13px;opacity:.75;">With love, {{signature}}</p>
              </div>
            </div>
            """;
    }
}
