using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using WonderSound.Core;

namespace WonderSound
{
    public sealed partial class GameFlowManager
    {
        private StoryWorkshopSession storyWorkshop;
        private int storyWorkshopStage;
        private bool storyWorkshopPlaying;

        private void StartStoryWorkshop()
        {
            storyWorkshop = new StoryWorkshopSession(content.storyWorkshop);
            ShowStoryWorkshopStage(0, true);
        }

        private void ShowStoryWorkshopStage(int stage, bool announce = false)
        {
            if (storyWorkshop == null) { StartStoryWorkshop(); return; }
            storyWorkshopStage = Mathf.Clamp(stage, 0, 3);
            var entries = new List<MenuEntry>();
            string title, description, heading, details;

            if (storyWorkshopStage == 0)
            {
                title = "声音故事工坊 · 选地点";
                description = "第一步：挑一个故事发生的地方。";
                heading = "第一张故事卡 · 地点";
                details = "森林小路 · 神秘海洋 · 记忆城堡";
                for (int i = 0; i < content.storyWorkshop.scenes.Length; i++)
                {
                    int choice = i;
                    StoryWorkshopSceneChoice item = content.storyWorkshop.scenes[i];
                    entries.Add(new MenuEntry(item.label, new[] { item.speechKey }, () => ChooseWorkshopScene(choice)));
                }
            }
            else if (storyWorkshopStage == 1)
            {
                title = "声音故事工坊 · 选伙伴";
                description = "第二步：邀请一位动物朋友。";
                heading = "第二张故事卡 · 动物朋友";
                details = "故事地点：" + storyWorkshop.Scene.label + "\n选择一位朋友加入。";
                for (int i = 0; i < content.storyWorkshop.companions.Length; i++)
                {
                    int choice = i;
                    StoryWorkshopCardChoice item = content.storyWorkshop.companions[i];
                    entries.Add(new MenuEntry(item.label, new[] { item.speechKey }, () => ChooseWorkshopCompanion(choice)));
                }
            }
            else if (storyWorkshopStage == 2)
            {
                title = "声音故事工坊 · 选声音";
                description = "第三步：挑一种特别声音，点缀你的故事。";
                heading = "第三张故事卡 · 特别声音";
                details = "故事地点：" + storyWorkshop.Scene.label + "\n动物朋友：" + storyWorkshop.Companion.label + "\n再添一声惊喜！";
                for (int i = 0; i < content.storyWorkshop.sounds.Length; i++)
                {
                    int choice = i;
                    StoryWorkshopCardChoice item = content.storyWorkshop.sounds[i];
                    entries.Add(new MenuEntry(item.label, new[] { item.speechKey }, () => ChooseWorkshopSound(choice)));
                }
            }
            else
            {
                title = "声音故事工坊 · 你的故事";
                description = "三张声音卡已经拼好，可以听听你的故事。";
                heading = "我的声音故事";
                details = "故事地点：" + storyWorkshop.Scene.label + "\n动物朋友：" + storyWorkshop.Companion.label + "\n特别声音：" + storyWorkshop.Sound.label;
                entries.Add(Entry("播放我的故事", "story_workshop_play", PlayStoryWorkshop));
                entries.Add(Entry("重新搭一个故事", "story_workshop_remix", StartStoryWorkshop));
            }

            if (storyWorkshopStage > 0 && storyWorkshopStage < 3)
                entries.Add(Entry("返回上一步", "back", () => ShowStoryWorkshopStage(storyWorkshopStage - 1)));
            entries.Add(Entry("返回王国", "home_return", () => ShowHome()));
            string announcement = announce ? "story_workshop_intro" : storyWorkshopStage == 1 ? "story_workshop_companion_prompt" : storyWorkshopStage == 2 ? "story_workshop_sound_prompt" : null;
            Menu(KingdomScreen.StoryWorkshop, title, description, entries, "forest", announcement);
            view.StoryWorkshopPanel(heading, details, storyWorkshopStage == 3
                ? "按 L 或选择播放，听听地点、朋友和声音卡拼成的故事。"
                : "用上下选择，回车或手柄下方按钮确认。按 Esc 返回王国。");
        }

        private void ChooseWorkshopScene(int index)
        {
            if (!storyWorkshop.SelectScene(index)) return;
            ShowStoryWorkshopStage(1);
        }

        private void ChooseWorkshopCompanion(int index)
        {
            if (!storyWorkshop.SelectCompanion(index)) return;
            ShowStoryWorkshopStage(2);
        }

        private void ChooseWorkshopSound(int index)
        {
            if (!storyWorkshop.SelectSound(index)) return;
            ShowStoryWorkshopStage(3);
            voice.Say(storyWorkshop.Scene.speechKey, storyWorkshop.Companion.speechKey, storyWorkshop.Sound.speechKey, "story_workshop_play");
        }

        private void PlayStoryWorkshop()
        {
            if (storyWorkshop == null || !storyWorkshop.Ready) return;
            StopGuidance();
            voice.Clear();
            storyWorkshopPlaying = true;
            guidance = StartCoroutine(StoryWorkshopPlayback());
        }

        private IEnumerator StoryWorkshopPlayback()
        {
            yield return SpeakWorkshop(storyWorkshop.OpeningKey);
            yield return SpeakWorkshop(storyWorkshop.Scene.narrationKey);
            yield return SpeakWorkshop(storyWorkshop.Companion.speechKey);
            yield return audioService.Cue(storyWorkshop.Companion.cue);
            yield return SpeakWorkshop(storyWorkshop.Sound.speechKey);
            yield return audioService.Cue(storyWorkshop.Sound.cue);
            yield return SpeakWorkshop(storyWorkshop.EndingKey);
            storyWorkshopPlaying = false;
            guidance = null;
            if (screen == KingdomScreen.StoryWorkshop)
                view.StoryWorkshopPanel("我的声音故事", "故事地点：" + storyWorkshop.Scene.label + "\n动物朋友：" + storyWorkshop.Companion.label + "\n特别声音：" + storyWorkshop.Sound.label,
                    "故事播放完啦。可以再听一次，也可以重新搭一个故事。");
        }

        private IEnumerator SpeakWorkshop(string key)
        {
            bool completed = false;
            voice.SayThen(() => completed = true, key);
            while (!completed) yield return null;
        }
    }
}
