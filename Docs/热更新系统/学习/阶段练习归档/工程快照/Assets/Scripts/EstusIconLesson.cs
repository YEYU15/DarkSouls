#if UNITY_EDITOR || (UNITY_STANDALONE_WIN && DEVELOPMENT_BUILD)
using System.IO;
using UnityEngine;

/// <summary>从外部资源包读取本课用于演示的原素瓶详情图标。</summary>
internal static class EstusIconLesson
{
    /// <summary>本次播放读到的钥匙图标；没有读到时由详情区使用物品原图。</summary>
    internal static Sprite DetailIcon { get; private set; }

    /// <summary>进入场景前读取图集的子图，选出 GateKey 用于辨认资源包是否生效。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void LoadDetailIcon()
    {
        DetailIcon = null;
        string path = Path.Combine(Application.persistentDataPath, "FlaskLesson", "Bundles", "flask-icons.bundle");
        if (!File.Exists(path)) return;

        AssetBundle bundle = AssetBundle.LoadFromFile(path);
        if (bundle == null) return;
        try
        {
            var sprites = bundle.LoadAssetWithSubAssets<Sprite>("Assets/Art/Textures/Inventory/InventoryIcons.png");
            foreach (Sprite sprite in sprites)
            {
                if (sprite.name == "GateKey")
                {
                    DetailIcon = sprite;
                    Debug.Log("已从外部图标包读取 GateKey");
                    return;
                }
            }
            Debug.LogWarning("外部图标包里没有找到 GateKey，原素瓶使用原图。");
        }
        finally
        {
            // 关闭包文件，保留已读取的图标供详情区使用。
            bundle.Unload(false);
        }
    }
}
#endif
