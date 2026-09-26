using UnityEngine;

public class GameManager : MonoBehaviour
{
    public WeaponManager weaponManager;
    public static GameManager Instance { get; private set; }
    private DataBase weaponDataBase;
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

    private void InitWeaponDataBase()
    {
        weaponDataBase = new DataBase();
    }

    private void InitWeaponFactory()
    {
        weaponFactory = new WeaponFactory(weaponDataBase);
    }
}