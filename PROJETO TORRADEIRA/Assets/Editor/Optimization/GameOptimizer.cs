using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

// Otimizacao sem perder qualidade visual:
// 1) LOD em todos os prefabs do jogo e nos objetos da cena: LOD0 = o modelo original (nada fica mais feio);
//    o objeto so some quando fica minusculo na tela (2% da altura), o que poupa draw calls de longe.
// 2) Estatico: objetos que nao se movem viram Batching/Occluder/Occludee static.
// 3) Occlusion Culling: faz o bake na cena aberta (o que esta atras de paredes nao e desenhado).
// Menu: Tools > OUT OF TIME > Otimizar (LOD + estatico + occlusion). Tem Undo para o passo 1 e 2.
public static class GameOptimizer
{
    private const float CullHeight = 0.02f;
    private static readonly string[] PrefabFolders = { "Assets/Prefabs", "Assets/Comodos", "Assets/Art" };

    [MenuItem("Tools/OUT OF TIME/Otimizar (LOD + estatico + occlusion)")]
    public static void RunAll()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("Saia do Play Mode antes de otimizar."); return; }
        int prefabs = AddLodToPrefabs();
        Scene scene = SceneManager.GetActiveScene();
        int sceneLods = AddLodToScene(scene);
        int statics = MarkStatic(scene);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        BakeOcclusion();
        Debug.Log($"GameOptimizer: LOD em {prefabs} prefabs e {sceneLods} objetos da cena; {statics} objetos estaticos; occlusion culling calculado.");
    }

    [MenuItem("Tools/OUT OF TIME/Otimizar so os prefabs (LOD)")]
    public static int AddLodToPrefabs()
    {
        int count = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", PrefabFolders))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (TryAddLod(root)) { PrefabUtility.SaveAsPrefabAsset(root, path); count++; }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        return count;
    }

    private static int AddLodToScene(Scene scene)
    {
        int count = 0;
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform t in root.transform)
            {
                // Grupos da hierarquia ("Map", "Furniture", ...) tem os objetos de verdade como filhos.
                if (PrefabUtility.IsPartOfPrefabInstance(t.gameObject)) continue;
                if (IsDynamic(t.gameObject)) continue;
                Undo.RegisterFullObjectHierarchyUndo(t.gameObject, "LOD");
                if (TryAddLod(t.gameObject)) count++;
            }
        return count;
    }

    private static bool TryAddLod(GameObject go)
    {
        if (go.GetComponentInChildren<LODGroup>(true) != null) return false;
        Renderer[] rs = go.GetComponentsInChildren<Renderer>(true)
            .Where(r => r is MeshRenderer || r is SkinnedMeshRenderer).ToArray();
        if (rs.Length == 0) return false;
        LODGroup g = go.AddComponent<LODGroup>();
        g.SetLODs(new[] { new LOD(CullHeight, rs) });
        g.RecalculateBounds();
        return true;
    }

    private static int MarkStatic(Scene scene)
    {
        const StaticEditorFlags flags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic;
        int count = 0;
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                GameObject go = t.gameObject;
                if (go.GetComponent<MeshRenderer>() == null || IsDynamic(go)) continue;
                StaticEditorFlags current = GameObjectUtility.GetStaticEditorFlags(go);
                if ((current & flags) == flags) continue;
                Undo.RecordObject(go, "Estatico");
                GameObjectUtility.SetStaticEditorFlags(go, current | flags);
                count++;
            }
        return count;
    }

    // Nada que se mexe vira estatico: portas, inimigo, jogador, coletaveis, fisica, animacao, UI.
    private static bool IsDynamic(GameObject go)
    {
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
                    or "DeliveryPoint" or "LampFlicker" or "RandomLightFlicker" or "MenuSpin")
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
