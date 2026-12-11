using System;
using UnityEngine;

// Seller goods never get deleted for lack of room.
//
// The game puts a seller's goods on the front counter and destroys anything
// that doesn't fit, so things you left there (the newspaper, items you set
// down) used to cost you part of their offer. Now the counter grows upward,
// one row at a time, until everything fits. Nothing on it moves: the new row
// opens on top. When the top row is empty again the counter shrinks back down
// to its normal size. The front counter isn't part of the save, so the extra
// rows never reach your save file.
public static class CounterRoom
{
    private const int BaseWidth = 18;
    private const int BaseHeight = 4;
    public const int PageRows = BaseHeight; // a stock page is one counter's worth
    private const int MaxExtraRows = 6;

    public static int ExtraRows
    {
        get
        {
            GameGridInventory f = Front();
            return f == null ? 0 : Math.Max(0, f.inventoryShape.height - BaseHeight);
        }
    }

    // The December game update pages a seller's overflow onto "stock pages"
    // itself. When it does, the counter stays as it is; growing it there only
    // leaves an empty page. Game versions without paging have no
    // StockPageHelper: the call below then fails to load once and paging is
    // treated as off. (A direct call, not a lookup by name: the game's mod
    // scanner refuses by-name lookups of types its version doesn't have.)
    private static bool _noPaging;

    public static bool GamePages(bool owned)
    {
        if (_noPaging)
        {
            return false;
        }

        try
        {
            return IsPagingFor(owned);
        }
        catch (Exception)
        {
            _noPaging = true;
            return false;
        }
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool IsPagingFor(bool owned)
    {
        return StockPageHelper.IsPagingFor(owned);
    }

    private static GameGridInventory Front()
    {
        EmporiumEntry e = EmporiumEntry.Instance;
        if (e == null || e.frontInvinvElement == null)
        {
            return null;
        }

        GameGridInventory f = e.frontInvinvElement;
        // Dr Jackson's shop reshapes this grid to 14x21; leave that alone.
        return f.inventoryShape != null && f.inventoryShape.width == BaseWidth && f.inventoryShape.height >= BaseHeight ? f : null;
    }

    // Adds one empty row on top of the counter. Items keep their place on screen.
    public static bool Grow()
    {
        GameGridInventory f = Front();
        if (f == null || f.inventoryShape.height >= BaseHeight + MaxExtraRows)
        {
            return false;
        }

        Reshape(f, f.inventoryShape.height + 1, 1);
        return true;
    }

    // Removes empty rows from the top until the counter is back to normal size.
    public static void ShrinkIfEmptyTop()
    {
        GameGridInventory f = Front();
        while (f != null && f.inventoryShape.height > BaseHeight && TopRowEmpty(f))
        {
            Reshape(f, f.inventoryShape.height - 1, -1);
        }
    }

    private static bool TopRowEmpty(GameGridInventory f)
    {
        foreach (GameItem it in f.childItems)
        {
            if (it != null && it.modifiedShape != null && it.modifiedShape.minY <= 0)
            {
                return false;
            }
        }

        return true;
    }

    private static void Reshape(GameGridInventory f, int height, int dy)
    {
        f.SetShape(BaseWidth, height);
        foreach (GameItem it in f.childItems)
        {
            if (it == null || it.modifiedShape == null)
            {
                continue;
            }

            GridShape s = it.modifiedShape;
            it.modifiedShape = new GridShapeBuilder(s).SetPosition(s.minX, s.minY + dy).Build();
            it.ValidateShapeState();
            it.Validate();
        }

        f.Validate();
        EmporiumEntry e = EmporiumEntry.Instance;
        PixelWindow w = e.frontInvWindow;
        if (w != null)
        {
            // The window hangs from its top-left corner: lift it by the new row
            // so the counter grows up and its bottom edge stays on the counter.
            int grid = UISettings.current != null ? UISettings.current.gridSize : 16;
            Vector2 p = w.rectTransform.anchoredPosition;
            w.rectTransform.anchoredPosition = new Vector2(p.x, p.y + dy * grid);
            w.Validate();
        }
    }

    // The game is about to destroy seller goods that didn't fit: add rows and retry.
    public static bool Rescue(GameItem item)
    {
        GameGridInventory f = Front();
        if (f == null || item == null || item.parentInventory != null || item.unitCount <= 0)
        {
            return false;
        }

        while (item.parentInventory == null && Grow())
        {
            GraphUtils.TryAcceptAll(f, item);
        }

        return item.parentInventory != null;
    }
}

// The by-name version skips the whole offer when the counter has no free cell.
[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "TryAddDirectSellingItemToTable", new Type[] { typeof(string), typeof(bool), typeof(bool), typeof(bool), typeof(int) })]
public static class CounterRoomIdPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix(bool isOwend)
    {
        if (isOwend)
        {
            return;
        }

        ModSafety.Try("CounterRoomIdPatch.Prefix", () =>
        {
            EmporiumEntry e = EmporiumEntry.Instance;
            if (e != null && e.frontInvinvElement != null && !e.frontInvinvElement.CanTakeAnything() && !CounterRoom.GamePages(false))
            {
                CounterRoom.Grow();
            }
        });
    }
}

