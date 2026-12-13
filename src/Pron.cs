using System;
using System.Linq;

// Pronouns for one person: lines about someone use their face (or role) to
// say she / he, and "they" only when neither tells.
// Tokens: {They} {they} {them} {their} {are} {were} {is}
public static class Pron
{
    public static string Fill(Person p, string text)
    {
        int g = p != null ? People.Gender(p.Sprite, p.Role) : 0;
        return Apply(g, text);
    }

    public static string Fill(string name, string text)
    {
        Person p = string.IsNullOrEmpty(name) ? null : People.State.All.Values.FirstOrDefault(q => q.Name == name);
        return Fill(p, text);
    }

    public static string Apply(int g, string text)
    {
        if (string.IsNullOrEmpty(text) || text.IndexOf('{') < 0)
        {
            return text;
        }

        // Portuguese lines use their own tokens (tools/ptbr/GUIDE.md).
        string lang = Tr.Language;
        if (lang != null && lang.StartsWith("pt", StringComparison.Ordinal))
        {
            bool f = g > 0;
            text = text
                .Replace("{They}", f ? "Ela" : "Ele")
                .Replace("{they}", f ? "ela" : "ele")
                .Replace("{them}", f ? "ela" : "ele")
                .Replace("{theirs}", f ? "dela" : "dele")
                .Replace("{their}", f ? "dela" : "dele")
                .Replace("{O}", f ? "A" : "O")
                .Replace("{o}", f ? "a" : "o")
                .Replace("{um}", f ? "uma" : "um");
            if (text.IndexOf('{') < 0)
            {
                return text;
            }
        }

        // Spanish lines carry no tokens; a bare token the code adds (a name's
        // pronoun on its own) still needs a Spanish word.
        if (lang != null && lang.StartsWith("es", StringComparison.Ordinal))
        {
            bool f = g > 0;
            text = text
                .Replace("{They're}", f ? "Ella está" : "Él está").Replace("{they're}", f ? "ella está" : "él está")
                .Replace("{They}", f ? "Ella" : "Él").Replace("{they}", f ? "ella" : "él").Replace("{them}", f ? "ella" : "él")
                .Replace("{theirs}", "suyo").Replace("{their}", "su")
                .Replace("{are}", "").Replace("{were}", "").Replace("{is}", "").Replace("{s}", "");
            if (text.IndexOf('{') < 0)
            {
                return text;
            }
        }

        // Chinese: he/she/they, and no verb agreement.
        if (lang != null && lang.StartsWith("zh", StringComparison.Ordinal))
        {
            string who = g > 0 ? "她" : g < 0 ? "他" : "他们";
            text = text
                .Replace("{They're}", who).Replace("{they're}", who)
                .Replace("{They}", who).Replace("{they}", who).Replace("{them}", who)
                .Replace("{theirs}", who + "的").Replace("{their}", who + "的")
                .Replace("{are}", "").Replace("{were}", "").Replace("{is}", "").Replace("{s}", "");
            if (text.IndexOf('{') < 0)
            {
                return text;
            }
        }

        // Korean: 그 / 그녀 (both end in a vowel, so the particle after the
        // token is the same either way), no verb agreement.
        if (lang != null && lang.StartsWith("ko", StringComparison.Ordinal))
        {
            string who = g > 0 ? "그녀" : "그";
            text = text
                .Replace("{They're}", who).Replace("{they're}", who)
                .Replace("{They}", who).Replace("{they}", who).Replace("{them}", who)
                .Replace("{theirs}", who + "의 것").Replace("{their}", who + "의")
                .Replace("{are}", "").Replace("{were}", "").Replace("{is}", "").Replace("{s}", "");
            if (text.IndexOf('{') < 0)
            {
                return text;
            }
        }

        // French uses its own tokens (tools/fr/GUIDE.md): il/elle, lui/elle
        // after a preposition, le/la, un/une and the feminine -e.
        if (lang != null && lang.StartsWith("fr", StringComparison.Ordinal))
        {
            bool f = g > 0;
            text = text
                .Replace("{They}", f ? "Elle" : "Il")
                .Replace("{they}", f ? "elle" : "il")
                .Replace("{them}", f ? "elle" : "lui")
                .Replace("{Le}", f ? "La" : "Le")
                .Replace("{le}", f ? "la" : "le")
                .Replace("{un}", f ? "une" : "un")
                .Replace("{e}", f ? "e" : "");
            if (text.IndexOf('{') < 0)
            {
                return text;
            }
        }

        bool one = g != 0;
        return text
            .Replace("{They're}", g > 0 ? "She's" : g < 0 ? "He's" : "They're")
            .Replace("{they're}", g > 0 ? "she's" : g < 0 ? "he's" : "they're")
            .Replace("{They}", g > 0 ? "She" : g < 0 ? "He" : "They")
            .Replace("{they}", g > 0 ? "she" : g < 0 ? "he" : "they")
            .Replace("{them}", g > 0 ? "her" : g < 0 ? "him" : "them")
            .Replace("{theirs}", g > 0 ? "hers" : g < 0 ? "his" : "theirs")
            .Replace("{their}", g > 0 ? "her" : g < 0 ? "his" : "their")
            .Replace("{are}", one ? "is" : "are")
            .Replace("{were}", one ? "was" : "were")
            .Replace("{is}", one ? "is" : "are")
            .Replace("{s}", one ? "s" : "");
    }
}
