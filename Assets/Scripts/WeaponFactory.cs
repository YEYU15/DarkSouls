using Defective.JSON;
using UnityEngine;

public class WeaponFactory
{
    /// <summary>武器工厂读取的武器定义数据库，由构造函数传入。</summary>
    private readonly DataBase weaponDataBase;

    public WeaponFactory(DataBase _weaponDataBase)
    {
        weaponDataBase = _weaponDataBase;
    }

    /// <summary>只检查模型与攻击力配置是否可用于当前单碰撞体武器，不创建模型、不修改任何一只手。</summary>
    public bool CanCreateWeapon(string weaponName)
    {
        return TryReadWeaponDefinition(weaponName, out _, out _);
    }

    /// <summary>在世界位置创建配置有效的武器；配置无效时返回null，新模型的伤害碰撞体初始关闭。</summary>
    public GameObject CreateWeapon(string weaponName, Vector3 position, Quaternion rotation)
    {
        if (!TryReadWeaponDefinition(weaponName, out GameObject prefab, out float attack)) return null;
        GameObject gameObject = GameObject.Instantiate(prefab, position, rotation);
        try
        {
            InitializeWeapon(gameObject, attack);
            return gameObject;
        }
        catch
        {
            // 新模型已经创建，但InitializeWeapon抛异常：工厂先隐藏并请求销毁新模型，再把异常交给调用方，避免场景留下无用武器。
            gameObject.SetActive(false);
            GameObject.Destroy(gameObject);
            throw;
        }
    }

    /// <summary>为指定手创建配置有效的模型并绑定武器数据；无效侧别、引用或资源返回null，不卸下已有模型，也不执行背包装备事务。</summary>
    public Collider CreateWeapon(string weaponName, string side, WeaponManager weaponManager)
    {
        if (weaponManager == null || (side != "L" && side != "R")) return null;
        WeaponController weaponController = side == "L"
            ? weaponManager.weaponControllerLeft : weaponManager.weaponControllerRight;

        // 武器工厂先完成引用和配置检查；例如Shield资源缺失时，不创建残留模型、不覆盖旧weaponData。
        if (weaponController == null || !TryReadWeaponDefinition(weaponName, out GameObject prefab, out float attack)) return null;
        GameObject gameObject = GameObject.Instantiate(prefab);
        try
        {
            gameObject.transform.parent = weaponController.transform;
            gameObject.transform.localPosition = Vector3.zero;
            gameObject.transform.localRotation = Quaternion.identity;
            weaponController.weaponData = InitializeWeapon(gameObject, attack);
            return gameObject.GetComponentInChildren<Collider>();
        }
        catch
        {
            gameObject.SetActive(false);
            GameObject.Destroy(gameObject);
            throw;
        }
    }

    /// <summary>
    /// 尝试读取指定武器的已验证预制体和攻击力。
    /// 验证内容包括：武器名非空、数据库存在、JSON 中有有效的 ATK 数值、
    /// 资源可加载且激活、恰好有一个 Weapon 标签的触发器碰撞体、碰撞体父链全部激活、最多一个 WeaponData 组件。
    /// 任何一项不满足都会返回 false，并通过 out 参数返回 null 和 0。
    /// </summary>
    internal bool TryReadWeaponDefinition(string weaponName, out GameObject prefab, out float attack)
    {
        // 先给输出参数赋默认值，确保任何失败路径下调用方都能拿到安全的初始值。
        prefab = null;
        attack = 0;

        // 武器名为空或空白、数据库未绑定、数据库内部 JSON 为空：直接判定无效。
        if (string.IsNullOrWhiteSpace(weaponName) || weaponDataBase == null || weaponDataBase.weaponDataBaseJS == null) return false;

        // 从武器数据库中读取该武器的 JSON 定义。
        JSONObject definition = weaponDataBase.weaponDataBaseJS.GetField(weaponName);

        // 定义不存在时 attackField 为 null；否则继续读取 ATK 字段。
        JSONObject attackField = definition == null ? null : definition.GetField("ATK");

        // ATK 字段不存在或不是数字：无效。
        if (attackField == null || !attackField.isNumber) return false;

        // 读取浮点数值。
        float value = attackField.floatValue;

        // 攻击力必须是有限非负数：排除 NaN、无穷大和负数。
        if (float.IsNaN(value) || float.IsInfinity(value) || value < 0) return false;

        // 按武器名从 Resources 加载预制体。
        GameObject candidate = Resources.Load<GameObject>(weaponName);

        // 资源加载失败，或预制体根物体未激活：无效。
        if (candidate == null || !candidate.activeSelf) return false;

        // 武器管理器目前只保存一个伤害碰撞体；多个碰撞体不能假装只关闭其中一个就安全。
        // 获取所有子物体上的 Collider（包括未激活的）。
        Collider[] colliders = candidate.GetComponentsInChildren<Collider>(true);

        // 必须恰好一个 Collider，且它是触发器，并且标签为 "Weapon"；否则无效。
        if (colliders.Length != 1 || !colliders[0].isTrigger || !colliders[0].CompareTag("Weapon")) return false;

        // 碰撞体所在的子物体隐藏时，创建后无法参与攻击；组件本身关闭是正常的初始状态。
        // 沿父链向上检查，只要有一层 GameObject 未激活，就判定无效。
        for (Transform current = colliders[0].transform; current != null; current = current.parent)
            if (!current.gameObject.activeSelf) return false;

        // 预制体上最多只能有一个 WeaponData 组件，避免重复定义造成冲突。
        if (candidate.GetComponentsInChildren<WeaponData>(true).Length > 1) return false;

        // 所有验证通过，输出预制体和攻击力。
        prefab = candidate;
        attack = value;
        return true;
    }

    /// <summary>为当前游戏中的模型写入攻击力并关闭伤害碰撞体，查找时包括隐藏子物体；已有WeaponData就继续使用，没有才添加。</summary>
    internal WeaponData InitializeWeapon(GameObject gameObject, float attack)
    {
        // 这里修改场景中的模型（包括原来的Cube盾），不会修改Resources里的预制体文件。
        // 关闭模型自带的伤害碰撞体，避免刚生成时立刻造成伤害；
        // 后续由武器管理器在攻击时按需启用。
        // 新模型已经通过TryReadWeaponDefinition的碰撞体检查；场景原来的模型已经通过WeaponManager.CanRegisterExistingModel检查，所以这里直接使用找到的碰撞体。
        gameObject.GetComponentInChildren<Collider>(true).enabled = false;

        // 尝试获取已有的 WeaponData 组件（包括未激活的子物体）。
        // 如果预制体上已经配置了 WeaponData，就复用它，避免重复添加导致数据冲突。
        WeaponData weaponData = gameObject.GetComponentInChildren<WeaponData>(true);

        // 没有找到 WeaponData 时，在根物体上添加一个。
        // 使用 AddComponent 而不是在子物体上添加，便于统一管理。
        if (weaponData == null) weaponData = gameObject.AddComponent<WeaponData>();

        // 写入从数据库读取到的攻击力。
        weaponData.ATK = attack;

        // 返回 WeaponData 引用，供调用方后续使用（例如绑定到武器管理器）。
        return weaponData;
    }
}
