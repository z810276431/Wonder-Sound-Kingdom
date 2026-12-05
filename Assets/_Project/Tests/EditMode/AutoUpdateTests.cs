using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using WonderSound.Core;

namespace WonderSound.Tests
{
    public static class UpdateFixtures
    {
        public static ReleaseAsset Asset(string tag, string name, long id)
        {
            return new ReleaseAsset { id = id, name = name, state = "uploaded", size = 100, digest = "sha256:" + new string('a', 64),
                url = "https://api.github.com/repos/" + UpdatePolicy.Repository + "/releases/assets/" + id,
                browser_download_url = "https://github.com/" + UpdatePolicy.Repository + "/releases/download/" + tag + "/" + name };
        }
        public static string Release(string tag)
        {
            return JsonUtility.ToJson(new GitHubRelease { tag_name = tag, html_url = UpdatePolicy.ReleasesPage + "/tag/" + tag, body = "Update notes", assets = new[] {
                Asset(tag, UpdatePackage.ZipName(tag), 123), Asset(tag, "SHA256SUMS.txt", 124)
            } });
        }
    }
    public sealed class AutoUpdateTests
    {
        [Test]
        public void LatestReleaseRequiresBothTrustedDigestBoundAssets()
        {
            string good = UpdateFixtures.Release("v0.4.2"); var parsed = UpdateService.Parse(good, "0.4.1");
            Assert.That(parsed.status, Is.EqualTo(UpdateStatus.Available)); Assert.That(parsed.package.name, Is.EqualTo("WonderSoundKingdom-0.4.2-Windows-x64.zip"));
            Assert.That(UpdateService.Parse(good.Replace("sha256:", "md5:"), "0.4.1").status, Is.EqualTo(UpdateStatus.Invalid));
            Assert.That(UpdateService.Parse(good.Replace("releases/assets/123", "releases/assets/999"), "0.4.1").status, Is.EqualTo(UpdateStatus.Invalid));
            Assert.That(UpdateService.Parse(good.Replace("SHA256SUMS.txt", "other.txt"), "0.4.1").status, Is.EqualTo(UpdateStatus.Invalid));
            var release = JsonUtility.FromJson<GitHubRelease>(good); release.assets = new[] { release.assets[0], release.assets[0], release.assets[1] };
            Assert.That(UpdateService.Parse(JsonUtility.ToJson(release), "0.4.1").status, Is.EqualTo(UpdateStatus.Invalid));
            release.assets = new ReleaseAsset[] { null }; Assert.That(UpdateService.Parse(JsonUtility.ToJson(release), "0.4.1").status, Is.EqualTo(UpdateStatus.Invalid));
        }
        [Test]
        public void InvalidVersionsPrereleasesAndOtherRepositoriesCannotInstall()
        {
            string good = UpdateFixtures.Release("v0.4.2");
            Assert.That(UpdateService.Parse(good, "0.4.2").status, Is.EqualTo(UpdateStatus.Current));
            Assert.That(UpdateService.Parse(good, "0.4.10").status, Is.EqualTo(UpdateStatus.Current));
            Assert.That(UpdateService.Parse(good, "not-a-version").status, Is.EqualTo(UpdateStatus.Invalid));
            Assert.That(UpdateService.Parse(good.Replace("v0.4.2", "v0.4.2-preview"), "0.4.1").status, Is.EqualTo(UpdateStatus.Invalid));
            Assert.That(UpdateService.Parse(good.Replace(UpdatePolicy.Repository, "other/repo"), "0.4.1").status, Is.EqualTo(UpdateStatus.Invalid));
            Assert.That(UpdateService.Parse(good.Replace("\"prerelease\":false", "\"prerelease\":true"), "0.4.1").status, Is.EqualTo(UpdateStatus.Invalid));
        }
    }
}
