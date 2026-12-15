using UnityEngine;

/// <summary>在投石动画算出躯干姿势后，让两条手臂共同托住同一块巨石。</summary>
[DisallowMultipleComponent]
public sealed class GolemBoulderHold : MonoBehaviour
{
    /// <summary>提供投石动画、离手请求和石像模型。</summary>
    private GolemEnemyController owner;
    /// <summary>旧骨架左肩、肘和腕。</summary>
    private Transform[] left;
    /// <summary>旧骨架右肩、肘和腕。</summary>
    private Transform[] right;
    /// <summary>左腕在石块自身坐标中的位置，使固定岩拳从左下方承重。</summary>
    private static readonly Vector3 LeftWrist = new Vector3(-.54214f, -.297f, -.255f);
    /// <summary>左腕相对石面的贴合朝向，用掌块顶点对石面标定。</summary>
    private static readonly Quaternion LeftRotation = new Quaternion(-.157492f, -.085302f, .888459f, -.422564f);
    /// <summary>右腕在石块坐标中的位置，由武器承托点反算。</summary>
    private Vector3 rightWrist;
    /// <summary>右腕在石块坐标中的朝向，与实际承托点互为逆旋转。</summary>
    private Quaternion rightRotation;
    /// <summary>沿原动画起落调整石心高度，曲线值是肩部到石心的竖直距离。</summary>
    private static readonly AnimationCurve Height = new AnimationCurve(
        new Keyframe(1.20f, -.54f), new Keyframe(1.69f, -.69f), new Keyframe(2.12f, -.39f),
        new Keyframe(2.69f, .76f), new Keyframe(3.07f, .63f), new Keyframe(3.70f, .74f),
        new Keyframe(4.29f, .92f), new Keyframe(4.57f, .86f), new Keyframe(4.87f, .48f), new Keyframe(5.18f, -.12f));
    /// <summary>石心随动作靠近或远离胸口，给脸部和前臂留出空间。</summary>
    private static readonly AnimationCurve Forward = new AnimationCurve(
        new Keyframe(1.3f, .56f), new Keyframe(1.72f, .64f), new Keyframe(2.22f, .66f),
        new Keyframe(2.77f, .39f), new Keyframe(3.35f, .50f), new Keyframe(4.27f, .17f),
        new Keyframe(4.61f, .28f), new Keyframe(4.88f, .70f), new Keyframe(5.18f, .79f));
    /// <summary>石块从捧起到越过肩顶，再随双腕向前倾出的角度。</summary>
    private static readonly AnimationCurve Tilt = new AnimationCurve(
        new Keyframe(1.4f, -8f), new Keyframe(2.2f, -17f), new Keyframe(3.0f, -9f),
        new Keyframe(4.32f, -26f), new Keyframe(4.70f, -7f), new Keyframe(4.98f, 30f));
    /// <summary>正式投石状态的短名哈希。</summary>
    private static readonly int ThrowState = Animator.StringToHash("Golem_atk_throwstone");

    /// <summary>登记石像骨架和实际持石挂点，投石以外的招式继续使用原动画。</summary>
    internal void Bind(GolemEnemyController controller, Transform grip)
    {
        owner = controller;
        var a = owner.animator;
        left = new[] { a.GetBoneTransform(HumanBodyBones.LeftUpperArm), a.GetBoneTransform(HumanBodyBones.LeftLowerArm), a.GetBoneTransform(HumanBodyBones.LeftHand) };
        right = new[] { a.GetBoneTransform(HumanBodyBones.RightUpperArm), a.GetBoneTransform(HumanBodyBones.RightLowerArm), a.GetBoneTransform(HumanBodyBones.RightHand) };
        rightRotation = Quaternion.Inverse(grip.rotation) * right[2].rotation;
        rightWrist = Quaternion.Inverse(grip.rotation) * (right[2].position - grip.position);
    }

