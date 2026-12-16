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
        public const string SumsHash = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
        public const string PartOneHash = "cccccccccccccccccccccccccccccccccccccccccccccccccccccccccccccccc";
        public const string PartTwoHash = "dddddddddddddddddddddddddddddddddddddddddddddddddddddddddddddddd";
        public static string Release(string tag)
        {
            string package = UpdatePackage.ZipName(tag);
            string body = "Gitee update notes.\n<!--WSK-UPDATE-V2|" + package + "|100|" + PackageHash + "|100|" + SumsHash + "|2|" + package + ".part001~60~" + PartOneHash + "|" + package + ".part002~40~" + PartTwoHash + "-->";
            return JsonUtility.ToJson(new GiteeRelease { id = 42, tag_name = tag, body = body });
        }
        public static string Attachments(string tag)
        {
            string package = UpdatePackage.ZipName(tag);
            return "[{\"id\":123,\"name\":\"" + package + ".part001\",\"size\":60,\"browser_download_url\":\"https://gitee.com/attachments/123\"},{\"id\":125,\"name\":\"" + package + ".part002\",\"size\":40,\"browser_download_url\":\"https://gitee.com/attachments/125\"},{\"id\":124,\"name\":\"SHA256SUMS.txt\",\"size\":100,\"browser_download_url\":\"https://gitee.com/attachments/124\"}]";
        }
    }
    public sealed class AutoUpdateTests
    {
        [Test]
        public void LatestReleaseRequiresBothTrustedDigestBoundAssets()
        {
            string release = UpdateFixtures.Release("v0.4.3"), attachments = UpdateFixtures.Attachments("v0.4.3");
            var parsed = UpdateService.Parse(release, attachments, "0.4.2");
            Assert.That(parsed.status, Is.EqualTo(UpdateStatus.Available));
            Assert.That(parsed.package.name, Is.EqualTo("WonderSoundKingdom-0.4.3-Windows-x64.zip"));
            Assert.That(parsed.packageParts.Count, Is.EqualTo(2));
            Assert.That(parsed.packageParts[0].browser_download_url, Is.EqualTo(UpdatePolicy.GiteeAttachmentDownloadApi(42, 123)));
            Assert.That(parsed.packageParts[1].browser_download_url, Is.EqualTo(UpdatePolicy.GiteeAttachmentDownloadApi(42, 125)));
            Assert.That(parsed.page, Is.EqualTo("https://gitee.com/" + UpdatePolicy.GiteeRepository + "/releases/tag/v0.4.3"));
            Assert.That(parsed.notes, Is.EqualTo("Gitee update notes."));
            Assert.That(UpdateService.Parse(release.Replace(UpdateFixtures.PackageHash, "md5"), attachments, "0.4.2").status, Is.EqualTo(UpdateStatus.Invalid));
            Assert.That(UpdateService.Parse(release, attachments.Replace("\"size\":60", "\"size\":59"), "0.4.2").status, Is.EqualTo(UpdateStatus.Invalid));
            Assert.That(UpdateService.Parse(release, attachments.Replace("SHA256SUMS.txt", "other.txt"), "0.4.2").status, Is.EqualTo(UpdateStatus.Invalid));
            Assert.That(UpdateService.Parse(release, attachments.Replace("]", "," + attachments.Substring(1, attachments.Length - 2) + "]"), "0.4.2").status, Is.EqualTo(UpdateStatus.Invalid));
            Assert.That(UpdateService.Parse(release.Replace("<!--WSK-UPDATE-V2|", "<!--WSK-UPDATE-BAD|"), attachments, "0.4.2").status, Is.EqualTo(UpdateStatus.Invalid));
        }
        [Test]
        public void InvalidVersionsPrereleasesAndOtherRepositoriesCannotInstall()
        {
            string good = UpdateFixtures.Release("v0.4.3"), attachments = UpdateFixtures.Attachments("v0.4.3");
            Assert.That(UpdateService.Parse(good, attachments, "0.4.3").status, Is.EqualTo(UpdateStatus.Current));
            Assert.That(UpdateService.Parse(good, attachments, "0.4.10").status, Is.EqualTo(UpdateStatus.Current));
            Assert.That(UpdateService.Parse(good, attachments, "not-a-version").status, Is.EqualTo(UpdateStatus.Invalid));
            Assert.That(UpdateService.Parse(good.Replace("v0.4.3", "v0.4.3-preview"), attachments, "0.4.2").status, Is.EqualTo(UpdateStatus.Invalid));
            Assert.That(UpdateService.Parse(good.Replace("\"id\":42", "\"id\":0"), attachments, "0.4.2").status, Is.EqualTo(UpdateStatus.Invalid));
            Assert.That(UpdateService.Parse(good.Replace("\"prerelease\":false", "\"prerelease\":true"), attachments, "0.4.2").status, Is.EqualTo(UpdateStatus.Invalid));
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
