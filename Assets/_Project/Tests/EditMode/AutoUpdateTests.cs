using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using WonderSound.Core;

namespace WonderSound.Tests
{
    public static class UpdateFixtures
    {
        public const string PackageHash = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
        public const string PartOneHash = "cccccccccccccccccccccccccccccccccccccccccccccccccccccccccccccccc";
        public const string PartTwoHash = "dddddddddddddddddddddddddddddddddddddddddddddddddddddddddddddddd";
        public static string Release(string tag)
        {
            string package = UpdatePackage.ZipName(tag);
            return JsonUtility.ToJson(new UpdateManifest {
                tag_name = tag, notes = "Gitee update notes.", releaseUrl = UpdatePolicy.GiteeReleasePage(tag),
                packageName = package, packageSize = 100, packageSha256 = PackageHash,
                checksumName = "SHA256SUMS.txt", checksumSize = 100, checksumSha256 = new string('b', 64),
                checksumUrl = UpdatePolicy.GiteeAttachmentDownload(tag, "SHA256SUMS.txt"),
                parts = new[] {
                    new UpdateManifestPart { name = package + ".part001", size = 60, sha256 = PartOneHash, url = UpdatePolicy.GiteeAttachmentDownload(tag, package + ".part001") },
                    new UpdateManifestPart { name = package + ".part002", size = 40, sha256 = PartTwoHash, url = UpdatePolicy.GiteeAttachmentDownload(tag, package + ".part002") }
                }
            });
        }
    }
    public sealed class AutoUpdateTests
    {
        [Test]
        public void LatestReleaseRequiresBothTrustedDigestBoundAssets()
        {
            string release = UpdateFixtures.Release("v0.4.4");
            var parsed = UpdateService.Parse(release, "0.4.3");
            Assert.That(parsed.status, Is.EqualTo(UpdateStatus.Available));
            Assert.That(parsed.package.name, Is.EqualTo("WonderSoundKingdom-0.4.4-Windows-x64.zip"));
            Assert.That(parsed.packageParts.Count, Is.EqualTo(2));
            Assert.That(parsed.packageParts[0].browser_download_url, Is.EqualTo(UpdatePolicy.GiteeAttachmentDownload("v0.4.4", parsed.packageParts[0].name)));
            Assert.That(parsed.packageParts[1].browser_download_url, Is.EqualTo(UpdatePolicy.GiteeAttachmentDownload("v0.4.4", parsed.packageParts[1].name)));
            Assert.That(parsed.page, Is.EqualTo("https://gitee.com/" + UpdatePolicy.GiteeRepository + "/releases/tag/v0.4.4"));
            Assert.That(parsed.notes, Is.EqualTo("Gitee update notes."));
            Assert.That(UpdateService.Parse(release.Replace(UpdateFixtures.PackageHash, "md5"), "0.4.3").status, Is.EqualTo(UpdateStatus.Invalid));
            Assert.That(UpdateService.Parse(release.Replace("\"size\":60", "\"size\":59"), "0.4.3").status, Is.EqualTo(UpdateStatus.Invalid));
            Assert.That(UpdateService.Parse(release.Replace("\"checksumName\":\"SHA256SUMS.txt\"", "\"checksumName\":\"other.txt\""), "0.4.3").status, Is.EqualTo(UpdateStatus.Invalid));
            Assert.That(UpdateService.Parse(release.Replace("https://gitee.com/zhao-yuhai/Wonder-Sound-Kingdom/releases/download/v0.4.4/", "https://evil.example/"), "0.4.3").status, Is.EqualTo(UpdateStatus.Invalid));
            Assert.That(UpdateService.Parse("not json", "0.4.3").status, Is.EqualTo(UpdateStatus.Invalid));
        }
        [Test]
        public void InvalidVersionsPrereleasesAndOtherRepositoriesCannotInstall()
        {
            string good = UpdateFixtures.Release("v0.4.4");
            Assert.That(UpdateService.Parse(good, "0.4.4").status, Is.EqualTo(UpdateStatus.Current));
            Assert.That(UpdateService.Parse(good, "0.4.10").status, Is.EqualTo(UpdateStatus.Current));
            Assert.That(UpdateService.Parse(good, "not-a-version").status, Is.EqualTo(UpdateStatus.Invalid));
            Assert.That(UpdateService.Parse(good.Replace("v0.4.4", "v0.4.4-preview"), "0.4.3").status, Is.EqualTo(UpdateStatus.Invalid));
            Assert.That(UpdateService.Parse(good.Replace("\"prerelease\":false", "\"prerelease\":true"), "0.4.3").status, Is.EqualTo(UpdateStatus.Invalid));
        }
        [Test]
        public void FailedUpdateCleanupRemovesChecksumAndAllDownloadedParts()
        {
            string directory = Path.Combine(Path.GetTempPath(), "wsk-update-cleanup-" + Guid.NewGuid().ToString("N"));
            GameObject owner = null;
            try
            {
                Directory.CreateDirectory(directory);
                string[] files = { "package.zip", "SHA256SUMS.txt", "package.part001", "package.part002" };
                foreach (string file in files) File.WriteAllText(Path.Combine(directory, file), "downloaded payload");
                owner = new GameObject("update-cleanup-test");
                var service = owner.AddComponent<UpdateService>();
                var payloads = (List<string>)typeof(UpdateService).GetField("activeDownloadFiles", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(service);
                foreach (string file in files) payloads.Add(Path.Combine(directory, file));
                typeof(UpdateService).GetMethod("CleanupDownloadPayload", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(service, null);
                foreach (string file in files) Assert.That(File.Exists(Path.Combine(directory, file)), Is.False, file + " was left behind after a failed update.");
                string lockedPath = Path.Combine(directory, "package.part003"); File.WriteAllText(lockedPath, "validation is reading this part");
                var cleanupFiles = typeof(UpdateService).GetMethod("CleanupFiles", BindingFlags.Static | BindingFlags.NonPublic);
                using (var locked = new FileStream(lockedPath, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    cleanupFiles.Invoke(null, new object[] { new[] { lockedPath } });
                    Assert.That(File.Exists(lockedPath), Is.True, "Cleanup ignored the open validation stream.");
                }
                cleanupFiles.Invoke(null, new object[] { new[] { lockedPath } });
                Assert.That(File.Exists(lockedPath), Is.False, "A retry after validation released the part did not delete it.");
            }
            finally
            {
                if (owner != null) UnityEngine.Object.DestroyImmediate(owner);
                if (Directory.Exists(directory)) Directory.Delete(directory, true);
            }
        }
    }
}
