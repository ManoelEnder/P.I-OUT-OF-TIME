using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Troca MeshCollider por BoxCollider onde a malha nao precisa de colisao exata:
// - objetos pequenos (moveis, portas, props): sempre caixa;
// - objetos grandes so viram caixa se a malha ja e praticamente uma caixa (paredes, pilares);
// - escadas, rampas e formas grandes complexas (salas inteiras, poço do elevador) continuam MeshCollider.
// Converte nos prefabs (vale para todas as instancias) e depois o que sobrar na cena Principal.
// Relatorio completo em Logs/MeshColliderToBox.txt.
public static class MeshColliderToBox
{
    private const string ScenePath = "Assets/Scenes/Principal.unity";
    private const string ReportPath = "Logs/MeshColliderToBox.txt";
    private const float SmallSize = 3f;
    private const float BoxyFraction = 0.9f;
    private const float MinThickness = 0.02f;

    private static readonly string[] KeepWords =
        { "escada", "stair", "step", "degrau", "ramp", "rampa", "terrain", "terreno" };
    private static readonly string[] SkipFolders = { "/ThirdParty/Easy Collider/" };
    // Moveis: sempre caixa, mesmo os grandes (sofa de 4 m nao precisa de colisao exata).
    private static readonly string[] AlwaysBoxFolders = { "/Comodos/Furniture/" };
    private static string currentAsset = "";

    private static readonly StringBuilder report = new StringBuilder();
    private static int swapped, kept;

    [MenuItem("Ferramentas/Otimização/MeshCollider para BoxCollider (prévia)")]
    public static void Preview() => Run(false);

