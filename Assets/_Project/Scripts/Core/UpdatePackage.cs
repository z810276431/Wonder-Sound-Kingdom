using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace WonderSound.Core
{
    [Serializable] public sealed class ReleaseAsset
    {
        public long id, size;
        public long release_id;
        public string name, url, browser_download_url, digest, state, provider;
    }
    [Serializable] public sealed class UpdateJob
    {
        public int schemaVersion = 1;
        public string id, targetDirectory, currentVersion, version, sha256, saveDirectory;
        public int parentPid;
        public long parentStartTicks;
    }
    public static class UpdatePackage
    {
        public const string Executable = "WonderSoundKingdom.exe";
        public const string VersionFile = "WonderSoundKingdom.version";
        public const long MaxDownloadBytes = 1024L * 1024 * 1024;
        public const long MaxGiteePartBytes = 90L * 1024 * 1024;
        public const long MaxExpandedBytes = 4L * 1024 * 1024 * 1024;
        public static string ZipName(string version)
        { Version parsed; if (!UpdatePolicy.TryVersion(version, out parsed)) throw new InvalidDataException("Invalid version."); return "WonderSoundKingdom-" + parsed + "-Windows-x64.zip"; }
        public static string PartName(string version, int index)
        { if (index < 1 || index > 999) throw new InvalidDataException("Invalid package part index."); return ZipName(version) + ".part" + index.ToString("D3", CultureInfo.InvariantCulture); }
        public static bool ValidDigest(string digest) { return digest != null && Regex.IsMatch(digest, "^sha256:[a-fA-F0-9]{64}\\z"); }
        public static bool ValidAsset(ReleaseAsset asset, string version, string name)
        {
            long maxAssetSize = name == "SHA256SUMS.txt" ? 16384 : asset != null && asset.provider == "gitee" ? MaxGiteePartBytes : MaxDownloadBytes;
            if (asset == null || asset.id <= 0 || asset.name != name || asset.state != "uploaded" || !ValidDigest(asset.digest) || asset.size <= 0 || asset.size > maxAssetSize) return false;
            if (asset.provider == "gitee")
            {
                string giteeDownload = UpdatePolicy.GiteeAttachmentDownloadApi(asset.release_id, asset.id);
                return asset.release_id > 0 && string.Equals(asset.url, giteeDownload, StringComparison.Ordinal) && string.Equals(asset.browser_download_url, giteeDownload, StringComparison.Ordinal);
            }
            if (!string.IsNullOrEmpty(asset.provider)) return false;
            string api = "https://api.github.com/repos/" + UpdatePolicy.Repository + "/releases/assets/" + asset.id;
            string download = "https://github.com/" + UpdatePolicy.Repository + "/releases/download/" + version + "/" + name;
            return string.Equals(asset.url, api, StringComparison.Ordinal) && string.Equals(asset.browser_download_url, download, StringComparison.Ordinal);
        }
        public static string Hash(string file, CancellationToken cancel)
        {
            using (var hash = SHA256.Create()) using (var input = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                var buffer = new byte[131072]; int size;
                while ((size = input.Read(buffer, 0, buffer.Length)) > 0) { cancel.ThrowIfCancellationRequested(); hash.TransformBlock(buffer, 0, size, null, 0); }
                hash.TransformFinalBlock(new byte[0], 0, 0); return BitConverter.ToString(hash.Hash).Replace("-", "").ToLowerInvariant();
            }
        }
        public static void VerifyDownload(string zip, string checksum, string version, ReleaseAsset package, ReleaseAsset sums, CancellationToken cancel)
        {
            if (!ValidAsset(package, version, ZipName(version)) || !ValidAsset(sums, version, "SHA256SUMS.txt")) throw new InvalidDataException("Untrusted release assets.");
            VerifyPackageContents(zip, checksum, package.name, package.size, package.digest, sums.size, sums.digest, cancel);
        }
        public static void VerifyGiteeDownload(string zip, string checksum, string version, ReleaseAsset package, ReleaseAsset sums, CancellationToken cancel)
        {
            if (package == null || package.name != ZipName(version) || package.provider != "gitee-package" || package.size <= 0 || package.size > MaxDownloadBytes || !ValidDigest(package.digest) || !ValidAsset(sums, version, "SHA256SUMS.txt")) throw new InvalidDataException("Untrusted Gitee package metadata.");
            VerifyPackageContents(zip, checksum, package.name, package.size, package.digest, sums.size, sums.digest, cancel);
        }
        private static void VerifyPackageContents(string zip, string checksum, string packageName, long packageSize, string packageDigest, long checksumSize, string checksumDigest, CancellationToken cancel)
        {
            if (new FileInfo(zip).Length != packageSize || new FileInfo(checksum).Length != checksumSize || "sha256:" + Hash(zip, cancel) != packageDigest.ToLowerInvariant() || "sha256:" + Hash(checksum, cancel) != checksumDigest.ToLowerInvariant()) throw new InvalidDataException("Downloaded file checksum differs.");
            string found = null;
            foreach (string line in File.ReadAllLines(checksum))
            {
                Match match = Regex.Match(line.TrimEnd(), "^([a-fA-F0-9]{64}) [ *](.+)\\z");
                if (!match.Success || match.Groups[2].Value != packageName) continue;
                if (found != null) throw new InvalidDataException("Duplicate checksum."); found = match.Groups[1].Value.ToLowerInvariant();
            }
            if (found == null || "sha256:" + found != packageDigest.ToLowerInvariant()) throw new InvalidDataException("Package is absent from checksum list.");
        }
        public static void AssembleGiteeParts(string[] paths, ReleaseAsset[] assets, string output, string version, long expectedSize, string expectedDigest, CancellationToken cancel)
        {
            if (paths == null || assets == null || paths.Length == 0 || paths.Length != assets.Length || expectedSize <= 0 || expectedSize > MaxDownloadBytes || !ValidDigest(expectedDigest)) throw new InvalidDataException("Invalid Gitee package parts.");
            if (File.Exists(output) || Directory.Exists(output)) throw new IOException("Assembled package already exists.");
            long total = 0; bool created = false;
            try
            {
                using (var destination = new FileStream(output, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    created = true; var buffer = new byte[131072];
                    for (int i = 0; i < paths.Length; i++)
                    {
                        cancel.ThrowIfCancellationRequested();
                        string name = PartName(version, i + 1); ReleaseAsset asset = assets[i];
                        if (!ValidAsset(asset, version, name)) throw new InvalidDataException("Untrusted Gitee package part.");
                        NoLinks(paths[i]);
                        var info = new FileInfo(paths[i]);
                        if (info.Length != asset.size || "sha256:" + Hash(paths[i], cancel) != asset.digest.ToLowerInvariant() || info.Length > expectedSize - total) throw new InvalidDataException("Gitee package part failed verification.");
                        total += info.Length;
                        using (var source = new FileStream(paths[i], FileMode.Open, FileAccess.Read, FileShare.Read))
                        {
                            int count;
                            while ((count = source.Read(buffer, 0, buffer.Length)) > 0) { cancel.ThrowIfCancellationRequested(); destination.Write(buffer, 0, count); }
                        }
                    }
                    destination.Flush();
                }
                if (total != expectedSize || new FileInfo(output).Length != expectedSize || "sha256:" + Hash(output, cancel) != expectedDigest.ToLowerInvariant()) throw new InvalidDataException("Assembled Gitee package failed verification.");
            }
            catch
            {
                if (created && File.Exists(output)) File.Delete(output);
                throw;
            }
        }
        public static string CanonicalDirectory(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new InvalidDataException("Missing directory.");
            string full = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (full == Path.GetPathRoot(full).TrimEnd(Path.DirectorySeparatorChar) || full.StartsWith("\\\\", StringComparison.Ordinal)) throw new InvalidDataException("A local game directory is required.");
            return full;
        }
        public static void NoLinks(string path)
        {
            string current = Path.GetFullPath(path);
            while (!string.IsNullOrEmpty(current))
            {
                if ((Directory.Exists(current) || File.Exists(current)) && (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException("Linked update paths are not supported.");
                current = Path.GetDirectoryName(current);
            }
        }
        public static void ValidateInstall(string target)
        {
            target = CanonicalDirectory(target); NoLinks(target);
            if (!File.Exists(Path.Combine(target, Executable)) || !Directory.Exists(Path.Combine(target, "WonderSoundKingdom_Data")) || !File.Exists(Path.Combine(target, VersionFile)) || Directory.Exists(Path.Combine(target, "Assets")) || Directory.Exists(Path.Combine(target, "ProjectSettings"))) throw new InvalidDataException("Not an installed game directory.");
            Version version; if (!UpdatePolicy.TryVersion(File.ReadAllText(Path.Combine(target, VersionFile)).Trim(), out version)) throw new InvalidDataException("Missing installed version.");
        }
        public static string JobRoot(string target, string id)
        {
            if (id == null || !Regex.IsMatch(id, "^[a-f0-9]{32}\\z")) throw new InvalidDataException("Invalid update job.");
            return Path.Combine(Path.GetDirectoryName(CanonicalDirectory(target)), ".wsk-update-" + id);
        }
        public static string BackupRoot(UpdateJob job) { return job.targetDirectory + ".previous-" + job.id; }
        public static string SaveDirectory()
        { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData", "LocalLow", "WonderSound", "奇妙声音王国"); }
        public static string ValidateJob(UpdateJob job, string file)
        {
            if (job == null || job.schemaVersion != 1 || !UpdatePolicy.IsNewer(job.currentVersion, job.version) || !ValidDigest("sha256:" + job.sha256) || job.parentPid <= 0 || job.parentStartTicks <= 0) throw new InvalidDataException("Invalid update plan.");
            string target = CanonicalDirectory(job.targetDirectory), root = JobRoot(target, job.id);
            if (!string.Equals(target, job.targetDirectory, StringComparison.OrdinalIgnoreCase) || !string.Equals(Path.GetFullPath(file), Path.Combine(root, "job.json"), StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Update job path mismatch.");
            string saves = CanonicalDirectory(job.saveDirectory);
            if (saves == target || saves.StartsWith(target + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || target.StartsWith(saves + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || saves == root || saves.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Save directory must be separate from the installation.");
            NoLinks(target); NoLinks(root); NoLinks(saves);
            return root;
        }
        public static string SafeEntry(string entry)
        {
            string name = entry.Replace('\\', '/');
            if (name.Length == 0 || name[0] == '/' || name.Length > 220) throw new InvalidDataException("Invalid archive path.");
            string trimmed = name.TrimEnd('/');
            foreach (string segment in trimmed.Split('/'))
            {
                if (segment.Length == 0 || segment == "." || segment == ".." || segment.EndsWith(".", StringComparison.Ordinal) || segment.EndsWith(" ", StringComparison.Ordinal) || segment.IndexOfAny(new[] { ':', '*', '?', '"', '<', '>', '|', '\0' }) >= 0 || Regex.IsMatch(segment, "[\\x00-\\x1f]") || Regex.IsMatch(segment, "^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(?:\\.|$)", RegexOptions.IgnoreCase)) throw new InvalidDataException("Unsafe archive path.");
            }
            return trimmed;
        }
        public static long InspectZip(string zip)
        {
            long total = 0; var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase); var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var archive = ZipFile.OpenRead(zip))
            {
                if (archive.Entries.Count == 0 || archive.Entries.Count > 30000) throw new InvalidDataException("Invalid archive entry count.");
                foreach (var entry in archive.Entries)
                {
                    string name = SafeEntry(entry.FullName);
                    if (!names.Add(name) || ((entry.ExternalAttributes >> 16) & 0xf000) == 0xa000 || (entry.ExternalAttributes & (int)FileAttributes.ReparsePoint) != 0) throw new InvalidDataException("Duplicate or linked archive entry.");
                    bool directory = entry.FullName.EndsWith("/", StringComparison.Ordinal) || entry.FullName.EndsWith("\\", StringComparison.Ordinal);
                    if (!directory) files.Add(name);
                    if (entry.Length < 0 || entry.Length > MaxExpandedBytes - total) throw new InvalidDataException("Archive too large."); total += entry.Length;
                }
                foreach (string name in names)
                {
                    int slash = name.LastIndexOf('/');
                    while (slash > 0) { if (files.Contains(name.Substring(0, slash))) throw new InvalidDataException("Archive file/directory collision."); slash = name.LastIndexOf('/', slash - 1); }
                }
            }
            foreach (string required in new[] { Executable, "UnityPlayer.dll", "WonderSoundKingdom_Data/globalgamemanagers", "WonderSoundKingdom_Data/Managed/WonderSound.Runtime.dll", "WonderSoundKingdom_Data/Managed/WonderSound.Core.dll", VersionFile, "UpdateTools/WonderSoundUpdater.exe" })
                if (!files.Contains(required)) throw new InvalidDataException("Incomplete Windows package: " + required);
            return total;
        }
        public static void Extract(string zip, string destination, string version, CancellationToken cancel)
        {
            cancel.ThrowIfCancellationRequested();
            long expanded = InspectZip(zip); string root = CanonicalDirectory(destination); NoLinks(root);
            if (Directory.Exists(root) || File.Exists(root)) throw new IOException("Staging directory already exists.");
            var drive = new DriveInfo(Path.GetPathRoot(root));
            if (drive.AvailableFreeSpace < expanded + 64L * 1024 * 1024) throw new IOException("Not enough space to unpack the update.");
            Directory.CreateDirectory(root);
            using (var archive = ZipFile.OpenRead(zip)) foreach (var entry in archive.Entries)
            {
                cancel.ThrowIfCancellationRequested(); string relative = SafeEntry(entry.FullName), target = Path.GetFullPath(Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar)));
                if (!target.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Archive path escaped staging.");
                if (entry.FullName.EndsWith("/", StringComparison.Ordinal) || entry.FullName.EndsWith("\\", StringComparison.Ordinal)) { Directory.CreateDirectory(target); continue; }
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                using (var source = entry.Open()) using (var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    byte[] buffer = new byte[131072]; int count; long written = 0;
                    while ((count = source.Read(buffer, 0, buffer.Length)) > 0) { cancel.ThrowIfCancellationRequested(); written += count; if (written > entry.Length) throw new InvalidDataException("Invalid expanded length."); output.Write(buffer, 0, count); }
                    if (written != entry.Length) throw new InvalidDataException("Truncated file.");
                }
            }
            if (File.ReadAllText(Path.Combine(root, VersionFile)).Trim() != version.TrimStart('v')) throw new InvalidDataException("Package version mismatch.");
            ValidateInstall(root);
        }
        public static string QuoteArgument(string value)
        {
            if (value == null || value.IndexOfAny(new[] { '\0', '\r', '\n' }) >= 0) throw new ArgumentException("Invalid argument.");
            var result = new StringBuilder("\""); int slashes = 0;
            foreach (char c in value)
            {
                if (c == '\\') { slashes++; continue; }
                if (c == '"') { result.Append('\\', slashes * 2 + 1).Append('"'); slashes = 0; continue; }
                result.Append('\\', slashes).Append(c); slashes = 0;
            }
            return result.Append('\\', slashes * 2).Append('"').ToString();
        }
    }
}
