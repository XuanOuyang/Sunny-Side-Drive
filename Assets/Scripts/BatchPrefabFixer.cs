using UnityEngine;
using UnityEditor;
using System.IO;

public class BatchPrefabFixer : EditorWindow
{
    [MenuItem("Tools/Fix Prefab Serializations")]
    public static void FixPrefabs()
    {
        // Find all prefab GUIDs in the project
        string[] guids = AssetDatabase.FindAssets("t:Prefab");
        int totalPrefabs = guids.Length;
        int fixedCount = 0;

        Debug.Log($"[BatchPrefabFixer] Scanning {totalPrefabs} prefabs for updates...");

        for (int i = 0; i < totalPrefabs; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            
            // Optional: Limit scope to speed it up if you only care about the polygon pack
            // if (!path.Contains("POLYGON city pack")) continue;

            EditorUtility.DisplayProgressBar("Upgrading Prefabs", $"Processing: {Path.GetFileName(path)}", (float)i / totalPrefabs);

            GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefabAsset != null)
            {
                // Mark dirty and force a re-serialization save
                EditorUtility.SetDirty(prefabAsset);
                fixedCount++;
            }
        }

        AssetDatabase.SaveAssets();
        EditorUtility.ClearProgressBar();
        
        Debug.Log($"[BatchPrefabFixer] Complete! Successfully re-saved {fixedCount} prefabs.");
        EditorUtility.DisplayDialog("Batch Prefab Fixer", $"Successfully updated {fixedCount} prefabs to the current serialization version!", "OK");
    }
}