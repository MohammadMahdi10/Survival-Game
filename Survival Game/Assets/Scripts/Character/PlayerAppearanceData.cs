using UnityEngine;

namespace Stranded.Character
{
    /// Everything the player picked in the character creator.
    /// Stored as indices into the options/palette on CharacterAppearanceController.
    [System.Serializable]
    public class PlayerAppearanceData
    {
        public string characterName = "Survivor";

        [Range(0.9f, 1.1f)] public float height = 1f;
        [Range(0.9f, 1.1f)] public float build = 1f;

        public int skinTintIndex;
        public int eyeColorIndex;

        public int hairStyleIndex;
        public int hairColorIndex;
        public int beardIndex;

        public int topIndex;
        public int legsIndex;
        public int bootsIndex;
        public bool hoodUp = true;
        public bool shoulderPads = true;
        public bool bracers = true;
        public bool belts = true;
        public bool kneePads = true;
        public int outfitColorIndex;

        public PlayerAppearanceData Clone()
        {
            return JsonUtility.FromJson<PlayerAppearanceData>(JsonUtility.ToJson(this));
        }
    }

    /// Static save/load for the appearance (JSON in PlayerPrefs).
    public static class PlayerAppearanceStore
    {
        private const string Key = "Stranded.Appearance";
        private static PlayerAppearanceData current;

        public static bool HasSave => PlayerPrefs.HasKey(Key);

        /// The appearance the gameplay scene should use. Falls back to the save, then defaults.
        public static PlayerAppearanceData Current
        {
            get
            {
                if (current == null) current = Load() ?? new PlayerAppearanceData();
                return current;
            }
            set { current = value; }
        }

        public static void Save(PlayerAppearanceData data)
        {
            current = data;
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(data));
            PlayerPrefs.Save();
        }

        public static PlayerAppearanceData Load()
        {
            if (!HasSave) return null;
            try { return JsonUtility.FromJson<PlayerAppearanceData>(PlayerPrefs.GetString(Key)); }
            catch { return null; }
        }
    }
}

namespace Stranded.Core
{
    /// Carries "which world seed" from the menu into the gameplay scene.
    /// In your procedural generator use:
    ///     int seed = GameSession.HasSeed ? GameSession.Seed : yourInspectorSeed;
    public static class GameSession
    {
        private const string SeedKey = "Stranded.WorldSeed";

        public static int Seed { get; private set; }
        public static bool HasSeed => Seed != 0;
        public static bool IsNewGame { get; private set; }

        public static bool HasContinue =>
            PlayerPrefs.HasKey(SeedKey) && Stranded.Character.PlayerAppearanceStore.HasSave;

        public static void StartNew()
        {
            Seed = UnityEngine.Random.Range(1, int.MaxValue);
            IsNewGame = true;
            PlayerPrefs.SetInt(SeedKey, Seed);
            PlayerPrefs.Save();
        }

        public static void Continue()
        {
            Seed = PlayerPrefs.GetInt(SeedKey, 12345);
            IsNewGame = false;
        }
    }
}