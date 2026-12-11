using System;
using System.Collections.Generic;
using UnityEngine;

// The cut items this mod revives into scavenging loot use the game's own art.
// A game version can drop that art (the Lancewell Snub Nose Tactical's
// "revolver_short_tac" is gone from the December update), and the game then
// draws its tiny "unknown" placeholder. Every revived item is spawned once
// before its loot table is registered, and any without its picture is left out.
public static class ArtCheck
{
    public static void DropMissingArt(List<LootEntry> entries)
    {
        if (entries == null)
        {
            return;
        }

        entries.RemoveAll(e => e == null || ModSafety.TryGet("ArtCheck." + e.id, () => Missing(e.id), true));
    }

    private static bool Missing(string id)
    {
        // Too early to tell (art not loaded yet): keep it.
        if (RenderHandler.unknownSprite == null)
        {
            return false;
        }

        // Not registered yet (some revived items register a moment later): keep it.
        GameItem item = DirectoryMaster.Create<GameItem>(id);
        if (item == null)
        {
            return false;
        }

        bool missing = false;
        if (!item.useSpriteFromMod)
        {
            Sprite s = RenderHandler.LoadFromAtlas(item.spriteAtlasPath, item.spritePath);
            missing = s == null || s == RenderHandler.unknownSprite || Blank(s);
        }

        item.Destroy();
        if (missing)
        {
            Debug.LogWarning("[MoreConsequences] Revived item '" + id + "' has no art (missing or unfinished) in this game version; left out of loot.");
        }

        return missing;
    }

    // Unfinished art: the slice exists but is almost empty (the cut
    // revolvers are a few stray pixels). Item sheets are readable; the game
    // reads them the same way to build item shapes.
    private static bool Blank(Sprite s)
    {
        try
        {
            Rect r = s.textureRect;
            int solid = 0, total = 0;
            for (int y = (int)r.yMin; y < (int)r.yMax; y += 2)
            {
                for (int x = (int)r.xMin; x < (int)r.xMax; x += 2)
                {
                    total++;
                    if (s.texture.GetPixel(x, y).a > 0.1f)
                    {
                        solid++;
                    }
                }
            }

            return total > 0 && solid * 100 < total * 8;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
