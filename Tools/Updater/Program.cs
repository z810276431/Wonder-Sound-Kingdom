using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using WonderSound.Core;

namespace WonderSound.Updater
{
    public static class Program
    {
        private static Process startedGame;
        [STAThread] public static int Main(string[] args)
        {
            string root = null; UpdateJob job = null;
            try
            {
                if (args.Length != 1) throw new ArgumentException("请从游戏内确认更新。");
                string file = Path.GetFullPath(args[0]);
                using (var input = File.OpenRead(file)) job = (UpdateJob)new DataContractJsonSerializer(typeof(UpdateJob)).ReadObject(input);
                root = UpdatePackage.ValidateJob(job, file);
                if (!string.Equals(UpdatePackage.CanonicalDirectory(job.saveDirectory), UpdatePackage.CanonicalDirectory(UpdatePackage.SaveDirectory()), StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("存档目录与当前用户不匹配。");
                if (!string.Equals(Path.GetDirectoryName(Path.GetFullPath(Application.ExecutablePath)), root, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("更新器必须在已校验的更新目录运行。");
                string key;
                using (var hash = SHA256.Create()) key = BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(job.targetDirectory.ToLowerInvariant()))).Replace("-", "");
                using (var mutex = new Mutex(false, "Local\\WonderSoundUpdate-" + key))
                {
                    bool owned;
                    try { owned = mutex.WaitOne(0); } catch (AbandonedMutexException) { owned = true; }
                    if (!owned) throw new IOException("已有更新正在安装，请等待它完成。");
                    try
                    {
                        string journal = Path.Combine(root, "state.txt");
                        if (File.Exists(journal))
                        {
                            foreach (var running in Process.GetProcessesByName("WonderSoundKingdom"))
                                using (running) { try { if (string.Equals(running.MainModule.FileName, Path.Combine(job.targetDirectory, UpdatePackage.Executable), StringComparison.OrdinalIgnoreCase)) throw new IOException("请先关闭该目录中的游戏，再恢复更新。"); } catch (System.ComponentModel.Win32Exception) { } }
                            string state = File.ReadAllText(journal);
                            if (state != "complete" && state != "rolled-back") new UpdateTransaction(job, file).RecoverInterrupted();
                            if (File.Exists(Path.Combine(job.targetDirectory, UpdatePackage.Executable))) StartGame(job.targetDirectory, null);
                            return 0;
                        }
                        if (UpdatePackage.Hash(Path.Combine(root, "package.zip"), CancellationToken.None) != job.sha256) throw new InvalidDataException("更新包校验失败，旧版未改动。");
                        // Re-extract from the verified ZIP; never trust a previously written payload.
                        UpdatePackage.Extract(Path.Combine(root, "package.zip"), Path.Combine(root, "payload"), job.version, CancellationToken.None);
                        Process parent = null;
                        try { parent = Process.GetProcessById(job.parentPid); } catch (ArgumentException) { }
                        if (parent != null)
                        {
                            using (parent)
                            {
                                if (parent.StartTime.ToUniversalTime().Ticks != job.parentStartTicks || !string.Equals(parent.MainModule.FileName, Path.Combine(job.targetDirectory, UpdatePackage.Executable), StringComparison.OrdinalIgnoreCase)) throw new IOException("游戏进程已经改变，停止更新。");
                                File.WriteAllText(Path.Combine(root, "ready"), job.id);
                                if (!parent.WaitForExit(90000)) throw new IOException("游戏尚未退出，更新已停止，原版本保留。");
                            }
                        }
                        if (parent == null) File.WriteAllText(Path.Combine(root, "ready"), job.id);
                        foreach (var running in Process.GetProcessesByName("WonderSoundKingdom"))
                            using (running) { try { if (string.Equals(running.MainModule.FileName, Path.Combine(job.targetDirectory, UpdatePackage.Executable), StringComparison.OrdinalIgnoreCase)) throw new IOException("该目录还有另一份游戏在运行，停止安装。"); } catch (System.ComponentModel.Win32Exception) { } }
                        new UpdateTransaction(job, file).Install(target => {
                            startedGame = StartGame(target, file);
                            DateTime deadline = DateTime.UtcNow.AddSeconds(75);
                            while (DateTime.UtcNow < deadline)
                            {
                                if (File.Exists(Path.Combine(root, "healthy")) && File.ReadAllText(Path.Combine(root, "healthy")) == job.id && !startedGame.HasExited)
                                { Thread.Sleep(1500); return !startedGame.HasExited; }
                                if (startedGame.HasExited) return false;
                                Thread.Sleep(250);
                            }
                            return false;
                        }, () => {
                            if (startedGame != null && !startedGame.HasExited) { startedGame.Kill(); startedGame.WaitForExit(10000); }
                        }, target => StartGame(target, null));
                        File.WriteAllText(Path.Combine(root, "result.txt"), "success\n" + job.version);
                    }
                    finally { mutex.ReleaseMutex(); }
                }
                return 0;
            }
            catch (Exception error)
            {
                if (root != null && Directory.Exists(root))
                {
                    try { File.WriteAllText(Path.Combine(root, "error.txt"), error.GetType().Name + ": " + error.Message); } catch (IOException) { }
                }
                MessageBox.Show("更新没有完成。原游戏和存档已保留；如游戏已关闭，请重新打开。\n\n" + error.Message, "奇妙声音王国更新", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return 1;
            }
        }
        private static Process StartGame(string target, string jobFile)
        {
            var start = new ProcessStartInfo(Path.Combine(target, UpdatePackage.Executable)) { UseShellExecute = false, WorkingDirectory = target };
            if (jobFile != null) start.Arguments = "--wsk-update-job " + UpdatePackage.QuoteArgument(jobFile);
            return Process.Start(start);
        }
    }
}
