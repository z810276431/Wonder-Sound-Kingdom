using System;
using System.IO;
using System.Threading;
using WonderSound.Core;

namespace WonderSound.Updater
{
    // Same-volume directory renames leave the previous installation intact until startup is acknowledged.
    public sealed class UpdateTransaction
    {
        private readonly UpdateJob job;
        private readonly string root, payload, backup, journal;
        public UpdateTransaction(UpdateJob job, string jobFile)
        {
            this.job = job; root = UpdatePackage.ValidateJob(job, jobFile);
            payload = Path.Combine(root, "payload"); backup = UpdatePackage.BackupRoot(job); journal = Path.Combine(root, "state.txt");
        }
        private void State(string value) { File.WriteAllText(journal, value); }
        private void SnapshotSaves()
        {
            string snapshot = Path.Combine(root, "save-backup");
            if (Directory.Exists(snapshot)) throw new IOException("Save snapshot already exists.");
            Directory.CreateDirectory(snapshot);
            if (!Directory.Exists(job.saveDirectory)) return;
            foreach (string file in Directory.GetFiles(job.saveDirectory))
            {
                string name = Path.GetFileName(file);
                if (!name.StartsWith("save.json", StringComparison.Ordinal) && !name.StartsWith("settings.json", StringComparison.Ordinal)) continue;
                UpdatePackage.NoLinks(file); File.Copy(file, Path.Combine(snapshot, name), false);
            }
        }
        private void RestoreSaves()
        {
            string snapshot = Path.Combine(root, "save-backup");
            if (!Directory.Exists(snapshot)) return;
            Directory.CreateDirectory(job.saveDirectory);
            foreach (string file in Directory.GetFiles(snapshot))
            {
                string destination = Path.Combine(job.saveDirectory, Path.GetFileName(file));
                UpdatePackage.NoLinks(destination);
                if (File.Exists(destination)) File.Copy(destination, destination + ".update-failed-" + job.id, true);
                string temporary = destination + ".restore-" + job.id;
                File.Copy(file, temporary, true);
                if (File.Exists(destination)) File.Replace(temporary, destination, null); else File.Move(temporary, destination);
            }
        }
        public void RecoverInterrupted()
        {
            if (!File.Exists(journal)) return;
            string state = File.ReadAllText(journal);
            if (state == "complete" || state == "rolled-back") return;
            if (Directory.Exists(backup))
            {
                if (Directory.Exists(job.targetDirectory)) Directory.Move(job.targetDirectory, Path.Combine(root, "interrupted-install-" + Guid.NewGuid().ToString("N")));
                Directory.Move(backup, job.targetDirectory);
                if (state == "launching") RestoreSaves();
            }
            State("rolled-back");
        }
        public void Install(Func<string, bool> startAndAcknowledge, Action stopNew, Action<string> restartOld)
        {
            UpdatePackage.ValidateInstall(job.targetDirectory); UpdatePackage.NoLinks(payload); UpdatePackage.NoLinks(backup);
            if (Directory.Exists(backup)) throw new IOException("Previous installation already exists for this job.");
            if (File.ReadAllText(Path.Combine(job.targetDirectory, UpdatePackage.VersionFile)).Trim() != job.currentVersion.TrimStart('v')) throw new IOException("Installed version changed during download.");
            if (!Directory.Exists(payload)) throw new DirectoryNotFoundException("Missing validated payload.");
            UpdatePackage.ValidateInstall(payload);
            if (File.ReadAllText(Path.Combine(payload, UpdatePackage.VersionFile)).Trim() != job.version.TrimStart('v')) throw new InvalidDataException("Staged version changed.");
            SnapshotSaves(); bool movedOld = false, launched = false;
            try
            {
                State("prepared");
                Directory.Move(job.targetDirectory, backup); movedOld = true; State("old-moved");
                Directory.Move(payload, job.targetDirectory); State("launching"); launched = true;
                if (!startAndAcknowledge(job.targetDirectory)) throw new IOException("The new game did not acknowledge startup.");
                State("complete");
            }
            catch
            {
                if (launched) stopNew();
                if (movedOld)
                {
                    if (Directory.Exists(job.targetDirectory)) Directory.Move(job.targetDirectory, Path.Combine(root, "failed-install"));
                    Directory.Move(backup, job.targetDirectory);
                    if (launched) RestoreSaves();
                }
                State("rolled-back"); restartOld(job.targetDirectory); throw;
            }
        }
    }
}
