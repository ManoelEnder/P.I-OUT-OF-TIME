using UnityEditor.SceneManagement;
using UnityEngine;

// Roda tudo de uma vez pela linha de comando (Unity fechado):
// Unity.exe -batchmode -quit -projectPath ... -executeMethod OptimizeAllBatch.Run
public static class OptimizeAllBatch
{
    public static void Run()
    {
        MeshColliderToBox.Batch();
        GameOptimizer.Batch();
        EnemyNavigationBuilder.Build();
        EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        Debug.Log("OptimizeAllBatch: colliders, Mesh LOD, occlusion e NavMesh prontos.");
    }
}
