using Unity.Mathematics;
using UnityEngine;

public class WeaponFactory
{
    /// <summary>武器工厂读取的武器定义数据库，由构造函数传入。</summary>
    private DataBase weaponDataBase;

    public WeaponFactory(DataBase _weaponDataBase)
    {
        weaponDataBase = _weaponDataBase;
    }

    public GameObject CreateWeapon(string weaponName, Vector3 position, Quaternion rotation)
    {
        GameObject prefab = (GameObject)Resources.Load(weaponName);
        GameObject gameObject = GameObject.Instantiate(prefab, position, rotation);

        WeaponData weaponData = gameObject.AddComponent<WeaponData>();
        weaponData.ATK = weaponDataBase.weaponDataBaseJS[weaponName]["ATK"].floatValue;

        return gameObject;
    }

    public Collider CreateWeapon(string weaponName, string side, WeaponManager weaponManager)
    {
        WeaponController weaponController;
        if (side == "L")
        {
            weaponController = weaponManager.weaponControllerLeft;
        }
        else if (side == "R")
        {
            weaponController = weaponManager.weaponControllerRight;
        }
        else
        {
            return null;
        }

        GameObject prefab = (GameObject)Resources.Load(weaponName);
        GameObject gameObject = GameObject.Instantiate(prefab);
        gameObject.transform.parent = weaponController.transform;
        gameObject.transform.localPosition = Vector3.zero;
        gameObject.transform.localRotation = Quaternion.identity;

        WeaponData weaponData = gameObject.AddComponent<WeaponData>();
        weaponData.ATK = weaponDataBase.weaponDataBaseJS[weaponName]["ATK"].floatValue;
        weaponController.weaponData = weaponData;

        return gameObject.GetComponentInChildren<Collider>();
    }
}
