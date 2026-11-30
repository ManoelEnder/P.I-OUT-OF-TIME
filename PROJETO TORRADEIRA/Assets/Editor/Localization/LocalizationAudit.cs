using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

// Auditoria de traducao (Tools > OUT OF TIME > Auditoria de traducao):
// (a) textos em portugues no codigo e nas cenas/prefabs que nao estao na tabela;
// (b) frases montadas com "+" (concatenacao) com texto visivel;
// (c) chaves sem traducao por idioma (ingles/espanhol igual ao portugues);
// (d) modo pseudo-localizacao: durante o Play, todo texto traduzido aparece entre [!! !!]; o que
//     ficar sem as marcas na tela nao passou pela traducao.
public class LocalizationAudit : EditorWindow
{
    private Vector2 scroll;
    private string report = "Clique em Rodar auditoria.";

    [MenuItem("Tools/OUT OF TIME/Auditoria de traducao")]
    private static void Open() => GetWindow<LocalizationAudit>("Auditoria de traducao");

    private void OnGUI()
    {
        if (GUILayout.Button("Rodar auditoria", GUILayout.Height(28))) report = Run();
        bool pseudo = EditorGUILayout.ToggleLeft("Modo pseudo-localizacao (vale no Play)", Localization.PseudoMode);
        if (pseudo != Localization.PseudoMode) Localization.PseudoMode = pseudo;
        if (GUILayout.Button("Salvar relatorio em docs/AUDITORIA_TRADUCAO.md"))
        {
            File.WriteAllText(Path.Combine(Application.dataPath, "../../docs/AUDITORIA_TRADUCAO.md"), report);
            Debug.Log("Relatorio salvo em docs/AUDITORIA_TRADUCAO.md");
        }
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();
    }

    private static readonly Regex StringLit = new Regex("\"((?:[^\"\\\\]|\\\\.)*)\"");
    private static readonly Regex Accent = new Regex("[ãõáéíóúâêôçÃÕÁÉÍÓÚÂÊÔÇ]");
    private static readonly string[] Ignore = { "Debug.", "Shader.", "PlayerPrefs", "Resources.Load", "new GameObject", "Find(", "MenuItem", "Header(", "Tooltip(", "AudioClip.Create", "nameof" };

    private static string Run()
    {
        HashSet<string> keys = new HashSet<string>(Translations.Entries.Select(e => e[0]));
        foreach (string[] e in Translations.Entries) keys.Add(e[0].ToUpperInvariant());
        var missing = new List<string>();
        var concat = new List<string>();

        foreach (string file in Directory.GetFiles(Path.Combine(Application.dataPath, "Scripts"), "*.cs", SearchOption.AllDirectories))
        {
            if (file.Contains("Translations.cs") || file.Contains("Diagnostics") || file.Contains("Testes")) continue;
            string[] lines = File.ReadAllLines(file);
            for (int i = 0; i < lines.Length; i++)
            {
                string l = lines[i].Trim();
                if (l.StartsWith("//") || Ignore.Any(l.Contains)) continue;
                foreach (Match m in StringLit.Matches(l))
                {
                    string v = m.Groups[1].Value.Trim();
                    if (v.Length < 3 || !Accent.IsMatch(v) && !Regex.IsMatch(v, "^[A-ZÀ-Ú ]{4,}$")) continue;
                    if (!keys.Contains(v) && !keys.Any(k => k.Length > 3 && v.Contains(k)))
                        missing.Add($"{Rel(file)}:{i + 1}  \"{v}\"");
                }
                if (Regex.IsMatch(l, "\"[^\"]*[A-Za-zÀ-ú]{3,}[^\"]*\"\\s*\\+") && l.Contains(".text") && !l.Contains("Localization.T"))
                    concat.Add($"{Rel(file)}:{i + 1}  {l}");
            }
        }

        foreach (string scene in Directory.GetFiles(Path.Combine(Application.dataPath, "Scenes"), "*.unity"))
            foreach (Match m in Regex.Matches(File.ReadAllText(scene), "m_text: \"?([^\\n\"]+)"))
            {
                string v = Regex.Unescape(m.Groups[1].Value.Replace("\\x", "\\u00")).Trim();
                if (v.Length > 2 && Accent.IsMatch(v) && !keys.Contains(v) && !keys.Any(k => k.Length > 3 && v.Contains(k)))
                    missing.Add($"{Path.GetFileName(scene)}  \"{v}\"");
            }

        var untranslated = new List<string>();
        foreach (string[] e in Translations.Entries)
        {
            if (e[1] == e[0] && Accent.IsMatch(e[0])) untranslated.Add($"[EN] {e[0]}");
            if (e[2] == e[0] && Regex.IsMatch(e[0], "ão|ões|ç|lh")) untranslated.Add($"[ES] {e[0]}");
        }

        var sb = new StringBuilder();
        sb.AppendLine("# Auditoria de tradução\n");
        sb.AppendLine($"## (a) Textos sem tradução na tabela ({missing.Count})\n");
        foreach (string s in missing.Distinct()) sb.AppendLine("- " + s);
        sb.AppendLine($"\n## (b) Frases montadas por concatenação ({concat.Count})\n");
        foreach (string s in concat.Distinct()) sb.AppendLine("- " + s);
        sb.AppendLine($"\n## (c) Chaves possivelmente sem tradução ({untranslated.Count})\n");
        foreach (string s in untranslated) sb.AppendLine("- " + s);
        sb.AppendLine("\n## (d) Pseudo-localização\n\nLigue o modo nesta janela, dê Play e jogue: todo texto traduzido aparece entre [!! !!]. Texto sem as marcas não passou pela tradução.");
        return sb.ToString();
    }

    private static string Rel(string full) => "Assets" + full.Substring(Application.dataPath.Length).Replace('\\', '/');
}
