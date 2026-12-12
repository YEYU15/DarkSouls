#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>只在编辑器运行模式生成，记录玩家每段攻击的武器碰撞开启帧和假人接触结果。</summary>
public sealed class AttackWindowDummy : MonoBehaviour
{
    private const string MenuPath = "Tools/战斗测试/放置攻击测试假人";
    private const int HistoryLimit = 7;

    /// <summary>一段攻击从进入动画状态到退出的记录。</summary>
    private sealed class AttackSample
    {
        public string Label;
        public float ClipFrames;
        public float? OpenFrame;
        public bool TouchedDummy;
    }

    private readonly List<AttackSample> history = new List<AttackSample>();
    private WeaponManager weapons;
    private Animator animator;
    private AttackSample current;
    private int currentStateHash;
    private float previousProgress;

    [MenuItem(MenuPath, true)]
    private static bool CanPlaceDummy()
    {
        return EditorApplication.isPlaying;
    }

    /// <summary>把不会移动的目标放到玩家正前方。重复执行时移动现有假人并保留记录。</summary>
    [MenuItem(MenuPath)]
    private static void PlaceDummy()
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        ActorManager actor = player != null ? player.GetComponent<ActorManager>() : null;
        if (actor == null || actor.weaponManager == null || actor.actorController.animator == null)
        {
            Debug.LogWarning("请先在运行模式进入能操控玩家的场景，再放置攻击测试假人。");
            return;
        }

        Vector3 direction = Vector3.ProjectOnPlane(actor.actorController.PlayerModel.transform.forward, Vector3.up).normalized;
        Vector3 feet = player.transform.position + direction * 1.5f;
        if (Physics.Raycast(feet + Vector3.up, Vector3.down, out RaycastHit ground, 2f, LayerMask.GetMask("Ground"), QueryTriggerInteraction.Ignore))
            feet.y = ground.point.y;

        AttackWindowDummy dummy = FindAnyObjectByType<AttackWindowDummy>();
        if (dummy == null)
        {
            GameObject target = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            target.name = "Attack Test Dummy";
            target.layer = LayerMask.NameToLayer("Sensor");
            target.GetComponent<CapsuleCollider>().isTrigger = true;
            Rigidbody body = target.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            dummy = target.AddComponent<AttackWindowDummy>();
            dummy.weapons = actor.weaponManager;
            dummy.animator = actor.actorController.animator;
            dummy.weapons.AttackColliderOpened += dummy.RecordOpen;
        }

        dummy.transform.position = feet + Vector3.up;
    }

    private void OnDestroy()
    {
        if (weapons != null) weapons.AttackColliderOpened -= RecordOpen;
    }

    private void LateUpdate()
    {
        if (animator != null) ObserveAttack(animator.GetCurrentAnimatorStateInfo(0));
    }

    /// <summary>进入每个攻击状态时建立记录，碰撞体没有开启的攻击也会出现在面板里。</summary>
    private void ObserveAttack(AnimatorStateInfo state)
    {
        if (state.IsName("HeavyAttackWindup") ||
            (!state.IsTag("AttackTagR") && !state.IsTag("AttackTagL") && !state.IsName("JumpAttack") && !state.IsName("JumpAttackLeft")))
        {
            current = null;
            return;
        }

        if (current == null || currentStateHash != state.fullPathHash || state.normalizedTime < previousProgress)
        {
            AnimationClip clip = animator.GetCurrentAnimatorClipInfo(0)[0].clip;
            string grip = weapons.IsTwoHanded ? "2H" : "1H";
            string hand = weapons.GetAttackSide();
            current = new AttackSample { Label = grip + " " + hand + " " + clip.name, ClipFrames = clip.length * clip.frameRate };
            currentStateHash = state.fullPathHash;
            history.Insert(0, current);
            if (history.Count > HistoryLimit) history.RemoveAt(HistoryLimit);
        }
        previousProgress = state.normalizedTime;
    }

    private void RecordOpen(Collider weapon)
    {
        if (!weapon.gameObject.activeInHierarchy) return;
        AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
        ObserveAttack(state);
        if (current != null && !current.OpenFrame.HasValue)
            current.OpenFrame = state.normalizedTime * current.ClipFrames;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Weapon")) return;
        WeaponController source = other.GetComponentInParent<WeaponController>();
        if (source == null || source.weaponManager != weapons) return;

        ObserveAttack(animator.GetCurrentAnimatorStateInfo(0));
        if (current != null) current.TouchedDummy = true;
    }

    private void OnGUI()
    {
        GUILayout.BeginArea(new Rect(Mathf.Max(10f, Screen.width - 505f), 15f, 490f, 240f), GUI.skin.box);
        GUILayout.Label("Attack Test Dummy   |   Latest attack first");
        foreach (AttackSample sample in history)
        {
            string open = sample.OpenFrame.HasValue ? $"OPEN @ F{sample.OpenFrame.Value:0.#}" :
                sample == current ? "WAITING" : "NO OPEN";
            string contact = sample.TouchedDummy ? "CONTACT" : "NO CONTACT";
            GUILayout.Label($"{sample.Label}   |   {open}   |   {contact}");
        }
        GUILayout.EndArea();
    }
}
#endif
