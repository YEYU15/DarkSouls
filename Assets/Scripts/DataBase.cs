using UnityEngine;
using Defective.JSON;

public class DataBase
{
    /// <summary>Resources目录下武器数据文件的资源名，不包含文件扩展名。</summary>
    private string weaponDataFileName = "weaponData";
    /// <summary>构造函数读取并解析的武器JSON数据，不在运行时重新指定引用。</summary>
    public readonly JSONObject weaponDataBaseJS;

    public DataBase()
    {
        TextAsset weaponContent = (TextAsset)Resources.Load(weaponDataFileName);
        weaponDataBaseJS = new JSONObject(weaponContent.text);
    }
}
