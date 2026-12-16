using System;
using System.Text.RegularExpressions;

namespace WonderSound.Core
{
    public static class UpdatePolicy
    {
        public const string Repository = "z810276431/Wonder-Sound-Kingdom";
        public const string GiteeRepository = "zhao-yuhai/Wonder-Sound-Kingdom";
        public const string GiteeReleasesPage = "https://gitee.com/" + GiteeRepository + "/releases";
        public const string ReleasesPage = GiteeReleasesPage;
        public const string LatestManifest = "https://gitee.com/" + GiteeRepository + "/raw/main/Updates/latest.json";
        public static string GiteeReleasePage(string tag) { return GiteeReleasesPage + "/tag/" + Uri.EscapeDataString(tag); }
        public static string GiteeAttachmentDownload(string version, string name) { return "https://gitee.com/" + GiteeRepository + "/releases/download/" + Uri.EscapeDataString(version) + "/" + Uri.EscapeDataString(name); }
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
            if (!Uri.TryCreate(text, UriKind.Absolute, out uri) || uri.Scheme != "https" || !uri.IsDefaultPort || !string.IsNullOrEmpty(uri.UserInfo)) return false;
            string githubPath = "/" + Repository + "/releases";
            string giteePath = "/" + GiteeRepository + "/releases";
            return (uri.Host == "github.com" && (uri.AbsolutePath == githubPath || uri.AbsolutePath.StartsWith(githubPath + "/", StringComparison.Ordinal))) ||
                (uri.Host == "gitee.com" && (uri.AbsolutePath == giteePath || uri.AbsolutePath.StartsWith(giteePath + "/", StringComparison.Ordinal)));
        }
    }
}
