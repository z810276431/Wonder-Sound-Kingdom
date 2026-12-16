using System;
using System.Collections.Generic;
using UnityEngine;
using WonderSound.Core;

namespace WonderSound
{
    public sealed partial class GameFlowManager
    {
        private string readyUpdateJob;
        private int updateSpokenPercent = -25;
        private int updateNotePage;
        private string updateStageText;
        private bool UpdateScreen { get { return screen == KingdomScreen.Updates || screen == KingdomScreen.UpdateConfirm || screen == KingdomScreen.UpdateDownload || screen == KingdomScreen.UpdateInstalling; } }
        private void ShowUpdates(bool announce = true)
        {
            string description = "当前版本 " + Application.version + " · 确认后自动下载并安装，星星与进度保留。";
            if (lastUpdate != null && lastUpdate.status == UpdateStatus.Available) description = "发现新版 " + lastUpdate.version + " · " + Math.Ceiling(lastUpdate.package.size / 1048576d) + " MB · 安装时会自动重启游戏";
            var entries = new List<MenuEntry>();
            if (lastUpdate != null && lastUpdate.status == UpdateStatus.Available) entries.Add(Entry("查看并确认更新", "up_review", ConfirmUpdatePage));
            entries.Add(Entry("检查新版本", "update_check", CheckUpdates));
            entries.Add(Entry("打开官方更新页面", "update_open", OpenUpdatePage));
            entries.Add(Entry("返回王国", "back", () => ShowHome()));
            Menu(KingdomScreen.Updates, "让王国继续长大", description, entries, "forest", announce ? "up_intro" : null);
            if (lastUpdate != null) view.UpdatePanel(lastUpdate.notes, 0, "当前 " + Application.version + " → " + lastUpdate.version);
        }
        private void CheckUpdates()
        {
            updates.Cancel(); lastUpdate = null; ShowUpdates(false); voice.Say("update_checking");
            updates.Check(result => {
                if (screen != KingdomScreen.Updates) return;
                lastUpdate = result; updateNotePage = 0; ShowUpdates(false);
                voice.Say(result.status == UpdateStatus.Available ? "up_available" : result.status == UpdateStatus.Current ? "update_latest" : result.status == UpdateStatus.Unavailable ? "up_unavailable" : result.status == UpdateStatus.Invalid ? "up_invalid" : "update_network_error");
                if (result.status == UpdateStatus.Available) SpeakUpdateVersion();
            });
        }
        private void SpeakUpdateVersion()
        {
            var words = new List<string> { "up_version" };
            foreach (char c in lastUpdate.version.TrimStart('v')) words.Add(c == '.' ? "up_dot" : "n" + c);
            voice.Enqueue(false, null, words.ToArray());
        }
        private void ConfirmUpdatePage()
        {
            if (lastUpdate == null || lastUpdate.status != UpdateStatus.Available) { ShowUpdates(); return; }
            Menu(KingdomScreen.UpdateConfirm, "确认更新到 " + lastUpdate.version, "下载约 " + Math.Ceiling(lastUpdate.package.size / 1048576d) + " MB；校验成功后保存进度并自动重启。", new List<MenuEntry> {
                Entry("确认更新：下载并安装", "up_confirm", BeginUpdateDownload),
                Entry("下一页更新说明", "up_notes_next", () => { updateNotePage++; view.UpdatePanel(lastUpdate.notes, updateNotePage, "新版 " + lastUpdate.version); }),
                Entry("上一页更新说明", "up_notes_previous", () => { updateNotePage = Math.Max(0, updateNotePage - 1); view.UpdatePanel(lastUpdate.notes, updateNotePage, "新版 " + lastUpdate.version); }),
                Entry("暂不更新", "up_later", () => ShowUpdates())
            }, "collection", "up_confirm_intro");
            view.UpdatePanel(lastUpdate.notes, updateNotePage, "当前 " + Application.version + " → " + lastUpdate.version);
        }
        private void BeginUpdateDownload()
        {
            if (!updates.CanInstall) { voice.Say("up_editor"); return; }
            if (!save.SaveProgress() || !save.SaveSettings()) { voice.Say("up_save_failed"); return; }
            readyUpdateJob = null; updateSpokenPercent = -25; updateStageText = "正在下载";
            Menu(KingdomScreen.UpdateDownload, "正在准备新版王国", "可以取消；下载和校验期间仍保留当前版本。", new List<MenuEntry> {
                Entry("取消更新", "up_cancel", CancelUpdate), Entry("播报当前进度", "up_progress", ReadUpdateProgress)
            }, "collection", "up_downloading");
            view.UpdatePanel("下载完成后会校验 SHA-256，再保存进度、退出并安装新版。", 0, "正在下载 0%");
            updates.Download(lastUpdate, progress => {
                if (screen != KingdomScreen.UpdateDownload) return;
                if (progress.phase == UpdatePhase.Failed || progress.phase == UpdatePhase.Cancelled)
                {
                    updates.Cancel(); ShowUpdates(false); voice.Say(progress.phase == UpdatePhase.Cancelled ? "up_cancelled" : "up_failed"); return;
                }
                updateStageText = progress.phase == UpdatePhase.Downloading ? "正在下载 " + progress.percent + "%" : "正在校验安装包";
                view.UpdatePanel("请稍等。当前版本与存档都保留在本机。", 0, updateStageText);
                if (progress.phase == UpdatePhase.Downloading && progress.percent >= updateSpokenPercent + 25)
                { updateSpokenPercent = progress.percent / 25 * 25; voice.Enqueue(false, null, "up_downloading", "volume_" + updateSpokenPercent); }
                else if (progress.phase == UpdatePhase.Verifying) voice.Say("up_verifying");
                else if (progress.phase == UpdatePhase.Ready) { readyUpdateJob = progress.jobFile; BeginUpdateInstall(); }
            });
        }
        private void BeginUpdateInstall()
        {
            if (!save.SaveProgress() || !save.SaveSettings()) { updates.Cancel(); ShowUpdates(false); voice.Say("up_save_failed"); return; }
            Menu(KingdomScreen.UpdateInstalling, "正在安装更新", "准备完成后自动关闭游戏并启动新版。旧版本保留备份。", new List<MenuEntry> {
                Entry("取消更新", "up_cancel", CancelUpdate)
            }, "collection", "up_installing");
            updateStageText = "正在解压；随后自动重启";
            view.UpdatePanel("无需手动解压或复制文件。请不要关闭电脑。", 0, updateStageText);
            voice.Say("up_installing");
            updates.Install(readyUpdateJob, prepared => {
                if (screen != KingdomScreen.UpdateInstalling) return;
                if (!prepared) { ShowUpdates(false); voice.Say("up_failed"); return; }
                Shutdown();
            });
        }
        private void ReadUpdateProgress()
        {
            voice.Say(screen == KingdomScreen.UpdateInstalling ? "up_installing" : updateStageText == "正在校验安装包" ? "up_verifying" : "up_downloading");
            if (screen == KingdomScreen.UpdateDownload && updateSpokenPercent >= 0) voice.Enqueue(false, null, "volume_" + updateSpokenPercent);
        }
        private void CancelUpdate() { updates.Cancel(); readyUpdateJob = null; ShowUpdates(false); voice.Say("up_cancelled"); }
        private void OpenUpdatePage()
        {
            string page = lastUpdate != null && UpdatePolicy.IsOfficialReleaseUrl(lastUpdate.page) ? lastUpdate.page : UpdatePolicy.GiteeReleasesPage;
            Application.OpenURL(page); voice.Say("update_opened");
        }
        private bool HandleUpdateCommand(GameCommand command)
        {
            if (!UpdateScreen) return false;
            if (command == GameCommand.Help) { voice.Say("up_help"); return true; }
            if (command == GameCommand.Cancel || command == GameCommand.Pause)
            {
                if (screen == KingdomScreen.UpdateDownload || screen == KingdomScreen.UpdateInstalling) CancelUpdate();
                else if (screen == KingdomScreen.UpdateConfirm) ShowUpdates();
                else { updates.Cancel(); ShowHome(); }
                return true;
            }
            return false;
        }
    }
}