// Every "front counter full" loss goes through here; grow the counter instead.
[HarmonyLib.HarmonyPatch(typeof(GraphUtils), "DestroyIfUnplaced")]
public static class CounterRoomRescuePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static bool Prefix(GameItem item, string context, ref bool __result)
    {
        if (context == null || context.IndexOf("front counter full", StringComparison.Ordinal) < 0)
        {
            return true;
        }

        bool saved = ModSafety.TryGet("CounterRoomRescuePatch.Prefix", () => CounterRoom.Rescue(item), false);
        if (saved)
        {
            __result = true;
            return false;
        }

        return true;
    }
}

// The game's stock pages (December update) lay a held page out on the front
// counter when you turn the page or finish a purchase. If your own things fill
// the counter the page doesn't fit, and its goods stay on a page that is never
// shown, then go when the customer leaves ("stock page 2/2 is empty"). Before
// a page is laid out, the counter gets a page's worth of empty rows on top;
// whatever stays unused shrinks away again. Game versions without stock pages
// skip these two patches.
public static class CounterRoomPages
{
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static void MakeRoom()
    {
        EmporiumEntry e = EmporiumEntry.Instance;
        StoreClient c = Supplier.AtCounter();
        if (e == null || e.frontInvinvElement == null || c == null || !StockPageHelper.HasHeldStock(c))
        {
            return;
        }

        bool yours = false;
        foreach (GameItem it in e.frontInvinvElement.childItems)
        {
            if (it != null && GeneralHelper.IsItemOwned(it))
            {
                yours = true;
                break;
            }
        }

        for (int i = 0; yours && i < CounterRoom.PageRows && CounterRoom.Grow(); i++)
        {
        }
    }
}

[HarmonyLib.HarmonyPatch(typeof(StockPageHelper), "ShowPageByOffset")]
public static class CounterRoomPageTurnPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix() { ModSafety.Try("CounterRoomPageTurnPatch.Prefix", CounterRoomPages.MakeRoom); }

    public static void Postfix() { ModSafety.Try("CounterRoomPageTurnPatch.Postfix", CounterRoom.ShrinkIfEmptyTop); }
}

[HarmonyLib.HarmonyPatch(typeof(StockPageHelper), "OnPurchaseDone")]
public static class CounterRoomPagePurchasePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix() { ModSafety.Try("CounterRoomPagePurchasePatch.Prefix", CounterRoomPages.MakeRoom); }

    public static void Postfix() { ModSafety.Try("CounterRoomPagePurchasePatch.Postfix", CounterRoom.ShrinkIfEmptyTop); }
}

// Once the top row is clear again, the counter shrinks back.
[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "RemovedItemToClientArea")]
public static class CounterRoomShrinkPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        ModSafety.Try("CounterRoomShrinkPatch.Postfix", CounterRoom.ShrinkIfEmptyTop);
    }
}

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "BeginDay")]
public static class CounterRoomDayPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        ModSafety.Try("CounterRoomDayPatch.Postfix", CounterRoom.ShrinkIfEmptyTop);
    }
}
