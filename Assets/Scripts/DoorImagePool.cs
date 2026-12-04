using System;
using System.Collections.Generic;
using UnityEngine;

public static class DoorImagePool
{
    const string Root = "DoorImages/Pixabay";

    static readonly Dictionary<string, Sprite[]> cache = new Dictionary<string, Sprite[]>();

    public static Sprite Pick(int seed, string category = null)
    {
        var sprites = Load(category);
        return sprites.Length == 0 ? null : sprites[(int)((uint)seed % (uint)sprites.Length)];
    }

    public static Sprite PickRandom(string category = null)
    {
        var sprites = Load(category);
        return sprites.Length == 0 ? null : sprites[UnityEngine.Random.Range(0, sprites.Length)];
    }

    static Sprite[] Load(string category)
    {
        string path = string.IsNullOrEmpty(category) ? Root : Root + "/" + category;
        if (!cache.TryGetValue(path, out var sprites) || sprites.Length == 0)
        {
            sprites = string.IsNullOrEmpty(category)
                ? LoadEveryCategory()
                : SortByName(Resources.LoadAll<Sprite>(path));
            cache[path] = sprites;
        }
        return sprites;
    }

    static Sprite[] LoadEveryCategory()
    {
        TextAsset categoryManifest = Resources.Load<TextAsset>(Root + "/categories");
        if (categoryManifest == null)
        {
            return SortByName(Resources.LoadAll<Sprite>(Root));
        }

        var sprites = new List<Sprite>();
        string[] categories = categoryManifest.text.Split('\n');
        foreach (string category in categories)
        {
            string folder = category.Trim();
            if (folder.Length > 0)
            {
                sprites.AddRange(SortByName(Resources.LoadAll<Sprite>(Root + "/" + folder)));
            }
        }

        return sprites.ToArray();
    }

    static Sprite[] SortByName(Sprite[] sprites)
    {
        Array.Sort(sprites, (left, right) => string.CompareOrdinal(left.name, right.name));
        return sprites;
    }
}
