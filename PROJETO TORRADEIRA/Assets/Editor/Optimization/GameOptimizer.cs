using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

// Otimizacao de tudo, sem perder qualidade de perto:
// 1) LOD: Mesh LOD (Unity 6.2) em TODOS os modelos importados. A Unity gera versoes com menos
//    triangulos no import e troca sozinha conforme o tamanho na tela (sem GameObjects extras).
//    - fica de fora: modelos com SkinnedMeshRenderer (braços/inimigo), malhas com quads e malhas
//      ja bem leves (nao ha o que reduzir).
//    - os LOD Groups "so de corte" que esta ferramenta criava antes sao removidos: a Unity nao
//      recomenda misturar LOD Group com Mesh LOD. LOD Groups de verdade (varios niveis) ficam.
// 2) Occlusion culling em tudo: todo objeto parado vira Occludee (some quando esta atras de algo);
//    os grandes e opacos tambem viram Occluder (o que tapa). Vidro, transparentes e props pequenos
//    nao tapam nada. Todas as cameras com occlusion ligado. Depois faz o bake.
// 3) Tira o Batching Static: static batching desliga o Mesh LOD (sempre desenharia o LOD0).
//    O SRP Batcher do URP ja cuida dos draw calls.
// Menu: Tools > OUT OF TIME > Otimizar tudo (Mesh LOD + occlusion). Relatorio em Logs/GameOptimizer.txt.
public static class GameOptimizer
{
    private const string ScenePath = "Assets/Scenes/Principal.unity";
    private const string ReportPath = "Logs/GameOptimizer.txt";
    private const int MinTrianglesForLod = 300;
    private const float MinOccluderSize = 1.5f;

    private static readonly StringBuilder report = new StringBuilder();

