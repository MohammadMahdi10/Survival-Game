using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class ChestRecord
{
    public Vector3 position;
    public Quaternion rotation;
    public ItemStack[] items = new ItemStack[StorageChest.Size];
}

[DisallowMultipleComponent]
public sealed class ChestWorld : MonoBehaviour
{
    [Serializable]
    private sealed class SaveData
    {
        public int version;
        public List<ChestRecord> chests;
    }

    private string key;
    private SaveData data;
    private bool dirty;
    private float saveAt;
    private int seed;
    private bool attempted;
    private readonly List<StorageChest> live = new();
    public bool Loaded { get; private set; }

    public void Ready(int currentSeed, GameObject prefab)
    {
        if (!prefab || (attempted && currentSeed == seed)) return;
        if (Loaded && !Flush()) return;
        foreach (var chest in live)
        {
            if (!chest) continue;
            chest.gameObject.SetActive(false);
            Destroy(chest.gameObject);
        }
        live.Clear();
        Loaded = false;
        attempted = true;
        seed = currentSeed;
        key = "Chests.v1." + gameObject.scene.name + "." + seed;
        try
        {
            data = PlayerPrefs.HasKey(key)
                ? JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString(key))
                : new SaveData { version = 1, chests = new List<ChestRecord>() };
            if (data == null || data.version != 1 || data.chests == null) throw new FormatException();
            foreach (var record in data.chests)
            {
                if (record == null || record.items == null || record.items.Length != StorageChest.Size)
                    throw new FormatException();
                foreach (var stack in record.items)
                    if (stack.count < 0 || stack.count > ItemInfo.MaxStack(stack.type) ||
                        !Enum.IsDefined(typeof(ItemType), stack.type)) throw new FormatException();
            }
            foreach (var record in data.chests)
            {
                var obj = Instantiate(prefab, record.position, record.rotation);
                obj.AddComponent<PlacedBuildingPiece>().Setup(ItemType.Chest);
                Attach(obj, record);
            }
            Loaded = true;
        }
        catch (Exception error)
        {
            Debug.LogError("Could not restore chests. Original save retained. " + error, this);
        }
    }

    private void Attach(GameObject obj, ChestRecord record)
    {
        var chest = obj.AddComponent<StorageChest>();
        chest.Bind(this, record);
        live.Add(chest);
    }

    public bool Register(GameObject obj)
    {
        if (!Loaded) return false;
        var record = new ChestRecord { position = obj.transform.position, rotation = obj.transform.rotation };
        data.chests.Add(record);
        MarkDirty();
        if (!Flush())
        {
            data.chests.Remove(record);
            return false;
        }
        Attach(obj, record);
        return true;
    }

    public bool Remove(StorageChest chest)
    {
        if (!Loaded || !chest || !data.chests.Remove(chest.Record)) return false;
        MarkDirty();
        if (!Flush())
        {
            data.chests.Add(chest.Record);
            return false;
        }
        live.Remove(chest);
        return true;
    }

    public void MarkDirty()
    {
        if (!dirty) saveAt = Time.unscaledTime + .4f;
        dirty = true;
    }

    public bool Flush()
    {
        if (!dirty) return true;
        if (!Loaded) return false;
        try
        {
            PlayerPrefs.SetString(key, JsonUtility.ToJson(data));
            PlayerPrefs.Save();
            dirty = false;
            return true;
        }
        catch (Exception error)
        {
            saveAt = Time.unscaledTime + 10f;
            Debug.LogError("Chest save failed. Check local storage. " + error, this);
            return false;
        }
    }

    private void Update() { if (dirty && Time.unscaledTime >= saveAt) Flush(); }
    private void OnApplicationFocus(bool focus) { if (!focus) Flush(); }
    private void OnApplicationPause(bool pause) { if (pause) Flush(); }
    private void OnDisable() => Flush();
    private void OnApplicationQuit() => Flush();
}
