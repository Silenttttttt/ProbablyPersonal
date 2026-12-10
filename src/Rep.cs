// Reputation changes made by this mod. The game pays 40 Wild favor for every
// point of Lower Levels reputation gained; the mod hands out reputation for
// kindness and kept promises far more often than the game does, which turned
// a good night into hundreds of free favor. The mod's own gains pay 10.
public static class Rep
{
    public const int FavorPerPoint = 10;

    public static void Mod(string faction, int amount, bool notify = false)
    {
        if (string.IsNullOrEmpty(faction) || amount == 0)
        {
            return;
        }

        PlayerStore store = PlayerStore.Instance;
        int before = store != null ? store.wildFavor : 0;
        StoreReputation.ModReputation(faction, amount, notify);
        if (store != null && amount > 0)
        {
            int minted = store.wildFavor - before;
            int allowed = amount * FavorPerPoint;
            if (minted > allowed)
            {
                store.wildFavor -= minted - allowed;
            }
        }
    }
}
