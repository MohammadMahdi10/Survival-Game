using UnityEngine;

public sealed class CharacterArmData : ScriptableObject
{
    [System.Serializable]
    public class Part
    {
        public Mesh source;
        public Mesh arm;
        public string path;
        public string rendererName;
    }

    public Part[] parts;
}
