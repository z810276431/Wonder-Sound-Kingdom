using System;
using UnityEngine;
using WonderSound.Core;

namespace WonderSound
{
    [CreateAssetMenu(menuName = "Wonder Sound/Game Content")]
    public sealed class GameContent : ScriptableObject
    {
        public ForestLevelData[] forestLevels;
        public RegionDefinition[] regions;
        public LearningLesson[] lessons;
        public LearningWord[] lexicon;
        public string[] animalAnswers;
        public Melody[] melodies;
    }
    [Serializable]
    public sealed class Melody { public int[] notes; }
}