    /// <summary>按动画时刻求出两个掌位，保留原动画的肩部转体，离手后渐渐交回手臂。</summary>
    private void LateUpdate()
    {
        if (owner == null || Time.deltaTime <= 0f || !owner.IsThrowingBoulder) return;
        var state = owner.animator.GetCurrentAnimatorStateInfo(0);
        if (state.shortNameHash == ThrowState)
        {
            float t = state.normalizedTime * state.length;
            float approach = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.15f, 1.64f, t));
            float recover = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4.88f, 5.35f, t));
            float weight = approach * recover;
            if (weight > 0f) Hold(t, weight);
        }
        owner.FinishBoulderPose();
    }

    /// <summary>同时约束两只手腕的可达距离，防止抬得最高时一侧手臂够不到石块。</summary>
    private void Hold(float time, float weight)
    {
        var facing = owner.PlayerModel.transform.rotation;
        var across = Vector3.ProjectOnPlane(right[0].position - left[0].position, Vector3.up).normalized;
        var shoulderFacing = Quaternion.LookRotation(Vector3.Cross(across, Vector3.up), Vector3.up);
        var yaw = Quaternion.Slerp(facing, shoulderFacing, .62f);
        var orientation = yaw * Quaternion.Euler(Tilt.Evaluate(time), -8f, 4f);
        var midpoint = (left[0].position + right[0].position) * .5f;
        var center = midpoint + yaw * Vector3.forward * Forward.Evaluate(time) + Vector3.up * Height.Evaluate(time);
        center.y = Mathf.Max(owner.transform.position.y + .38f, center.y);
        var l = orientation * LeftWrist;
        var r = orientation * rightWrist;
        for (int i = 0; i < 5; i++)
        {
            center = LimitReach(left, center, l);
            center = LimitReach(right, center, r);
        }
        SetArm(left, center + l, orientation * LeftRotation, yaw * new Vector3(-1.25f, -.47f, -.63f), weight);
        SetArm(right, center + r, orientation * rightRotation, yaw * new Vector3(1.25f, -.47f, -.63f), weight);
    }

    /// <summary>把石心收回手臂可达范围，手肘保留小幅弯曲。</summary>
    private static Vector3 LimitReach(Transform[] arm, Vector3 center, Vector3 wristOffset)
    {
        float length = Vector3.Distance(arm[0].position, arm[1].position) + Vector3.Distance(arm[1].position, arm[2].position);
        var shoulder = arm[0].position;
        return shoulder + Vector3.ClampMagnitude(center + wristOffset - shoulder, length * .975f) - wristOffset;
    }

    /// <summary>保持两段臂骨的长度，用目标腕位和外侧肘向解出上臂、前臂及手腕姿态。</summary>
    private static void SetArm(Transform[] arm, Vector3 target, Quaternion wrist, Vector3 pole, float weight)
    {
        var upper = arm[0];
        var lower = arm[1];
        var hand = arm[2];
        var originalUpper = upper.localRotation;
        var originalLower = lower.localRotation;
        var originalHand = hand.localRotation;
        var delta = target - upper.position;
        float upperLength = Vector3.Distance(upper.position, lower.position);
        float lowerLength = Vector3.Distance(lower.position, hand.position);
        float distance = Mathf.Clamp(delta.magnitude, Mathf.Abs(upperLength - lowerLength) + .001f, upperLength + lowerLength - .001f);
        var axis = delta.normalized;
        var bend = Vector3.ProjectOnPlane(pole, axis).normalized;
        float along = (upperLength * upperLength + distance * distance - lowerLength * lowerLength) / (2f * distance);
        var elbow = upper.position + axis * along + bend * Mathf.Sqrt(Mathf.Max(0f, upperLength * upperLength - along * along));
        upper.rotation = Quaternion.FromToRotation(lower.position - upper.position, elbow - upper.position) * upper.rotation;
        lower.rotation = Quaternion.FromToRotation(hand.position - lower.position, target - lower.position) * lower.rotation;
        hand.rotation = wrist;
        upper.localRotation = Quaternion.Slerp(originalUpper, upper.localRotation, weight);
        lower.localRotation = Quaternion.Slerp(originalLower, lower.localRotation, weight);
        hand.localRotation = Quaternion.Slerp(originalHand, hand.localRotation, weight);
    }
}