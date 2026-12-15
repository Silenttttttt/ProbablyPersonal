using System.Collections.Generic;
using Newtonsoft.Json;

// Counts of what happened over the run that nothing else keeps (1.0.73):
// pleas answered, citations and fines, confiscations, autopsies that cleared
// you, witnesses Wild leaned on, people who gave you up, augs Security took.
// Shown on the run summary's "Your Run" page. Saved with the run; older saves
// start counting from the version that added it.
public static class RunTally
{
    private const string SaveKey = "MoreConsequences.Tally";
    public static Dictionary<string, int> Counts = new Dictionary<string, int>();

    public static void Inc(string key, int n = 1)
    {
        if (string.IsNullOrEmpty(key) || n == 0)
        {
            return;
        }

        int v;
        Counts.TryGetValue(key, out v);
        Counts[key] = v + n;
    }

    public static int Get(string key)
    {
        int v;
        return Counts.TryGetValue(key, out v) ? v : 0;
    }

    public static void Save(Dictionary<string, string> modData)
    {
        modData[SaveKey] = JsonConvert.SerializeObject(Counts);
    }

    public static void Load(Dictionary<string, string> modData)
    {
        Counts = new Dictionary<string, int>();
        string json;
        if (modData.TryGetValue(SaveKey, out json) && !string.IsNullOrEmpty(json))
        {
            Dictionary<string, int> restored = JsonConvert.DeserializeObject<Dictionary<string, int>>(json);
            if (restored != null)
            {
                Counts = restored;
            }
        }
    }

    public static void Reset()
    {
        Counts = new Dictionary<string, int>();
    }
}
