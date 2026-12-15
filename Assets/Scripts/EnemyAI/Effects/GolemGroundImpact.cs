using UnityEngine;

/// <summary>在已开启的拳脚伤害窗内，找到肢体首次触及的地面。</summary>
public sealed class GolemGroundImpact : MonoBehaviour
{
    /// <summary>等待这一肢体落地的伤害碰撞体。</summary>
    private SphereCollider limb;
    /// <summary>踏地形成朝向外侧的扇形，拳击形成围绕触点的碎裂。</summary>
    private bool stomp;
    /// <summary>双拳砸地会在每个落拳点压出坑底，再将断板推向两侧。</summary>
    private bool doubleFist;
    /// <summary>踏地在石像坐标中朝向对应脚的外前方。</summary>
    private Vector3 direction;

    /// <summary>只跟踪当前伤害窗，每只拳脚在本次窗口触发一次。</summary>
    public void Watch(SphereCollider part, bool foot, Vector3 outward, bool paired)
    {
        limb = part;
        stomp = foot;
        direction = outward;
        doubleFist = paired;
        enabled = true;
    }

    /// <summary>动画更新后把碰撞球底部与实际地表比较，停止追踪已关闭的伤害窗。</summary>
    private void LateUpdate()
    {
        if (!limb || !limb.enabled) { enabled = false; return; }
        var center = limb.transform.TransformPoint(limb.center);
        var radius = limb.bounds.extents.y;
        if (!Physics.Raycast(center + Vector3.up * radius, Vector3.down, out var hit, 2f * radius + .015f,
            LayerMask.GetMask("Ground"), QueryTriggerInteraction.Ignore)) return;
        var effect = new GameObject("石像落地碎石");
        effect.transform.SetPositionAndRotation(hit.point + hit.normal * .014f,
            Quaternion.LookRotation(Vector3.ProjectOnPlane(direction, hit.normal).normalized, hit.normal));
        effect.AddComponent<GolemGroundFracture>().Play(radius, stomp, hit, doubleFist);
        enabled = false;
    }
}