using System;
using System.Text.RegularExpressions;

namespace WonderSound.Core
{
    public static class UpdatePolicy
    {
        public const string Repository = "z810276431/Wonder-Sound-Kingdom";
        public const string ReleasesPage = "https://github.com/" + Repository + "/releases";
        public const string LatestApi = "https://api.github.com/repos/" + Repository + "/releases/latest";
        public static bool TryVersion(string text, out Version version)
        {
            version = null;
            if (string.IsNullOrEmpty(text) || !Regex.IsMatch(text, "^v?[0-9]+\\.[0-9]+\\.[0-9]+\\z")) return false;
            return Version.TryParse(text.TrimStart('v'), out version);
        }
        public static bool IsNewer(string current, string available)
        {
            Version installed, latest;
            return TryVersion(current, out installed) && TryVersion(available, out latest) && latest > installed;
        }
        public static bool IsOfficialReleaseUrl(string text)
        {
            Uri uri;
            return Uri.TryCreate(text, UriKind.Absolute, out uri) && uri.Scheme == "https" &&
                uri.Host == "github.com" && uri.IsDefaultPort && string.IsNullOrEmpty(uri.UserInfo) &&
                (uri.AbsolutePath == "/" + Repository + "/releases" || uri.AbsolutePath.StartsWith("/" + Repository + "/releases/", StringComparison.Ordinal));
        }
    }
}
