using UnityEditor.ShaderGraph.Serialization;
using UnityEngine;
using Defective.JSON;

public class DataBase
{
    private string weaponDataFileName = "weaponData";
    public readonly JSONObject weaponDataBaseJS;

    public DataBase()
    {
        TextAsset weaponContent = (TextAsset)Resources.Load(weaponDataFileName);
        weaponDataBaseJS = new JSONObject(weaponContent.text);
    }
}