    [MenuItem("Tools/OUT OF TIME/Otimizar tudo (Mesh LOD + occlusion)")]
    public static void RunAll()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("Saia do Play Mode antes de otimizar."); return; }
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        report.Clear();
        int models = EnableMeshLods();
        int prefabGroups = RemoveCullOnlyLodGroupsInPrefabs();

        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        int sceneGroups = RemoveCullOnlyLodGroups(scene);
        SetupOcclusionFlags(scene, out int occludees, out int occluders, out int unbatched);
        int cams = EnableCameraOcclusion(scene);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        BakeOcclusion();

        string summary = $"GameOptimizer: Mesh LOD em {models} modelos; {prefabGroups + sceneGroups} LOD Groups de corte removidos; " +
                         $"{occludees} occludees, {occluders} occluders, batching static tirado de {unbatched}; {cams} cameras com occlusion; bake feito.";
        report.Insert(0, summary + "\n\n");
        Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
        File.WriteAllText(ReportPath, report.ToString());
        Debug.Log(summary + " Relatório: " + ReportPath);
    }

    // Unity.exe -batchmode -quit -projectPath ... -executeMethod GameOptimizer.Batch
    public static void Batch() => RunAll();

    // ---------- 1) Mesh LOD ----------
    [MenuItem("Tools/OUT OF TIME/Ligar Mesh LOD nos modelos")]
    public static int EnableMeshLods()
    {
        report.AppendLine("--- Mesh LOD ---");
        var toReimport = new List<string>();
        foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!(AssetImporter.GetAtPath(path) is ModelImporter mi)) continue;
            if (mi.generateMeshLods) { report.AppendLine($"já tinha  | {path}"); continue; }

            string why = MeshLodBlocker(path, mi);
            if (why != null) { report.AppendLine($"pulado    | {path} | {why}"); continue; }

            mi.generateMeshLods = true;
            mi.maximumMeshLod = -1; // gera até ficar com ~64 índices
            toReimport.Add(path);
            report.AppendLine($"MESH LOD  | {path}");
        }

        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (string path in toReimport)
                AssetImporter.GetAtPath(path).SaveAndReimport();
        }
        finally { AssetDatabase.StopAssetEditing(); }
        return toReimport.Count;
    }

    private static string MeshLodBlocker(string path, ModelImporter mi)
    {
        if (mi.keepQuads) return "malha com quads (Mesh LOD só aceita triângulos)";
        Object[] all = AssetDatabase.LoadAllAssetsAtPath(path);
        if (all.OfType<SkinnedMeshRenderer>().Any()) return "tem SkinnedMeshRenderer";
        if (all.OfType<LODGroup>().Any()) return "já vem com LODs feitos à mão (_LODx)";
        long tris = 0;
        foreach (Mesh m in all.OfType<Mesh>())
            for (int i = 0; i < m.subMeshCount; i++)
                tris += m.GetIndexCount(i) / 3;
        if (tris < MinTrianglesForLod) return $"já é leve ({tris} triângulos)";
        return null;
    }

    // ---------- LOD Groups de corte (criados antes por esta ferramenta) ----------
    // Um nivel so = era so para sumir de longe. Com Mesh LOD a Unity nao recomenda LOD Group junto.
    private static bool IsCullOnly(LODGroup g) => g.lodCount <= 1;

    private static int RemoveCullOnlyLodGroupsInPrefabs()
    {
        report.AppendLine().AppendLine("--- LOD Groups de corte removidos ---");
        int count = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null || !asset.GetComponentsInChildren<LODGroup>(true).Any(IsCullOnly)) continue;

            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                int n = 0;
                foreach (LODGroup g in root.GetComponentsInChildren<LODGroup>(true))
                    if (IsCullOnly(g) && !PrefabUtility.IsPartOfPrefabInstance(g)) { Object.DestroyImmediate(g); n++; }
                if (n > 0) { PrefabUtility.SaveAsPrefabAsset(root, path); count += n; report.AppendLine($"{n}x | {path}"); }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        return count;
    }

    private static int RemoveCullOnlyLodGroups(Scene scene)
    {
        int count = 0;
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (LODGroup g in root.GetComponentsInChildren<LODGroup>(true))
            {
                if (!IsCullOnly(g)) continue;
                if (PrefabUtility.IsPartOfPrefabInstance(g) && !PrefabUtility.IsAddedComponentOverride(g)) continue;
                report.AppendLine($"cena | {g.name}");
                Undo.DestroyObjectImmediate(g);
                count++;
            }
        return count;
    }

    // ---------- 2) Occlusion culling ----------
    private static void SetupOcclusionFlags(Scene scene, out int occludees, out int occluders, out int unbatched)
    {
        occludees = occluders = unbatched = 0;
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!(r is MeshRenderer || r is SkinnedMeshRenderer)) continue;
                GameObject go = r.gameObject;
                StaticEditorFlags current = GameObjectUtility.GetStaticEditorFlags(go);
                StaticEditorFlags next = current & ~StaticEditorFlags.BatchingStatic;

                if (IsDynamic(go))
                {
                    // o que se mexe nao pode ser estatico, mas some atras das paredes mesmo assim
                    next &= ~(StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
                    if (!r.allowOcclusionWhenDynamic) { Undo.RecordObject(r, "Occlusion"); r.allowOcclusionWhenDynamic = true; }
                }
                else
                {
                    next |= StaticEditorFlags.OccludeeStatic;
                    occludees++;
                    if (CanOcclude(r)) { next |= StaticEditorFlags.OccluderStatic; occluders++; }
                    else next &= ~StaticEditorFlags.OccluderStatic;
                }

                if ((current & StaticEditorFlags.BatchingStatic) != 0) unbatched++;
                if (next == current) continue;
                Undo.RecordObject(go, "Occlusion");
                GameObjectUtility.SetStaticEditorFlags(go, next);
            }
    }

    // So tapa a visao o que e grande e opaco. Vidro e transparente nao escondem nada atras.
    private static bool CanOcclude(Renderer r)
    {
        Vector3 s = r.bounds.size;
        if (Mathf.Max(s.x, Mathf.Max(s.y, s.z)) < MinOccluderSize) return false;
        foreach (Material m in r.sharedMaterials)
        {
            if (m == null) continue;
            if (m.renderQueue >= 2450) return false; // alpha test e transparente
            if (m.HasProperty("_Surface") && m.GetFloat("_Surface") > 0.5f) return false; // URP Transparent
            string n = (m.name + " " + (m.shader != null ? m.shader.name : "")).ToLowerInvariant();
            if (n.Contains("glass") || n.Contains("vidro")) return false;
        }
        return true;
    }

    private static int EnableCameraOcclusion(Scene scene)
    {
        int count = 0;
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Camera c in root.GetComponentsInChildren<Camera>(true))
            {
                if (c.useOcclusionCulling) continue;
                Undo.RecordObject(c, "Occlusion");
                c.useOcclusionCulling = true;
                count++;
            }
        return count;
    }

    // Nada que se mexe vira estatico: portas, inimigo, jogador, coletaveis, fisica, animacao, UI.
    private static bool IsDynamic(GameObject go)
    {
        if (PhysicsProp.IsPropName(go.name)) return true; // caixas/livros ganham física em jogo
        for (Transform t = go.transform; t != null; t = t.parent)
        {
            if (t.GetComponent<Rigidbody>() || t.GetComponent<Animator>() || t.GetComponent<NavMeshAgent>() ||
                t.GetComponent<ParticleSystem>() || t.GetComponent<Canvas>() || t.GetComponent<Camera>())
                return true;
            foreach (MonoBehaviour m in t.GetComponents<MonoBehaviour>())
            {
                if (m == null) continue;
                string n = m.GetType().Name;
                if (n is "Door" or "PlayerMovement" or "TemporalEraserController" or "BatteryPickup" or "TemporalObjectPickup"
                    or "LostCameraPickup" or "PhotoLocation" or "HiddenFigure" or "AssemblyStation" or "ClawMachine"
                    or "DeliveryPoint" or "LampFlicker" or "RandomLightFlicker" or "MenuSpin"
                    or "VhsTape" or "TapeFragment" or "PhotoSpots" or "InteractionIcon" or "PeeReaction"
                    or "ItemColetavel" or "EvidenceObject" or "TemporalObjectRevealer" or "LorePC")
                    return true;
            }
        }
        return false;
    }

    [MenuItem("Tools/OUT OF TIME/Calcular occlusion culling")]
    public static void BakeOcclusion()
    {
        StaticOcclusionCulling.smallestOccluder = 2f;
        StaticOcclusionCulling.smallestHole = 0.25f;
        StaticOcclusionCulling.backfaceThreshold = 100f;
        StaticOcclusionCulling.Compute();
    }
}
