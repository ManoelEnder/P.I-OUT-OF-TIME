using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

public enum Language { PortugueseBrazil = 0, English = 1, Spanish = 2 }

public static class Localization
{
    private const string Key = "Language";
    public static event Action Changed;

    public static string NativeName(Language l) => l switch
    {
        Language.English => "English",
        Language.Spanish => "Español",
        _ => "Português (Brasil)",
    };

    public static Language Current
    {
        get => (Language)Mathf.Clamp(PlayerPrefs.GetInt(Key, (int)DefaultFromSystem()), 0, 2);
        set
        {
            if (Current == value && PlayerPrefs.HasKey(Key)) return;
            PlayerPrefs.SetInt(Key, (int)value);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }

    public static void Next() => Current = (Language)(((int)Current + 1) % 3);
    public static void Previous() => Current = (Language)(((int)Current + 2) % 3);

    private static Language DefaultFromSystem() => Application.systemLanguage switch
    {
        SystemLanguage.English => Language.English,
        SystemLanguage.Spanish => Language.Spanish,
        _ => Language.PortugueseBrazil,
    };

    private static Dictionary<string, string[]> table;
    private static Regex phrases;

    private static void Build()
    {
        if (table != null) return;
        table = new Dictionary<string, string[]>();
        foreach (string[] e in Translations.Entries)
        {
            Add(e[0], e[1], e[2]);
            string up = e[0].ToUpperInvariant();
            if (up != e[0]) Add(up, e[1].ToUpperInvariant(), e[2].ToUpperInvariant());
        }

        string alt = string.Join("|", table.Keys.Where(k => k.Length >= 3 && System.Array.IndexOf(Translations.ExactOnly, k) < 0)
            .OrderByDescending(k => k.Length).Select(Regex.Escape));
        phrases = new Regex(@"(?<![\p{L}\p{N}])(?:" + alt + @")(?![\p{L}\p{N}])", RegexOptions.CultureInvariant);
    }

    private static void Add(string pt, string en, string es)
    {
        if (string.IsNullOrEmpty(pt) || table.ContainsKey(pt)) return;
        table[pt] = new[] { pt, en, es };
        if (!string.IsNullOrEmpty(en) && en != pt && !reverse.ContainsKey(en)) reverse[en] = pt;
        if (!string.IsNullOrEmpty(es) && es != pt && !reverse.ContainsKey(es)) reverse[es] = pt;
    }

    private static readonly Dictionary<string, string> reverse = new Dictionary<string, string>();

    // Texto que já foi escrito traduzido (EN/ES) volta para a chave em português,
    // assim ele acompanha a troca de idioma no meio da partida.
    public static string Source(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        Build();
        if (table.ContainsKey(text)) return text;
        if (reverse.TryGetValue(text, out string pt)) return pt;
        string trimmed = text.Trim();
        if (trimmed != text && reverse.TryGetValue(trimmed, out pt)) return text.Replace(trimmed, pt);
        return text;
    }

    public static bool PseudoMode
    {
        get => PlayerPrefs.GetInt("Loc_Pseudo", 0) == 1;
        set { PlayerPrefs.SetInt("Loc_Pseudo", value ? 1 : 0); Changed?.Invoke(); }
    }

    public static string T(string pt)
    {
        if (PseudoMode && !string.IsNullOrEmpty(pt) && !pt.StartsWith("[!!"))
        {
            Build();
            if (table.ContainsKey(pt) || phrases.IsMatch(pt)) return "[!! " + pt + " !!]";
            return pt;
        }
        if (string.IsNullOrEmpty(pt) || Current == Language.PortugueseBrazil) return pt;
        Build();
        int i = (int)Current;
        if (table.TryGetValue(pt, out string[] row)) return row[i];
        if (memo[i].TryGetValue(pt, out string cached)) return cached;
        string result = Translate(pt, i);
        if (memo[i].Count > 512) memo[i].Clear();
        memo[i][pt] = result;
        return result;
    }

    private static readonly Dictionary<string, string>[] memo =
        { new Dictionary<string, string>(), new Dictionary<string, string>(), new Dictionary<string, string>() };

    private static string Translate(string pt, int i)
    {
        string[] row;
        string trimmed = pt.Trim();
        if (trimmed != pt && table.TryGetValue(trimmed, out row)) return pt.Replace(trimmed, row[i]);
        return phrases.Replace(pt, m => table[m.Value][i]);
    }
}
