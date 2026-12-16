using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using WonderSound.Core;
using WonderSound.Updater;

public static class UpdaterTests
{
    private static int passed;
    private static void Require(bool value, string message) { if (!value) throw new Exception(message); }
    private static void Reject(Action action)
    { try { action(); } catch (Exception ex) { if (ex is InvalidDataException || ex is IOException || ex is ArgumentException) return; throw; } throw new Exception("Unsafe operation was accepted."); }
    private static void Run(string name, Action test) { test(); passed++; Console.WriteLine("PASS " + name); }
    private static void FakeInstall(string path, string version)
    {
        Directory.CreateDirectory(Path.Combine(path, "WonderSoundKingdom_Data/Managed")); Directory.CreateDirectory(Path.Combine(path, "UpdateTools"));
        foreach (string file in new[] { UpdatePackage.Executable, "UnityPlayer.dll", "WonderSoundKingdom_Data/globalgamemanagers", "WonderSoundKingdom_Data/Managed/WonderSound.Runtime.dll", "WonderSoundKingdom_Data/Managed/WonderSound.Core.dll", "UpdateTools/WonderSoundUpdater.exe" }) File.WriteAllText(Path.Combine(path, file), version + " fixture");
        File.WriteAllText(Path.Combine(path, UpdatePackage.VersionFile), version);
    }
    private static ReleaseAsset Asset(string version, string name, string file, long id)
    { return new ReleaseAsset { id = id, name = name, size = new FileInfo(file).Length, digest = "sha256:" + UpdatePackage.Hash(file, CancellationToken.None), state = "uploaded", url = "https://api.github.com/repos/" + UpdatePolicy.Repository + "/releases/assets/" + id, browser_download_url = "https://github.com/" + UpdatePolicy.Repository + "/releases/download/" + version + "/" + name }; }
    private static UpdateJob Job(string basePath, string label)
    {
        var job = new UpdateJob { id = Guid.NewGuid().ToString("N"), targetDirectory = Path.Combine(basePath, label + " 中文 game"), currentVersion = "0.4.1", version = "0.4.2", parentPid = 1, parentStartTicks = 1, saveDirectory = Path.Combine(basePath, label + " saves"), sha256 = new string('a', 64) };
        FakeInstall(job.targetDirectory, "0.4.1"); Directory.CreateDirectory(job.saveDirectory); File.WriteAllText(Path.Combine(job.saveDirectory, "save.json"), "original-stars-111");
        string root = UpdatePackage.JobRoot(job.targetDirectory, job.id); Directory.CreateDirectory(root); File.WriteAllText(Path.Combine(root, "job.json"), "test fixture");
        FakeInstall(Path.Combine(root, "payload"), "0.4.2"); return job;
    }
    public static int Main(string[] args)
    {
        string workspace = Path.GetFullPath(args[0]); Directory.CreateDirectory(workspace);
        try
        {
            string source = Path.Combine(workspace, "new-package"); FakeInstall(source, "0.4.2"); string zip = Path.Combine(workspace, "valid.zip"); ZipFile.CreateFromDirectory(source, zip);
            string sums = Path.Combine(workspace, "SHA256SUMS.txt"); File.WriteAllText(sums, UpdatePackage.Hash(zip, CancellationToken.None) + "  " + UpdatePackage.ZipName("0.4.2") + "\n");
            var package = Asset("v0.4.2", UpdatePackage.ZipName("0.4.2"), zip, 123); var checksum = Asset("v0.4.2", "SHA256SUMS.txt", sums, 124);
            Run("trusted assets and exact SHA-256", () => {
                UpdatePackage.VerifyDownload(zip, sums, "v0.4.2", package, checksum, CancellationToken.None);
                var evil = Asset("v0.4.2", package.name, zip, 123); evil.browser_download_url = "https://github.com.evil.example/update.zip"; Require(!UpdatePackage.ValidAsset(evil, "v0.4.2", package.name), "External asset accepted.");
                evil = Asset("v0.4.2", package.name, zip, 123); evil.digest = "sha256:bad"; Require(!UpdatePackage.ValidAsset(evil, "v0.4.2", package.name), "Invalid digest accepted.");
                evil = Asset("v0.4.2", package.name, zip, 123); evil.size = UpdatePackage.MaxDownloadBytes + 1; Require(!UpdatePackage.ValidAsset(evil, "v0.4.2", package.name), "Oversized package accepted.");
                string giteeDownload = UpdatePolicy.GiteeAttachmentDownloadApi(77, 123);
                var gitee = new ReleaseAsset { id = 123, release_id = 77, name = package.name, size = new FileInfo(zip).Length, digest = "sha256:" + UpdatePackage.Hash(zip, CancellationToken.None), state = "uploaded", provider = "gitee", url = giteeDownload, browser_download_url = giteeDownload };
                Require(UpdatePackage.ValidAsset(gitee, "v0.4.2", package.name), "Official Gitee asset rejected.");
                gitee.browser_download_url = "https://evil.example/download.zip";
                Require(!UpdatePackage.ValidAsset(gitee, "v0.4.2", package.name), "Untrusted Gitee asset URL accepted.");
            });
            Run("Gitee parts reassemble only after per-part and full-package verification", () => {
                byte[] packageBytes = File.ReadAllBytes(zip); int split = packageBytes.Length / 2;
                string first = Path.Combine(workspace, UpdatePackage.PartName("v0.4.2", 1)); string second = Path.Combine(workspace, UpdatePackage.PartName("v0.4.2", 2));
                File.WriteAllBytes(first, packageBytes.Take(split).ToArray()); File.WriteAllBytes(second, packageBytes.Skip(split).ToArray());
                Func<string, int, long, ReleaseAsset> part = (path, index, id) => {
                    long releaseId = 77; string name = UpdatePackage.PartName("v0.4.2", index); string url = UpdatePolicy.GiteeAttachmentDownloadApi(releaseId, id);
                    return new ReleaseAsset { id = id, release_id = releaseId, name = name, size = new FileInfo(path).Length, digest = "sha256:" + UpdatePackage.Hash(path, CancellationToken.None), state = "uploaded", provider = "gitee", url = url, browser_download_url = url };
                };
                ReleaseAsset[] parts = { part(first, 1, 201), part(second, 2, 202) };
                var metadata = new ReleaseAsset { name = UpdatePackage.ZipName("v0.4.2"), size = packageBytes.Length, digest = "sha256:" + UpdatePackage.Hash(zip, CancellationToken.None), provider = "gitee-package" };
                long sumsReleaseId = 77; string sumsUrl = UpdatePolicy.GiteeAttachmentDownloadApi(sumsReleaseId, 203);
                var giteeSums = new ReleaseAsset { id = 203, release_id = sumsReleaseId, name = "SHA256SUMS.txt", size = new FileInfo(sums).Length, digest = "sha256:" + UpdatePackage.Hash(sums, CancellationToken.None), state = "uploaded", provider = "gitee", url = sumsUrl, browser_download_url = sumsUrl };
                string assembled = Path.Combine(workspace, "assembled.zip");
                UpdatePackage.AssembleGiteeParts(new[] { first, second }, parts, assembled, "v0.4.2", metadata.size, metadata.digest, CancellationToken.None);
                UpdatePackage.VerifyGiteeDownload(assembled, sums, "v0.4.2", metadata, giteeSums, CancellationToken.None);
                Require(File.ReadAllBytes(assembled).SequenceEqual(packageBytes), "Reassembled bytes differ from the original ZIP.");
                parts[1].digest = "sha256:" + new string('0', 64); string rejected = Path.Combine(workspace, "rejected.zip");
                Reject(() => UpdatePackage.AssembleGiteeParts(new[] { first, second }, parts, rejected, "v0.4.2", metadata.size, metadata.digest, CancellationToken.None));
                Require(!File.Exists(rejected), "Failed assembly left an installable package.");
            });
            Run("corrupt checksum and duplicate lines are rejected", () => {
                string bad = Path.Combine(workspace, "bad-sums.txt"); File.WriteAllText(bad, new string('b', 64) + "  " + package.name + "\n");
                Reject(() => UpdatePackage.VerifyDownload(zip, bad, "v0.4.2", package, Asset("v0.4.2", "SHA256SUMS.txt", bad, 124), CancellationToken.None));
                File.WriteAllText(bad, File.ReadAllText(sums) + File.ReadAllText(sums));
                Reject(() => UpdatePackage.VerifyDownload(zip, bad, "v0.4.2", package, Asset("v0.4.2", "SHA256SUMS.txt", bad, 124), CancellationToken.None));
            });
            Run("archive traversal, drive paths, devices and streams are rejected", () => {
                foreach (string name in new[] { "../outside.exe", "a/../../outside", "C:/evil", "file:stream", "/absolute", "a//b", "NUL.txt", "COM1", "a./b", "a /b", "a\0b" }) Reject(() => UpdatePackage.SafeEntry(name));
                Require(UpdatePackage.SafeEntry("WonderSoundKingdom_Data/Managed/a.dll") == "WonderSoundKingdom_Data/Managed/a.dll", "Runtime path rejected.");
            });
            Run("incomplete and case-colliding packages are rejected", () => {
                string bad = Path.Combine(workspace, "bad.zip");
                using (var archive = ZipFile.Open(bad, ZipArchiveMode.Create)) { archive.CreateEntry("a"); archive.CreateEntry("A"); }
                Reject(() => UpdatePackage.InspectZip(bad));
                string incomplete = Path.Combine(workspace, "incomplete.zip"); using (var archive = ZipFile.Open(incomplete, ZipArchiveMode.Create)) archive.CreateEntry(UpdatePackage.Executable);
                Reject(() => UpdatePackage.InspectZip(incomplete));
            });
            Run("full ZIP extraction validates version and never overwrites staging", () => {
                string unpacked = Path.Combine(workspace, "extracted 中文"); UpdatePackage.Extract(zip, unpacked, "0.4.2", CancellationToken.None);
                Require(File.ReadAllText(Path.Combine(unpacked, UpdatePackage.VersionFile)) == "0.4.2", "Wrong extracted version.");
                Reject(() => UpdatePackage.Extract(zip, unpacked, "0.4.2", CancellationToken.None));
                Reject(() => UpdatePackage.Extract(zip, Path.Combine(workspace, "wrong-version"), "0.4.3", CancellationToken.None));
            });
            Run("pre-cancelled verification performs no extraction writes", () => {
                using (var cancel = new CancellationTokenSource())
                {
                    cancel.Cancel(); string dest = Path.Combine(workspace, "cancelled");
                    try { UpdatePackage.Extract(zip, dest, "0.4.2", cancel.Token); throw new Exception("Cancellation ignored."); } catch (OperationCanceledException) { }
                    Require(!File.Exists(Path.Combine(dest, UpdatePackage.Executable)), "Cancelled extraction wrote an executable.");
                }
            });
            Run("successful installation preserves original directory and saves", () => {
                var job = Job(workspace, "success"); string root = UpdatePackage.JobRoot(job.targetDirectory, job.id);
                new UpdateTransaction(job, Path.Combine(root, "job.json")).Install(target => File.ReadAllText(Path.Combine(target, UpdatePackage.VersionFile)) == "0.4.2", () => { }, target => { throw new Exception("Unexpected rollback."); });
                Require(File.ReadAllText(Path.Combine(UpdatePackage.BackupRoot(job), UpdatePackage.VersionFile)) == "0.4.1", "Old version backup missing.");
                Require(File.ReadAllText(Path.Combine(job.saveDirectory, "save.json")) == "original-stars-111", "Successful update changed save.");
                Require(File.ReadAllText(Path.Combine(root, "state.txt")) == "complete", "Missing completion journal.");
            });
            Run("failed startup restores old game and original save while keeping changed save", () => {
                var job = Job(workspace, "rollback"); string root = UpdatePackage.JobRoot(job.targetDirectory, job.id); bool stopped = false, restarted = false;
                Reject(() => new UpdateTransaction(job, Path.Combine(root, "job.json")).Install(target => { File.WriteAllText(Path.Combine(job.saveDirectory, "save.json"), "new-schema"); return false; }, () => stopped = true, target => restarted = true));
                Require(stopped && restarted, "Failed startup was not stopped/restarted.");
                Require(File.ReadAllText(Path.Combine(job.targetDirectory, UpdatePackage.VersionFile)) == "0.4.1", "Old installation not restored.");
                Require(File.ReadAllText(Path.Combine(job.saveDirectory, "save.json")) == "original-stars-111", "Old save not restored.");
                Require(File.ReadAllText(Path.Combine(job.saveDirectory, "save.json.update-failed-" + job.id)) == "new-schema", "Newer save was not retained.");
            });
            Run("interrupted directory swap can recover old installation", () => {
                var job = Job(workspace, "interrupted"); string root = UpdatePackage.JobRoot(job.targetDirectory, job.id);
                Directory.Move(job.targetDirectory, UpdatePackage.BackupRoot(job)); File.WriteAllText(Path.Combine(root, "state.txt"), "old-moved");
                new UpdateTransaction(job, Path.Combine(root, "job.json")).RecoverInterrupted();
                Require(File.ReadAllText(Path.Combine(job.targetDirectory, UpdatePackage.VersionFile)) == "0.4.1", "Interrupted swap recovery failed.");
            });
            Run("invalid install root and mismatched job path cannot modify files", () => {
                Reject(() => UpdatePackage.ValidateInstall(Path.GetPathRoot(workspace)));
                var job = Job(workspace, "bad-plan"); Reject(() => UpdatePackage.ValidateJob(job, Path.Combine(workspace, "job.json")));
                job.saveDirectory = job.targetDirectory; Reject(() => UpdatePackage.ValidateJob(job, Path.Combine(UpdatePackage.JobRoot(job.targetDirectory, job.id), "job.json")));
            });
            Run("process arguments retain spaces and reject control characters", () => {
                Require(UpdatePackage.QuoteArgument("D:\\game folder\\job.json") == "\"D:\\game folder\\job.json\"", "Argument quoting changed path.");
                Reject(() => UpdatePackage.QuoteArgument("bad\nargument"));
            });
            Console.WriteLine("RESULT: " + passed + " updater tests passed."); return 0;
        }
        catch (Exception error) { Console.WriteLine("FAIL: " + error); return 1; }
    }
}
