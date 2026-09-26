using UnityEditor.SceneManagement;
using UnityEngine;

public class WeaponManager : ActorManagerInterface
{
    public WeaponController weaponControllerLeft;
    public WeaponController weaponControllerRight;
    public GameObject WeaponHandleLeft;
    public GameObject WeaponHandleRight;

    private Collider weaponColliderLeft;
    [SerializeField]
    private Collider weaponColliderRight;

    // 这里得用 awake ,否则 GameManager 的 start 获取不到
    void Awake()
    {
        WeaponHandleLeft = transform.DeepSeek("WeaponHandleLeft").gameObject;
        WeaponHandleRight = transform.DeepSeek("WeaponHandleRight").gameObject;

        weaponColliderLeft = WeaponHandleLeft.GetComponentInChildren<Collider>();
        weaponColliderRight = WeaponHandleRight.GetComponentInChildren<Collider>();

        weaponControllerLeft = BindWeaponController(WeaponHandleLeft);
        weaponControllerRight = BindWeaponController(WeaponHandleRight);
    }

    public void UpdateWeaponCollider(string side, Collider collider)
    {
        if (side == "L")
        {
            weaponColliderLeft = collider;
        }
        else if (side == "R")
        {
            weaponColliderRight = collider;
        }
    }

    public void UnloadWeapon(string side)
    {
        if (side == "L")
        {
            foreach (Transform tran in WeaponHandleLeft.transform)
            {
                weaponColliderLeft = null;
                weaponControllerLeft.weaponData = null;
                Destroy(tran.gameObject);
            }
        }
        else if (side == "R")
        {
            foreach (Transform tran in WeaponHandleRight.transform)
            {
                weaponColliderRight = null;
                weaponControllerRight.weaponData = null;
                Destroy(tran.gameObject);
            }
        }
    }

    public void UpdateWeaponDisable()
    {
        // 确保游戏一开始武器没有伤害判定
        // 这样的话盾也会取消, 后面需要改
        WeaponDisable();
    }

    // weaponManager 和 WeaponController 双向连接
    public WeaponController BindWeaponController(GameObject gameObject)
    {
        WeaponController temp = gameObject.GetComponent<WeaponController>();
        if (temp == null)
        {
            temp = gameObject.AddComponent<WeaponController>();
        }
        temp.weaponManager = this;
        return temp;
    }


    // 去事件标记里查看它填写的函数名，然后在挂载了 Animator 组件的游戏对象上，找到含有同名公开方法的脚本
    public void WeaponEnable()
    {
        if (actorManager.actorController.CheckStateTag("AttackTagL"))
        {
            weaponColliderLeft.enabled = true;
        }
        else
        {
            weaponColliderRight.enabled = true;
        }
    }

    public void WeaponDisable()
    {
        weaponColliderLeft.enabled = false;
        weaponColliderRight.enabled = false;
    }

    public void CounterBackEnable()
    {
        actorManager.stateManager.SetIsCounterBack(true);
    }

    public void CounterBackDisable()
    {
        actorManager.stateManager.SetIsCounterBack(false);
    }

    public void ChangeDualHands(bool DualOn)
    {
        actorManager.ChangeDualHands(DualOn);
    }
}
