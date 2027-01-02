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

    // A game update can remove an item outright (the 1.0.1.5 update took the
    // Titanite armor plates out again). The check above keeps ids it can't
    // find yet, so this catches them when rolled: a roll from one of the mod's
    // own tables that names an item the game doesn't have is rolled again,
    // instead of handing you the game's blank placeholder.
    private static bool _rerolling;

    public static void Register()
    {
        ModHook.OnLootRolled += OnLootRolled;
    }

    public static void Unregister()
    {
        ModHook.OnLootRolled -= OnLootRolled;
    }

    public static bool Exists(string id)
    {
        return id != null && (PreBuiltItemHelper.preBuiltItems.ContainsKey(id) || DirectoryMaster.Has<GameItem>(id));
    }

    private static void OnLootRolled(LootRollContext ctx)
    {
        if (_rerolling || ctx == null || ctx.tableId == null || !ctx.tableId.StartsWith("moreconsequences_", StringComparison.Ordinal) || Exists(ctx.itemId))
        {
            return;
        }

        ModSafety.Try("ArtCheck.OnLootRolled", () =>
        {
            string gone = ctx.itemId;
            _rerolling = true;
            try
            {
                for (int i = 0; i < 8 && !Exists(ctx.itemId); i++)
                {
                    ctx.itemId = ModHelper.RollLootTable(ctx.tableId);
                }

                // Nothing in that table is in the game any more: give one of
                // the game's own finds. Not junk, since some piles promise none.
                if (!Exists(ctx.itemId))
                {
                    ctx.itemId = LootRegistry.RollGroup(TableGroupMaster.dumpingGroundTG, t => t == "junkTable" || t.StartsWith("moreconsequences_", StringComparison.Ordinal) ? 0f : 1f);
                }
            }
            finally
            {
                _rerolling = false;
            }

            if (!Exists(ctx.itemId))
            {
                ctx.itemId = "junk";
            }

            Debug.LogWarning("[MoreConsequences] '" + gone + "' no longer exists in this game version; rolled " + ctx.itemId + " instead.");
        });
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
