using UnityEngine;

namespace LetterPlatformer.Core
{
    /// <summary>
    /// Saved progress (PlayerPrefs): how far you've got, and your best shifts/time per level (keyed by level id, so
    /// reordering levels keeps bests). Level n is playable when n == 0 or level n-1 is completed.
    /// </summary>
    public static class Progress
    {
        private const string Prefix = "lp.level.";

        /// <summary>Tests and "reset progress" use this to point at a throwaway key space.</summary>
        public static string KeySpace = "";

        private static string Key(string id, string field) => $"{Prefix}{KeySpace}{id}.{field}";

        public static bool IsCompleted(string id) => PlayerPrefs.GetInt(Key(id, "done"), 0) == 1;
        public static int BestShifts(string id) => PlayerPrefs.GetInt(Key(id, "shifts"), -1);
        public static float BestTime(string id) => PlayerPrefs.GetFloat(Key(id, "time"), -1f);

        /// <summary>Record a finish. Returns true if either best improved (or it's the first finish).</summary>
        public static bool RecordCompletion(string id, int shifts, float time)
        {
            bool first = !IsCompleted(id);
            int bs = BestShifts(id);
            float bt = BestTime(id);
            bool better = first || shifts < bs || time < bt;
            PlayerPrefs.SetInt(Key(id, "done"), 1);
            if (bs < 0 || shifts < bs) PlayerPrefs.SetInt(Key(id, "shifts"), shifts);
            if (bt < 0f || time < bt) PlayerPrefs.SetFloat(Key(id, "time"), time);
            PlayerPrefs.Save();
            return better;
        }

        public static void Clear(string id)
        {
            PlayerPrefs.DeleteKey(Key(id, "done"));
            PlayerPrefs.DeleteKey(Key(id, "shifts"));
            PlayerPrefs.DeleteKey(Key(id, "time"));
        }

        public static string FormatTime(float seconds)
        {
            if (seconds < 0f) return "-";
            int s = Mathf.FloorToInt(seconds);
            return $"{s / 60}:{s % 60:00}";
        }
    }
}
