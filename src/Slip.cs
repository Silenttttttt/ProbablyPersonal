using System;

// A paper slip on the counter, the same kind the game hands you after a
// report: proof of money that changed hands. Double-click it to read it.
public static class Slip
{
    public static void Give(string title, string body)
    {
        ModSafety.Try("Slip.Give", () =>
        {
            PlayerStore store = PlayerStore.Instance;
            GameItem slip = store != null ? ModHelper.SpawnItem("slip") : null;
            if (slip == null)
            {
                return;
            }

            slip.ModifyTag("SLIP_TITLE", s => s.Enable().SetString(title), false);
            slip.ModifyTag("SLIP_BODY", s => s.Enable().SetString(body), false);
            store.AddDirectSellingItemToTable(slip, true);
        });
    }

    // "Day 26" style stamp for the slip body.
    public static string Dated(string body)
    {
        StoreStation station = StoreStation.Instance;
        return (station != null ? Tr.T("Day ") + station.dayCounter + "\n\n" : "") + body;
    }
}
