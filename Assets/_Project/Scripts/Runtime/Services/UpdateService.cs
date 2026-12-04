using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;
using WonderSound.Core;

namespace WonderSound
{
    public enum UpdateStatus { Available, Current, Unavailable, NetworkError, Invalid }
    public sealed class UpdateResult
    {
        public UpdateStatus status;
        public string version;
        public string notes;
        public string page = UpdatePolicy.ReleasesPage;
    }
    [Serializable] public sealed class GitHubRelease
    {
        public string tag_name;
        public string html_url;
        public string body;
        public bool prerelease;
        public bool draft;
    }
    public sealed class UpdateService : MonoBehaviour
    {
        private UnityWebRequest request;
        private Coroutine check;
        public bool IsChecking { get { return check != null; } }
        public void Check(Action<UpdateResult> completed)
        {
            Cancel();
            check = StartCoroutine(Fetch(completed));
        }
        private IEnumerator Fetch(Action<UpdateResult> completed)
        {
            yield return null;
            UpdateResult result;
            using (request = UnityWebRequest.Get(UpdatePolicy.LatestApi))
            {
                request.timeout = 15;
                request.SetRequestHeader("Accept", "application/vnd.github+json");
                request.SetRequestHeader("X-GitHub-Api-Version", "2022-11-28");
                request.SetRequestHeader("User-Agent", "WonderSoundKingdom/" + Application.version);
                yield return request.SendWebRequest();
                if (request.responseCode == 404 || request.responseCode == 401 || request.responseCode == 403)
                    result = new UpdateResult { status = UpdateStatus.Unavailable };
                else if (request.result != UnityWebRequest.Result.Success)
                    result = new UpdateResult { status = UpdateStatus.NetworkError };
                else result = Parse(request.downloadHandler.text, Application.version);
            }
            request = null; check = null;
            if (completed != null) completed(result);
        }
        public static UpdateResult Parse(string json, string current)
        {
            try
            {
                GitHubRelease release = JsonUtility.FromJson<GitHubRelease>(json);
                Version version;
                if (release == null || release.draft || release.prerelease || !UpdatePolicy.TryVersion(release.tag_name, out version) ||
                    !UpdatePolicy.IsOfficialReleaseUrl(release.html_url)) return new UpdateResult { status = UpdateStatus.Invalid };
                return new UpdateResult { status = UpdatePolicy.IsNewer(current, release.tag_name) ? UpdateStatus.Available : UpdateStatus.Current,
                    version = release.tag_name, notes = release.body ?? "", page = release.html_url };
            }
            catch (ArgumentException) { return new UpdateResult { status = UpdateStatus.Invalid }; }
        }
        public void Cancel()
        {
            if (check != null) StopCoroutine(check);
            check = null;
            if (request != null) { request.Abort(); request.Dispose(); request = null; }
        }
        private void OnDestroy() { Cancel(); }
    }
}
