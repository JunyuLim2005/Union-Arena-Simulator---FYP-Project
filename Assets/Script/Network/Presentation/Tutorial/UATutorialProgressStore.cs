using FYP.UA.MatchCore;
using UnityEngine;

namespace FYP.UA.Presentation
{
    public static class UATutorialProgressStore
    {
        internal static string KeyPrefix = "FYP.UA.Tutorial.Completed.";
        public static bool IsComplete(UATutorialLesson lesson) => PlayerPrefs.GetInt(KeyPrefix + (int)lesson, 0) == 1;
        public static void MarkComplete(UATutorialLesson lesson)
        {
            PlayerPrefs.SetInt(KeyPrefix + (int)lesson, 1);
            PlayerPrefs.Save();
        }
    }
}
