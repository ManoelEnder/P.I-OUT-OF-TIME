using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Coloca na cena tudo que antes só aparecia no Play, para dar para mexer no editor:
// os 6 pedaços da fita (com malhas salvas como asset) e o LorePC no computador da lore.
public static class LoreSceneBaker
{
    private const string Folder = "Assets/Lore/Gerado";

    [MenuItem("OUT OF TIME/Lore/Colocar pedaços da fita e PC na cena")]
    public static void Bake()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.name != "Principal")
        {
            Debug.LogError("LoreSceneBaker: abra a cena Principal.");
            return;
        }
        Directory.CreateDirectory(Folder);

        // ---- pedaços da fita ----
        GameObject parent = GameObject.Find("FitaQuebrada");
        if (parent == null)
        {
            parent = new GameObject("FitaQuebrada");
            Undo.RegisterCreatedObjectUndo(parent, "Fita quebrada");
        }
        int made = 0;
        var existing = new HashSet<int>();
        foreach (VhsTape t in Object.FindObjectsByType<VhsTape>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            existing.Add(t.Index);

        Vector3[] spots = VhsTape.SeededSpots();
        var saved = new Dictionary<Object, Object>();
        for (int i = 0; i < spots.Length && i < VhsTape.Tapes.Length; i++)
        {
            if (existing.Contains(i)) continue;
            GameObject go = VhsTape.Make(i, spots[i]);
            go.transform.SetParent(parent.transform, true);
            Persist(go, i, saved);
            Undo.RegisterCreatedObjectUndo(go, "Pedaço da fita");
            made++;
        }

        // ---- PC da lore ----
        LorePC pc = Object.FindFirstObjectByType<LorePC>();
        if (pc == null)
            foreach (PhotoLocation p in Object.FindObjectsByType<PhotoLocation>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (p.Id == "first_pc") { pc = LorePC.AddTo(p.gameObject); break; }
        if (pc != null && pc.chair == null)
        {
            Undo.RecordObject(pc, "Cadeira do PC");
            pc.chair = pc.FindChair();
            EditorUtility.SetDirty(pc);
        }

        // a cadeira é arrastada na cena do PC: tira só o "batching estático" (a luz pré-calculada continua)
        if (pc != null && pc.chair != null)
            foreach (Transform t in pc.chair.GetComponentsInChildren<Transform>(true))
            {
                StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(t.gameObject);
                if ((flags & StaticEditorFlags.BatchingStatic) == 0) continue;
                Undo.RecordObject(t.gameObject, "Cadeira móvel");
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, flags & ~StaticEditorFlags.BatchingStatic);
            }

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("LoreSceneBaker: " + made + " pedaço(s) criado(s) em 'FitaQuebrada'. PC: " +
                  (pc != null ? pc.name + " (cadeira: " + (pc.chair != null ? pc.chair.name : "nenhuma") + ")" : "não encontrado") +
                  ". Salve a cena.");
    }

    // Malhas e materiais gerados viram assets, para a cena guardar referências de verdade.
    private static void Persist(GameObject go, int index, Dictionary<Object, Object> saved)
    {
        foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>(true))
        {
            Mesh m = mf.sharedMesh;
            if (m == null || AssetDatabase.Contains(m)) continue;
            if (!saved.TryGetValue(m, out Object asset))
            {
                // mesmo caminho de antes: reaproveita o arquivo (sobrescreve), sem deixar sobra
                string path = Folder + "/Pedaco" + (index + 1) + "_" + m.name + ".asset";
                Mesh old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (old != null)
                {
                    EditorUtility.CopySerialized(m, old);
                    old.name = m.name;
                    EditorUtility.SetDirty(old);
                    asset = old;
                }
                else
                {
                    AssetDatabase.CreateAsset(m, path);
                    asset = m;
                }
                saved[m] = asset;
            }
            mf.sharedMesh = (Mesh)asset;
        }
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
        {
            Material[] mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                Material mat = mats[i];
                if (mat == null || AssetDatabase.Contains(mat)) continue;
                if (!saved.TryGetValue(mat, out Object asset))
                {
                    string safe = System.Text.RegularExpressions.Regex.Replace(mat.name, @"[^\w\-]", "_");
                    string path = Folder + "/" + safe + ".mat";
                    Material existingMat = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (existingMat != null)
                    {
                        existingMat.CopyPropertiesFromMaterial(mat);
                        EditorUtility.SetDirty(existingMat);
                        asset = existingMat;
                    }
                    else
                    {
                        Material copy = new Material(mat) { name = safe };
                        AssetDatabase.CreateAsset(copy, path);
                        asset = copy;
                    }
                    saved[mat] = asset;
                }
                mats[i] = (Material)asset;
            }
            r.sharedMaterials = mats;
        }
    }
}
