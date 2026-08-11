using UnityEngine;

// 脚本挂载时如果没有会自动挂载一个 CapsuleCollider
[RequireComponent(typeof(CapsuleCollider))]
public class BattleManager : MonoBehaviour
{
    public ActorManager actorManager;
    private CapsuleCollider defCollider;

    void Start()
    {
        defCollider = GetComponent<CapsuleCollider>();
        defCollider.center = Vector3.up * 1.0f;
        defCollider.height = 2.0f;
        defCollider.radius = 0.25f;
        defCollider.isTrigger = true;
    }

    void OnTriggerEnter(Collider collider)
    {
        if (collider.tag == "Weapon")
        {
            actorManager.Damage();
        }
    }
}
