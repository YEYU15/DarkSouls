using UnityEngine;
using UnityEditor;

public class FixShaders : EditorWindow
{
    [MenuItem("Tools/批量改回 URP/Lit")]
    static void Fix()
    {
        var guids = AssetDatabase.FindAssets("t:Material");
        var urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null)
        {
            Debug.LogError("找不到 URP/Lit Shader，请确认项目已安装 URP");
            return;
        }

        int count = 0;
        foreach (var guid in guids)
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) continue;

            if (mat.shader.name == "Universal Render Pipeline/2D/Sprite-Lit-Default"
                || mat.shader.name.Contains("2D-Lit"))
            {
                mat.shader = urpLit;
                EditorUtility.SetDirty(mat);
                count++;
            }
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"修复了 {count} 个材质");
    }
}