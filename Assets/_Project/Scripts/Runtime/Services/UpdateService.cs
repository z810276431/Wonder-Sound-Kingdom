using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;
using WonderSound.Core;

namespace WonderSound
{
    public enum UpdateStatus { Available, Current, Unavailable, NetworkError, Invalid }
    public enum UpdatePhase { Downloading, Verifying, Ready, Failed, Cancelled }
    public sealed class UpdateResult
    {
        public UpdateStatus status;
        public string version, notes;
        public string page = UpdatePolicy.ReleasesPage;
        public ReleaseAsset package, checksum;
    }
    [Serializable] public sealed class GitHubRelease
    {
        public string tag_name, html_url, body;
        public bool prerelease, draft;
        public ReleaseAsset[] assets;
    }
    public sealed class UpdateProgress
    {
        public UpdatePhase phase;
        public int percent;
        public string jobFile, error;
    }
    public sealed class UpdateService : MonoBehaviour
    {
        private UnityWebRequest request;
        private Coroutine operation;
        private CancellationTokenSource cancellation;
        private Process helper;
        private bool handedOff;
        private bool backgroundHeld, previousBackground;
        private string downloadRoot;
        private void BeginBackground() { if (!backgroundHeld) { previousBackground = Application.runInBackground; backgroundHeld = true; } Application.runInBackground = true; }
        private void EndBackground() { if (backgroundHeld) Application.runInBackground = previousBackground; backgroundHeld = false; }
        public bool IsChecking { get; private set; }
        public bool IsDownloading { get; private set; }
        public static string InstallDirectory { get { return Path.GetDirectoryName(Application.dataPath); } }
        public bool CanInstall { get { return Application.platform == RuntimePlatform.WindowsPlayer; } }
        public void Check(Action<UpdateResult> completed)
        {
            Cancel(); BeginBackground(); IsChecking = true; cancellation = new CancellationTokenSource();
            operation = StartCoroutine(Fetch(Application.version, cancellation.Token, completed));
        }
        private IEnumerator Fetch(string version, CancellationToken cancel, Action<UpdateResult> completed)
        {
            yield return null;
            UpdateResult result;
            using (request = UnityWebRequest.Get(UpdatePolicy.LatestApi))
            {
                request.timeout = 20; request.SetRequestHeader("Accept", "application/vnd.github+json");
                request.SetRequestHeader("X-GitHub-Api-Version", "2022-11-28"); request.SetRequestHeader("User-Agent", "WonderSoundKingdom/" + version);
                yield return request.SendWebRequest();
                if (request.responseCode == 404 || request.responseCode == 401 || request.responseCode == 403 || request.responseCode == 429) result = new UpdateResult { status = UpdateStatus.Unavailable };
                else if (request.result != UnityWebRequest.Result.Success) result = new UpdateResult { status = UpdateStatus.NetworkError };
                else result = Parse(request.downloadHandler.text, version);
            }
            request = null; operation = null; IsChecking = false; EndBackground();
            if (!cancel.IsCancellationRequested && completed != null) completed(result);
        }
        public static UpdateResult Parse(string json, string current)
        {
            try
            {
                if (string.IsNullOrEmpty(json) || json.Length > 1024 * 1024) return new UpdateResult { status = UpdateStatus.Invalid };
                GitHubRelease release = JsonUtility.FromJson<GitHubRelease>(json); Version version;
                if (release == null || release.draft || release.prerelease || !UpdatePolicy.TryVersion(release.tag_name, out version) || !UpdatePolicy.IsOfficialReleaseUrl(release.html_url) || release.html_url != UpdatePolicy.ReleasesPage + "/tag/" + release.tag_name || !UpdatePolicy.TryVersion(current, out version)) return new UpdateResult { status = UpdateStatus.Invalid };
                var result = new UpdateResult { status = UpdatePolicy.IsNewer(current, release.tag_name) ? UpdateStatus.Available : UpdateStatus.Current, version = release.tag_name, notes = release.body ?? "", page = release.html_url };
                if (result.status == UpdateStatus.Current) return result;
                if (release.assets == null) return new UpdateResult { status = UpdateStatus.Invalid };
                foreach (ReleaseAsset asset in release.assets)
                {
                    if (asset == null) return new UpdateResult { status = UpdateStatus.Invalid };
                    if (asset.name == UpdatePackage.ZipName(release.tag_name)) { if (result.package != null) return new UpdateResult { status = UpdateStatus.Invalid }; result.package = asset; }
                    else if (asset.name == "SHA256SUMS.txt") { if (result.checksum != null) return new UpdateResult { status = UpdateStatus.Invalid }; result.checksum = asset; }
                }
                if (!UpdatePackage.ValidAsset(result.package, result.version, UpdatePackage.ZipName(result.version)) || !UpdatePackage.ValidAsset(result.checksum, result.version, "SHA256SUMS.txt")) return new UpdateResult { status = UpdateStatus.Invalid };
                return result;
            }
            catch (Exception ex)
            {
                if (!(ex is ArgumentException) && !(ex is InvalidDataException)) throw;
                return new UpdateResult { status = UpdateStatus.Invalid };
            }
        }
        public void Download(UpdateResult release, Action<UpdateProgress> changed)
        {
            Cancel(); BeginBackground(); cancellation = new CancellationTokenSource(); IsDownloading = true;
            operation = StartCoroutine(FetchPackage(release, InstallDirectory, Application.version, Application.persistentDataPath, cancellation.Token, changed));
        }
        // Explicit paths make the real download/staging path testable without touching the running editor.
        public IEnumerator FetchPackage(UpdateResult release, string target, string currentVersion, string saves, CancellationToken cancel, Action<UpdateProgress> changed)
        {
            yield return null;
            string root = null, zip = null, sums = null; UpdateJob job = null; string error = null;
            try
            {
                UpdatePackage.ValidateInstall(target);
                if (release == null || release.status != UpdateStatus.Available || !UpdatePolicy.IsNewer(currentVersion, release.version) || !UpdatePackage.ValidAsset(release.package, release.version, UpdatePackage.ZipName(release.version)) || !UpdatePackage.ValidAsset(release.checksum, release.version, "SHA256SUMS.txt")) throw new InvalidDataException("Invalid selected release.");
                using (var process = Process.GetCurrentProcess()) job = new UpdateJob { id = Guid.NewGuid().ToString("N"), targetDirectory = UpdatePackage.CanonicalDirectory(target), currentVersion = currentVersion, version = release.version.TrimStart('v'), sha256 = release.package.digest.Substring(7).ToLowerInvariant(), saveDirectory = saves, parentPid = process.Id, parentStartTicks = process.StartTime.ToUniversalTime().Ticks };
                root = UpdatePackage.JobRoot(target, job.id); UpdatePackage.NoLinks(root);
                if (Directory.Exists(root)) throw new IOException("Update workspace exists.");
                long free = new DriveInfo(Path.GetPathRoot(root)).AvailableFreeSpace;
                if (free < release.package.size * 3 + 256L * 1024 * 1024) throw new IOException("Not enough free disk space.");
                Directory.CreateDirectory(root); downloadRoot = root; zip = Path.Combine(root, "package.zip"); sums = Path.Combine(root, "SHA256SUMS.txt");
                File.WriteAllText(Path.Combine(root, "job.json"), JsonUtility.ToJson(job, true), new System.Text.UTF8Encoding(false));
            }
            catch (Exception ex) { if (ex is OutOfMemoryException) throw; error = ex.GetType().Name; }
            if (error != null) { FinishDownload(changed, UpdatePhase.Failed, root, error); yield break; }
            changed(new UpdateProgress { phase = UpdatePhase.Downloading, percent = 0 });
            foreach (var asset in new[] { release.checksum, release.package })
            {
                string path = asset == release.package ? zip : sums;
                bool success = false;
                yield return Transfer(asset.browser_download_url, path, asset.size, cancel, value => {
                    if (asset == release.package) changed(new UpdateProgress { phase = UpdatePhase.Downloading, percent = value });
                }, value => success = value);
                if (!success) { FinishDownload(changed, cancel.IsCancellationRequested ? UpdatePhase.Cancelled : UpdatePhase.Failed, root, "DownloadFailed"); yield break; }
            }
            changed(new UpdateProgress { phase = UpdatePhase.Verifying, percent = 100 });
            Task validation = Task.Run(() => {
                UpdatePackage.VerifyDownload(zip, sums, release.version, release.package, release.checksum, cancel);
                UpdatePackage.InspectZip(zip);
                string helperSource = Path.Combine(target, "UpdateTools", "WonderSoundUpdater.exe");
                if (!File.Exists(helperSource)) throw new FileNotFoundException("Updater missing.");
                File.Copy(helperSource, Path.Combine(root, "WonderSoundUpdater.exe"), false);
            });
            while (!validation.IsCompleted) yield return null;
            if (validation.IsFaulted || validation.IsCanceled) { FinishDownload(changed, UpdatePhase.Failed, root, "VerificationFailed"); yield break; }
            FinishDownload(changed, UpdatePhase.Ready, root, null);
        }
        private void FinishDownload(Action<UpdateProgress> changed, UpdatePhase phase, string root, string error)
        {
            IsDownloading = false; operation = null; EndBackground();
            changed(new UpdateProgress { phase = phase, percent = phase == UpdatePhase.Ready ? 100 : 0, jobFile = root == null ? null : Path.Combine(root, "job.json"), error = error });
        }
        public void Install(string jobFile, Action<bool> ready)
        {
            if (!CanInstall) { ready(false); return; }
            Cancel(); BeginBackground(); handedOff = false; operation = StartCoroutine(StartInstaller(jobFile, ready));
        }
        private IEnumerator StartInstaller(string file, Action<bool> ready)
        {
            yield return null; string root = null; string id = null; bool started = false;
            try
            {
                var job = JsonUtility.FromJson<UpdateJob>(File.ReadAllText(file)); root = UpdatePackage.ValidateJob(job, file); id = job.id;
                helper = Process.Start(new ProcessStartInfo(Path.Combine(root, "WonderSoundUpdater.exe"), UpdatePackage.QuoteArgument(file)) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = root });
                started = true;
            }
            catch (Exception ex) { if (ex is OutOfMemoryException) throw; }
            if (!started) { operation = null; EndBackground(); ready(false); yield break; }
            float deadline = Time.realtimeSinceStartup + 120;
            while (Time.realtimeSinceStartup < deadline && !helper.HasExited)
            {
                if (File.Exists(Path.Combine(root, "ready")) && File.ReadAllText(Path.Combine(root, "ready")) == id)
                { operation = null; handedOff = true; ready(true); yield break; }
                yield return null;
            }
            Cancel(); ready(false);
        }
        public void AcknowledgeStartup(SaveService save, VoiceService voice)
        { if (CanInstall) StartCoroutine(AcknowledgeAfterStartup(save, voice)); }
        private IEnumerator AcknowledgeAfterStartup(SaveService save, VoiceService voice)
        {
            yield return null; yield return null; yield return null;
            string[] args = Environment.GetCommandLineArgs(); int index = Array.IndexOf(args, "--wsk-update-job");
            if (index < 0 || index + 1 >= args.Length || save.ProgressReadOnly || save.StartupSaveFailed) yield break;
            bool accepted = false;
            try
            {
                string file = Path.GetFullPath(args[index + 1]); var job = JsonUtility.FromJson<UpdateJob>(File.ReadAllText(file)); string root = UpdatePackage.ValidateJob(job, file);
                if (string.Equals(UpdatePackage.CanonicalDirectory(InstallDirectory), job.targetDirectory, StringComparison.OrdinalIgnoreCase) && string.Equals(UpdatePackage.CanonicalDirectory(Application.persistentDataPath), UpdatePackage.CanonicalDirectory(job.saveDirectory), StringComparison.OrdinalIgnoreCase) && job.version == Application.version && File.ReadAllText(Path.Combine(root, "ready")) == job.id)
                { File.WriteAllText(Path.Combine(root, "healthy"), job.id); accepted = true; }
            }
            catch (Exception ex) { if (ex is OutOfMemoryException) throw; }
            if (accepted) voice.Enqueue(false, null, "up_installed");
        }
        public void Cancel()
        {
            if (cancellation != null) { cancellation.Cancel(); cancellation.Dispose(); cancellation = null; }
            bool wasDownloading = IsDownloading;
            if (operation != null) StopCoroutine(operation); operation = null; IsChecking = IsDownloading = false; EndBackground();
            if (request != null) { request.Abort(); request.Dispose(); request = null; }
            if (helper != null && !handedOff)
            { try { if (!helper.HasExited) helper.Kill(); } catch (InvalidOperationException) { } }
            if (helper != null) { helper.Dispose(); helper = null; }
            if (wasDownloading && downloadRoot != null)
            {
                foreach (string name in new[] { "package.zip", "SHA256SUMS.txt" })
                { try { string path = Path.Combine(downloadRoot, name); if (File.Exists(path)) File.Delete(path); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
            }
        }
        private IEnumerator Transfer(string url, string path, long expectedSize, CancellationToken cancel, Action<int> progress, Action<bool> completed)
        {
            using (request = new UnityWebRequest(url, "GET"))
            {
                request.downloadHandler = new DownloadHandlerFile(path) { removeFileOnAbort = true }; request.timeout = 1800;
                request.SetRequestHeader("User-Agent", "WonderSoundKingdom/" + Application.version);
                if (cancel.IsCancellationRequested) { request.Dispose(); request = null; completed(false); yield break; }
                var download = request.SendWebRequest(); int previous = -1; ulong lastBytes = 0; float lastChange = Time.realtimeSinceStartup;
                while (!download.isDone)
                {
                    ulong size = request.downloadedBytes;
                    if (size != lastBytes) { lastBytes = size; lastChange = Time.realtimeSinceStartup; }
                    if (cancel.IsCancellationRequested || size > (ulong)expectedSize || Time.realtimeSinceStartup - lastChange > 120) { request.Abort(); break; }
                    int percent = (int)Math.Min(99, size * 100 / (ulong)expectedSize);
                    if (percent != previous) { previous = percent; progress(percent); }
                    yield return null;
                }
                bool success = !cancel.IsCancellationRequested && request.result == UnityWebRequest.Result.Success && request.downloadedBytes == (ulong)expectedSize;
                request.Dispose(); request = null; completed(success);
            }
        }
        private void OnDestroy() { Cancel(); }
    }
}