    [MenuItem("Ferramentas/Otimização/MeshCollider para BoxCollider (aplicar)")]
    public static void Apply()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;
        Run(true);
    }

    // Unity.exe -batchmode -quit -projectPath ... -executeMethod MeshColliderToBox.Batch
    public static void Batch() => Run(true);

    private static void Run(bool apply)
    {
        report.Clear();
        swapped = kept = 0;
        report.AppendLine(apply ? "== APLICADO ==" : "== PRÉVIA (nada foi alterado) ==");

        report.AppendLine().AppendLine("--- Prefabs ---");
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (Skipped(path)) continue;
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null || PrefabUtility.GetPrefabAssetType(asset) == PrefabAssetType.Model) continue;
            if (asset.GetComponentsInChildren<MeshCollider>(true).Length == 0) continue;

            GameObject root = PrefabUtility.LoadPrefabContents(path);
            currentAsset = path;
            try
            {
                bool changed = false;
                foreach (MeshCollider mc in root.GetComponentsInChildren<MeshCollider>(true))
                    if (OwnedHere(mc))
                        changed |= Handle(mc, path + ":" + PathOf(mc.transform, root.transform), apply, false);
                if (apply && changed)
                    PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
                currentAsset = "";
            }
        }

        report.AppendLine().AppendLine("--- Cena Principal ---");
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        bool sceneChanged = false;
        foreach (MeshCollider mc in Object.FindObjectsByType<MeshCollider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (mc.gameObject.scene == scene && OwnedHere(mc))
                sceneChanged |= Handle(mc, PathOf(mc.transform, null), apply, true);

        if (apply && sceneChanged)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
        if (apply) AssetDatabase.SaveAssets();

        string summary = $"MeshColliderToBox: {swapped} trocados por BoxCollider, {kept} mantidos. Relatório: {ReportPath}";
        report.Insert(0, summary + "\n");
        Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
        File.WriteAllText(ReportPath, report.ToString());
        Debug.Log(summary);
    }

    private static bool Skipped(string path)
    {
        foreach (string f in SkipFolders)
            if (path.Contains(f)) return true;
        return false;
    }

    // O componente pertence a este nivel? Se veio de um prefab comum, quem troca e o proprio prefab.
    // Se veio de um modelo importado (fbx/glb com "Generate Colliders"), troca aqui mesmo.
    private static bool OwnedHere(MeshCollider mc)
    {
        if (!PrefabUtility.IsPartOfPrefabInstance(mc) || PrefabUtility.IsAddedComponentOverride(mc))
            return true;
        MeshCollider source = PrefabUtility.GetCorrespondingObjectFromSource(mc);
        return source == null || PrefabUtility.GetPrefabAssetType(source) == PrefabAssetType.Model;
    }

    private static bool Handle(MeshCollider mc, string where, bool apply, bool undo)
    {
        if (!ShouldSwap(mc, out string reason))
        {
            kept++;
            report.AppendLine($"MANTIDO  | {where} | {reason}");
            return false;
        }

        swapped++;
        report.AppendLine($"TROCADO  | {where} | {reason}");
        if (apply) Swap(mc, undo);
        return apply;
    }

    private static bool ShouldSwap(MeshCollider mc, out string reason)
    {
        Mesh mesh = mc.sharedMesh;
        if (mesh == null) { reason = "sem malha"; return false; }

        string name = PathOf(mc.transform, null).ToLowerInvariant() + " " + mesh.name.ToLowerInvariant();
        foreach (string w in KeepWords)
            if (name.Contains(w)) { reason = "escada/rampa (precisa da forma exata)"; return false; }

        Vector3 scale = mc.transform.lossyScale;
        Vector3 size = Vector3.Scale(mesh.bounds.size, new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
        float biggest = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
        string dims = $"{size.x:0.0}x{size.y:0.0}x{size.z:0.0}m, {TriCount(mesh)} tris";

        if (biggest <= SmallSize) { reason = "objeto pequeno, " + dims; return true; }
        foreach (string f in AlwaysBoxFolders)
            if (currentAsset.Contains(f)) { reason = "móvel, " + dims; return true; }

        float boxy = BoxFraction(mesh);
        if (boxy >= BoxyFraction) { reason = $"já é uma caixa ({boxy:P0}), " + dims; return true; }

        reason = $"grande e com forma complexa ({boxy:P0} caixa), " + dims;
        return false;
    }

    private static long TriCount(Mesh mesh)
    {
        long n = 0;
        for (int i = 0; i < mesh.subMeshCount; i++)
            n += mesh.GetIndexCount(i) / 3;
        return n;
    }

    // Fracao da area da malha que fica nas faces do bounding box: ~1 = a malha ja e uma caixa.
    private static float BoxFraction(Mesh mesh)
    {
        Vector3[] v;
        int[] t;
        try { v = mesh.vertices; t = mesh.triangles; }
        catch { return 0f; }
        if (v.Length == 0 || t.Length == 0) return 0f;

        Bounds b = mesh.bounds;
        Vector3 min = b.min, max = b.max;
        float tol = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)) * 0.02f + 0.001f;

        float total = 0f, onFaces = 0f;
        for (int i = 0; i + 2 < t.Length; i += 3)
        {
            Vector3 a = v[t[i]], c = v[t[i + 1]], d = v[t[i + 2]];
            float area = Vector3.Cross(c - a, d - a).magnitude * 0.5f;
            total += area;
            for (int axis = 0; axis < 3; axis++)
            {
                if (OnPlane(a, c, d, axis, min[axis], tol) || OnPlane(a, c, d, axis, max[axis], tol))
                {
                    onFaces += area;
                    break;
                }
            }
        }
        return total > 0f ? onFaces / total : 0f;
    }

    private static bool OnPlane(Vector3 a, Vector3 b, Vector3 c, int axis, float value, float tol) =>
        Mathf.Abs(a[axis] - value) < tol && Mathf.Abs(b[axis] - value) < tol && Mathf.Abs(c[axis] - value) < tol;

    private static void Swap(MeshCollider mc, bool undo)
    {
        GameObject go = mc.gameObject;
        Bounds b = mc.sharedMesh.bounds;

        BoxCollider box = undo ? Undo.AddComponent<BoxCollider>(go) : go.AddComponent<BoxCollider>();
        box.center = b.center;
        box.size = new Vector3(Mathf.Max(b.size.x, MinThickness), Mathf.Max(b.size.y, MinThickness), Mathf.Max(b.size.z, MinThickness));
        box.isTrigger = mc.isTrigger;
        box.sharedMaterial = mc.sharedMaterial;
        box.includeLayers = mc.includeLayers;
        box.excludeLayers = mc.excludeLayers;
        box.enabled = mc.enabled;

        try
        {
            if (undo) Undo.DestroyObjectImmediate(mc);
            else Object.DestroyImmediate(mc, true);
        }
        catch (System.Exception e)
        {
            // componente herdado que a Unity nao deixa remover: so desliga (desligado nao custa nada)
            Debug.LogWarning($"MeshColliderToBox: não removeu o MeshCollider de {go.name}, só desligou ({e.Message})", go);
            if (mc != null)
            {
                if (undo) Undo.RecordObject(mc, "Desligar MeshCollider");
                mc.enabled = false;
            }
        }
    }

    private static string PathOf(Transform t, Transform stopAt)
    {
        string p = t.name;
        for (Transform x = t.parent; x != null && x != stopAt; x = x.parent)
            p = x.name + "/" + p;
        return p;
    }
}
