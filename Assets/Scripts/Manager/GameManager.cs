using UnityEngine;

public class GameManager : MonoBehaviour
{
    /// <summary>旧武器初始化及调试按钮操作的武器管理器。</summary>
    public WeaponManager weaponManager;
    /// <summary>当前有效的GameManager实例，由Awake登记，外部只读。</summary>
    public static GameManager Instance { get; private set; }
    /// <summary>游戏管理器初始化的武器定义数据库。</summary>
    private DataBase weaponDataBase;
    /// <summary>游戏管理器创建的武器工厂，使用同一份武器数据库。</summary>
    private WeaponFactory weaponFactory;

    void Awake()
    {
        if (!CompareTag("GameManager"))
        {
            Destroy(gameObject);
            return;
        }

        // 已经有别的实例了
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        // 登记为唯一实例
        Instance = this;
    }

    void Start()
    {
        InitWeaponDataBase();
        InitWeaponFactory();

        Collider collider = weaponFactory.CreateWeapon("Sword", "R", weaponManager);
        weaponManager.UpdateWeaponCollider("R", collider);
        weaponManager.UpdateWeaponDisable();

        weaponManager.ChangeDualHands(false);
    }

    public void OnGUI()
    {
        if (GUI.Button(new Rect(10, 10, 150, 30), "Sword"))
        {
            weaponManager.UnloadWeapon("R");
            weaponManager.UpdateWeaponCollider("R", weaponFactory.CreateWeapon("Sword", "R", weaponManager));
            weaponManager.ChangeDualHands(false);
        }
        if (GUI.Button(new Rect(10, 50, 150, 30), "Falchion"))
        {
            weaponManager.UnloadWeapon("R");
            weaponManager.UpdateWeaponCollider("R", weaponFactory.CreateWeapon("Falchion", "R", weaponManager));
            weaponManager.ChangeDualHands(true);
        }
        if (GUI.Button(new Rect(10, 100, 150, 30), "Mace"))
        {
            weaponManager.UnloadWeapon("R");
            weaponManager.UpdateWeaponCollider("R", weaponFactory.CreateWeapon("Mace", "R", weaponManager));
            weaponManager.ChangeDualHands(false);
        }
        if (GUI.Button(new Rect(10, 140, 150, 30), "Destroy"))
        {
            weaponManager.UnloadWeapon("R");
        }
    }

    /// <summary>Play模式检查四件现有手部模型资源；只输出配置检查结果，不创建模型、不修改当前装备或库存。</summary>
    [ContextMenu("检查武器资源")]
    public void CheckWeaponResources()
    {
        if (!Application.isPlaying || weaponFactory == null)
        {
            Debug.LogWarning("武器资源检查未执行：请进入Play模式，等待GameManager完成初始化。", this);
            return;
        }

        foreach (string weaponName in new[] { "Sword", "Falchion", "Mace", "Shield" })
            Debug.Log(weaponName + "资源是否可创建：" + weaponFactory.CanCreateWeapon(weaponName), this);

        // 不存在的资源应返回false，检查方法不应创建残留物体或抛出空引用异常。
        Debug.Log("MissingWeapon_Test资源是否可创建（预期False）：" + weaponFactory.CanCreateWeapon("MissingWeapon_Test"), this);
    }

    private void InitWeaponDataBase()
    {
        weaponDataBase = new DataBase();
    }

    private void InitWeaponFactory()
    {
        weaponFactory = new WeaponFactory(weaponDataBase);
    }
}
