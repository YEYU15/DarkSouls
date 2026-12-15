using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>为 E03 大剑兵生成收势验收剪辑，并为指定攻击校准战斗剪辑和验收剪辑中的武器挂点。</summary>
[InitializeOnLoad]
public static class GreatswordRecoveryPreviewBuilder
{
    /// <summary>原大剑兵工作动画目录。</summary>
    private const string Source = "Assets/Art/Animator/Enemies/Greatsword/";
    /// <summary>新版脚本导入后消费的生成请求。</summary>
    private const string Request = "Library/GreatswordRecoveryPreview-hand-only-final.pending";
    /// <summary>连续稳定处于编辑模式后才允许采样。</summary>
    private static double readyAt = double.PositiveInfinity;
    /// <summary>收剑开始时间，晚于最后一个伤害窗口，不延长原片段。</summary>
    private const float RecoveryStart = .85f;
    /// <summary>收剑结束时间，早于原动画退出点，保留短暂稳定姿势。</summary>
    private const float RecoveryEnd = 1.98f;

    /// <summary>脚本导入后等待编辑模式，不切换用户的播放状态或视角。</summary>
    static GreatswordRecoveryPreviewBuilder() => EditorApplication.update += BuildPending;

    /// <summary>仅在 B5 编辑场景稳定一秒后生成一次试验，失败时写明原因。</summary>
    private static void BuildPending()
    {
        if (!File.Exists(Request)) return;
        if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode ||
            Application.isPlaying || EditorApplication.isCompiling || EditorApplication.isUpdating ||
            SceneManager.GetActiveScene().path != "Assets/Scenes/Tests/GreatswordB5.unity")
        {
            readyAt = double.PositiveInfinity;
            return;
        }
        if (double.IsPositiveInfinity(readyAt)) readyAt = EditorApplication.timeSinceStartup + 1d;
        if (EditorApplication.timeSinceStartup < readyAt) return;
        File.Delete(Request);
        try { Build(); }
        catch (Exception error)
        {
            File.WriteAllText("Logs/GreatswordRecoveryPreview.txt", "FAILED\n" + error);
            Debug.LogException(error);
        }
    }

    /// <summary>采样右臂的肩后持剑姿势，写入试验单刀与待机，核对伤害阶段及收势终点。</summary>
    [MenuItem("Tools/Enemy/生成单刀收剑试验")]
    public static void Build()
    {
        if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("请停止播放后生成收剑试验，无须关闭 Unity。");
        var panel = Object.FindAnyObjectByType<EnemyCombatB4Panel>();
        var model = panel.Sword.PlayerModel;
        if (model.name != "SKM_k25_Full") throw new InvalidOperationException("本次试验只针对 E03 大剑兵。");
        var animator = model.GetComponent<Animator>();
        var carry = model.GetComponentInChildren<GreatswordShoulderCarry>();
        var blade = carry.GetComponentInParent<BoxCollider>();
        var grip = new SerializedObject(carry);
        Vector3 originalPosition = grip.FindProperty("gripOffset").vector3Value;
        Quaternion originalRotation = grip.FindProperty("gripRotation").quaternionValue;
        var transforms = model.GetComponentsInChildren<Transform>();
        var pose = transforms.Select(t => (t.localPosition, t.localRotation, t.localScale)).ToArray();
        bool events = animator.fireEvents;
        bool motion = animator.applyRootMotion;
        var originalAttack = AssetDatabase.LoadAssetAtPath<AnimationClip>(Source + "Combo_Attack_01_01.anim");
        var originalIdle = AssetDatabase.LoadAssetAtPath<AnimationClip>(Source + "Idle_Combat.anim");
        AnimationClip attack = null, idle = null;
        animator.fireEvents = false;
        animator.applyRootMotion = false;
        try
        {
            // 每次采样都恢复同一个场景姿势，防止前一次动画留下根位移或展示剑的偏移。
            void Sample(AnimationClip clip, float time)
            {
                for (int i = 0; i < transforms.Length; i++)
                {
                    transforms[i].SetLocalPositionAndRotation(pose[i].localPosition, pose[i].localRotation);
                    transforms[i].localScale = pose[i].localScale;
                }
                carry.transform.SetLocalPositionAndRotation(originalPosition, originalRotation);
                SampleClip(animator, clip, time);
            }

            // 收势以用户认可的原待机为唯一目标，不再用另一招的前摇替换待机。
            var indices = Enumerable.Range(0, HumanTrait.MuscleCount).Where(i => IsRightArm(HumanTrait.MuscleName[i]) || IsGripDetail(HumanTrait.MuscleName[i])).ToArray();
            var report = new StringBuilder();
            float[] target = ReadAuthoredRestPose(originalIdle, indices, report);
            Quaternion shoulderRotation = grip.FindProperty("shoulderRotation").quaternionValue;
            Vector3 gripShift = grip.FindProperty("shoulderGripOffset").vector3Value;
            Vector3 acceptedPosition = shoulderRotation * originalPosition + gripShift;
            Quaternion acceptedRotation = shoulderRotation * originalRotation;
            var joints = new[] { HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand }
                .Select(animator.GetBoneTransform).ToArray();
            Bounds meshBounds = carry.GetComponent<MeshFilter>().sharedMesh.bounds;
            Vector3 localTip = new Vector3(meshBounds.center.x, meshBounds.min.y, meshBounds.center.z);

            Sample(originalIdle, 0f);
            carry.transform.SetLocalPositionAndRotation(acceptedPosition, acceptedRotation);
            var acceptedJoints = joints.Select(joint => (joint.position, joint.rotation)).ToArray();
            Vector3 acceptedTip = carry.transform.TransformPoint(localTip);
            Quaternion acceptedSword = carry.transform.rotation;
            Vector3 acceptedSwordPosition = carry.transform.position;
            Vector3 gripFocus = animator.GetBoneTransform(HumanBodyBones.RightHand).position + model.transform.up * .12f;
            GreatswordBossAppearance.CaptureShoulderPreview(model.transform, "Logs/GreatswordGrip-before.png",
                model.transform.right * 5f - model.transform.forward * 3f, .34f, gripFocus);
            GreatswordBossAppearance.CaptureShoulderPreview(model.transform, "Logs/GreatswordRecoveryPreview-before.png",
                model.transform.right * 5f - model.transform.forward * 3f);
            GreatswordBossAppearance.CaptureShoulderPreview(model.transform, "Logs/GreatswordRecoveryPreview-before-back.png",
                -model.transform.forward * 6f);

            attack = MakeClip(originalAttack, "SingleAttack_ShoulderRecovery", target, indices, false);
            idle = MakeClip(originalIdle, "Idle_ShoulderRecovery", target, indices, true);
            string bladePath = AnimationUtility.CalculateTransformPath(carry.transform, model.transform);
            // 手腕微调后补偿剑的局部绑定，保留靠背角度并小幅对齐手中的握点。
            Sample(idle, 0f);
            // 用中指围握的内部中心对齐剑柄，保留剑的靠背角度，只允许小幅平移。
            Vector3 palm = (animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal).position +
                animator.GetBoneTransform(HumanBodyBones.RightMiddleDistal).position) * .5f;
            Vector3 localGrip = new Vector3(meshBounds.center.x, Mathf.Lerp(meshBounds.min.y, meshBounds.max.y, .895f), meshBounds.center.z);
            carry.transform.rotation = acceptedSword;
            carry.transform.position = acceptedSwordPosition;
            Vector3 gripCorrection = palm - carry.transform.TransformPoint(localGrip);
            report.AppendLine($"握柄对齐平移量：{gripCorrection.magnitude:F4} 米。");
            if (gripCorrection.magnitude > .10f) throw new InvalidOperationException("握柄对齐超过局部微调范围。");
            acceptedSwordPosition += gripCorrection;
            acceptedTip += gripCorrection;
            Quaternion adjustedRotation = Quaternion.Inverse(carry.transform.parent.rotation) * acceptedSword;
            Vector3 adjustedPosition = carry.transform.parent.InverseTransformPoint(acceptedSwordPosition);
            shoulderRotation = adjustedRotation * Quaternion.Inverse(originalRotation);
            gripShift = adjustedPosition - shoulderRotation * originalPosition;
            SetGripCurves(attack, bladePath, originalPosition, originalRotation, shoulderRotation, gripShift, false);
            SetGripCurves(idle, bladePath, originalPosition, originalRotation, shoulderRotation, gripShift, true);

            // 以上固定为上一版的剑和身体轨迹；本轮只进一步向内转手，不重新移动剑柄。
            Sample(idle, 0f);
            GreatswordBossAppearance.CaptureShoulderPreview(model.transform, "Logs/GreatswordGrip-hand-only-before.png",
                model.transform.right * 3f + model.transform.forward * 5f, .34f, gripFocus);
            var baselineAttack = attack;
            var baselineIdle = idle;
            try
            {
                target[Array.IndexOf(HumanTrait.MuscleName, "Right Hand In-Out")] += .45f;
                attack = MakeClip(originalAttack, "SingleAttack_ShoulderRecovery", target, indices, false);
                idle = MakeClip(originalIdle, "Idle_ShoulderRecovery", target, indices, true);
                KeepSwordMotion(baselineAttack, attack, carry.transform, bladePath, Sample, report);
                KeepSwordMotion(baselineIdle, idle, carry.transform, bladePath, Sample, report);
            }
            finally
            {
                Object.DestroyImmediate(baselineAttack);
                Object.DestroyImmediate(baselineIdle);
            }

            // 最后一刀的有效阶段必须与原剪辑一致。这里比较采样姿势，不代替实际战斗命中测试。
            float maximumError = 0f;
            float maximumRotationError = 0f;
            foreach (float time in new[] { .22f, .26666668f, .31666667f, .36666667f, .50f })
            {
                Sample(originalAttack, time);
                Vector3 hand = animator.GetBoneTransform(HumanBodyBones.RightHand).position;
                Vector3 tip = blade.transform.TransformPoint(blade.center - Vector3.up * blade.size.y * .5f);
                Vector3 visiblePosition = carry.transform.position;
                Quaternion visibleRotation = carry.transform.rotation;
                Sample(attack, time);
                maximumRotationError = Mathf.Max(maximumRotationError, Quaternion.Angle(visibleRotation, carry.transform.rotation));
                maximumError = Mathf.Max(maximumError,
                    Vector3.Distance(visiblePosition, carry.transform.position),
                    Vector3.Distance(hand, animator.GetBoneTransform(HumanBodyBones.RightHand).position),
                    Vector3.Distance(tip, blade.transform.TransformPoint(blade.center - Vector3.up * blade.size.y * .5f)));
            }
            if (maximumError > .001f || maximumRotationError > .05f)
                throw new InvalidOperationException($"试验改变了挥砍阶段：位置差 {maximumError}，方向差 {maximumRotationError}。");
            var originalEvents = AnimationUtility.GetAnimationEvents(originalAttack);
            var testEvents = AnimationUtility.GetAnimationEvents(attack);
            if (originalEvents.Length != testEvents.Length ||
                originalEvents.Where((e, i) => e.time != testEvents[i].time || e.functionName != testEvents[i].functionName).Any())
                throw new InvalidOperationException("试验不允许改变动画事件。");

            float maxFrameTurn = 0f;
            Quaternion previousSword = Quaternion.identity;
            for (int frame = 0; frame <= 80; frame++)
            {
                float time = Mathf.Lerp(RecoveryStart, attack.length, frame / 80f);
                Sample(attack, time);
                if (frame > 0) maxFrameTurn = Mathf.Max(maxFrameTurn, Quaternion.Angle(previousSword, carry.transform.rotation));
                previousSword = carry.transform.rotation;
            }
            report.AppendLine($"收势连续采样最大相邻帧剑方向变化：{maxFrameTurn:F2} 度（约 60 帧每秒）。");
            if (maxFrameTurn > 25f) throw new InvalidOperationException("收势出现单帧方向跳变：" + maxFrameTurn);
            Sample(attack, attack.length * .98f);
            Vector3 attackHand = animator.GetBoneTransform(HumanBodyBones.RightHand).position;
            Quaternion attackSword = carry.transform.rotation;
            Vector3 direction = -carry.transform.up;
            float armError = joints.Take(1).Select((joint, i) => Quaternion.Angle(joint.rotation, acceptedJoints[i].rotation)).Max();
            float tipError = Vector3.Distance(carry.transform.TransformPoint(localTip), acceptedTip);
            report.AppendLine($"收势末端对比微调待机目标：上臂最大旋转差 {armError:F3} 度，剑尖位置差 {tipError:F4} 米。");
            if (armError > 5f || tipError > .12f)
                throw new InvalidOperationException("收势没有回到认可的起始姿势。\n" + report);
            float back = Vector3.Dot(direction, -model.transform.forward);
            float up = Vector3.Dot(direction, model.transform.up);
            GreatswordBossAppearance.CaptureShoulderPreview(model.transform, "Logs/GreatswordRecoveryPreview-end.png",
                model.transform.right * 5f - model.transform.forward * 3f);
            GreatswordBossAppearance.CaptureShoulderPreview(model.transform, "Logs/GreatswordRecoveryPreview-front.png",
                model.transform.right * 3f + model.transform.forward * 5f);
            GreatswordBossAppearance.CaptureShoulderPreview(model.transform, "Logs/GreatswordRecoveryPreview-after-back.png",
                -model.transform.forward * 6f);
            if (back <= .1f || up >= .1f)
                throw new InvalidOperationException($"收势未回到靠背方向：back={back:F3}, up={up:F3}。");

            Sample(idle, 0f);
            float handGap = Vector3.Distance(attackHand, animator.GetBoneTransform(HumanBodyBones.RightHand).position);
            float swordGap = Quaternion.Angle(attackSword, carry.transform.rotation);
            float idleArmError = joints.Take(1).Select((joint, i) => Quaternion.Angle(joint.rotation, acceptedJoints[i].rotation)).Max();
            float wristChange = Quaternion.Angle(joints[2].rotation, acceptedJoints[2].rotation);
            report.AppendLine($"手部整体调整旋转量：{wristChange:F3} 度。");
            float forearmChange = Quaternion.Angle(joints[1].rotation, acceptedJoints[1].rotation);
            report.AppendLine($"前臂变化：{forearmChange:F3} 度；上臂保持原姿势。");
            if (forearmChange > .05f) throw new InvalidOperationException("本次微调不应改变前臂：" + forearmChange);
            GreatswordBossAppearance.CaptureShoulderPreview(model.transform, "Logs/GreatswordGrip-after.png",
                model.transform.right * 5f - model.transform.forward * 3f, .34f, gripFocus);
            GreatswordBossAppearance.CaptureShoulderPreview(model.transform, "Logs/GreatswordGrip-after-front.png",
                model.transform.right * 3f + model.transform.forward * 5f, .34f, gripFocus);
            float idleTipError = Vector3.Distance(carry.transform.TransformPoint(localTip), acceptedTip);
            float idleSwordError = Quaternion.Angle(carry.transform.rotation, acceptedSword);
            report.AppendLine($"试验待机对比目标：上臂仍采用原待机，旋转差 {idleArmError:F4} 度，剑尖差 {idleTipError:F6} 米，剑旋转差 {idleSwordError:F4} 度。");
            if (idleArmError > .05f || idleTipError > .001f || idleSwordError > .05f)
                throw new InvalidOperationException("试验待机与用户认可的原待机不一致。\n" + report);
            report.AppendLine($"有效攻击阶段最大位置偏差：{maximumError:F6} 米，剑方向差 {maximumRotationError:F4} 度；动画事件一致。");
            report.AppendLine($"收势 98% → 待机首帧：右手位置差 {handGap:F4} 米，剑旋转差 {swordGap:F2} 度。");
            report.AppendLine($"收势末端刀尖方向：朝后 {back:F3}，向上 {up:F3}。");
            GreatswordBossAppearance.CaptureShoulderPreview(model.transform, "Logs/GreatswordRecoveryPreview-idle.png",
                model.transform.right * 5f - model.transform.forward * 3f);
            foreach (float time in new[] { .85f, 1.25f, 1.65f })
            {
                Sample(attack, time);
                GreatswordBossAppearance.CaptureShoulderPreview(model.transform,
                    "Logs/GreatswordRecoveryPreview-" + time.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + ".png",
                    model.transform.right * 5f - model.transform.forward * 3f);
            }
            if (!AssetDatabase.IsValidFolder(GreatswordRecoveryPreview.Folder))
                AssetDatabase.CreateFolder(Source.TrimEnd('/'), "RecoveryPreview");
            SaveClip(attack, GreatswordRecoveryPreview.Folder + "/SingleAttack.anim");
            SaveClip(idle, GreatswordRecoveryPreview.Folder + "/Idle.anim");
            // 仅保存本次生成的两份试验资产，不替用户保存其他未完成的资源改动。
            AssetDatabase.SaveAssetIfDirty(AssetDatabase.LoadAssetAtPath<AnimationClip>(GreatswordRecoveryPreview.Folder + "/SingleAttack.anim"));
            AssetDatabase.SaveAssetIfDirty(AssetDatabase.LoadAssetAtPath<AnimationClip>(GreatswordRecoveryPreview.Folder + "/Idle.anim"));
            report.AppendLine("编辑器动画采样通过。尚未执行 Play 模式实战；请从手动面板进入单刀收剑试验。");
            File.WriteAllText("Logs/GreatswordRecoveryPreview.txt", report.ToString());
            Debug.Log(report.ToString());
        }
        finally
        {
            animator.fireEvents = events;
            animator.applyRootMotion = motion;
            for (int i = 0; i < transforms.Length; i++)
            {
                transforms[i].SetLocalPositionAndRotation(pose[i].localPosition, pose[i].localRotation);
                transforms[i].localScale = pose[i].localScale;
            }
            if (attack != null && !AssetDatabase.Contains(attack)) Object.DestroyImmediate(attack);
            if (idle != null && !AssetDatabase.Contains(idle)) Object.DestroyImmediate(idle);
        }
    }

    /// <summary>复用已验收待机的右臂、手指和剑位置，为三招地面单段攻击生成独立收势副本。</summary>
    [MenuItem("Tools/Enemy/生成地面单段收剑验收")]
    public static void BuildGroundSingles() => BuildGroundRecoveries(GreatswordRecoveryPreview.GroundSingles, false);

    /// <summary>只生成地面连招的末段收势副本，不重写已验收单段。</summary>
    [MenuItem("Tools/Enemy/生成地面连招收剑验收")]
    public static void BuildGroundCombos()
    {
        BuildGroundRecoveries(GreatswordRecoveryPreview.GroundCombos.Select(move =>
            (Id: move.ClipId, move.Label, move.RecoveryStart, move.RecoveryEnd)).ToArray(), true);
        // 末段副本重新生成后同时补回旋风斩挂剑修正，避免菜单重建覆盖修复。
        BuildAttackGrips();
    }

    /// <summary>共用收势生成与校验，只改指定片段最后关窗之后，保留追踪事件、根运动和原状态图。</summary>
    private static void BuildGroundRecoveries((string Id, string Label, float RecoveryStart, float RecoveryEnd)[] moves, bool combos, bool air = false)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("请停止播放后生成，不需要关闭 Unity。");
        var model = Object.FindAnyObjectByType<EnemyCombatB4Panel>().Sword.PlayerModel;
        var animator = model.GetComponent<Animator>();
        var carry = model.GetComponentInChildren<GreatswordShoulderCarry>();
        var blade = carry.GetComponentInParent<BoxCollider>();
        var settings = new SerializedObject(carry);
        Vector3 originalPosition = settings.FindProperty("gripOffset").vector3Value;
        Quaternion originalRotation = settings.FindProperty("gripRotation").quaternionValue;
        var transforms = model.GetComponentsInChildren<Transform>();
        var poses = transforms.Select(t => (t.localPosition, t.localRotation, t.localScale)).ToArray();
        bool events = animator.fireEvents, rootMotion = animator.applyRootMotion;
        var generated = new System.Collections.Generic.List<(AnimationClip Clip, string Path)>();
        string reportPath = air ? "Logs/GreatswordAirRecovery.txt" : combos ? "Logs/GreatswordComboRecovery.txt" : "Logs/GreatswordGroundRecovery.txt";
        var report = new StringBuilder("收势：只生成指定片段的验收副本，原动画、追踪代码、状态图与伤害数据不修改。\n");
        var protectedPaths = moves.Select(move => Source + move.Id + ".anim")
            .Concat(new[] { Source + "Combo_Attack_01_01.anim", Source + "Tornado_Attack_Start.anim",
                Source + "Tornado_Attack_Loop.anim", Source + "GreatswordEnemy.controller",
                "Assets/Scripts/EnemyAI/GreatswordEnemyController.cs" })
            .Distinct().ToDictionary(path => path, AssetDatabase.GetAssetDependencyHash);
        try
        {
            animator.fireEvents = false;
            animator.applyRootMotion = false;
            void Sample(AnimationClip clip, float time)
            {
                for (int i = 0; i < transforms.Length; i++)
                {
                    transforms[i].SetLocalPositionAndRotation(poses[i].localPosition, poses[i].localRotation);
                    transforms[i].localScale = poses[i].localScale;
                }
                carry.transform.SetLocalPositionAndRotation(originalPosition, originalRotation);
                SampleClip(animator, clip, time);
            }
            var idle = AssetDatabase.LoadAssetAtPath<AnimationClip>(GreatswordRecoveryPreview.Folder + "/Idle.anim");
            var indices = Enumerable.Range(0, HumanTrait.MuscleCount)
                .Where(i => IsRightArm(HumanTrait.MuscleName[i]) || IsGripDetail(HumanTrait.MuscleName[i])).ToArray();
            var target = new float[HumanTrait.MuscleCount];
            foreach (int index in indices)
                target[index] = AnimationUtility.GetEditorCurve(idle,
                    EditorCurveBinding.FloatCurve("", typeof(Animator), GripCurveName(HumanTrait.MuscleName[index]))).Evaluate(0f);
            Sample(idle, 0f);
            Vector3 restPosition = carry.transform.localPosition;
            Quaternion restRotation = carry.transform.localRotation;
            Quaternion offset = restRotation * Quaternion.Inverse(originalRotation);
            Vector3 shift = restPosition - offset * originalPosition;
            string path = AnimationUtility.CalculateTransformPath(carry.transform, model.transform);
            var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            var middle = animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
            Vector3 restDirection = model.transform.InverseTransformDirection(-carry.transform.up);
            var allowed = indices.Select(i => GripCurveName(HumanTrait.MuscleName[i])).ToHashSet();

            foreach (var move in moves)
            {
                var source = AssetDatabase.LoadAssetAtPath<AnimationClip>(Source + move.Id + ".anim");
                var sourceEvents = AnimationUtility.GetAnimationEvents(source);
                float lastClose = sourceEvents.Where(e => e.functionName == "WeaponDisable").Select(e => e.time).DefaultIfEmpty(0f).Max();
                int expectedWindows = move.Id == "Jump_Combat_End_0" ? 0 : combos && move.Id.EndsWith("_All") ? 4 : 1;
                int aimCount = sourceEvents.Count(e => e.functionName == "AimGreatswordComboStrike");
                if (sourceEvents.Count(e => e.functionName == "OpenGreatswordWindow" && e.intParameter != 2) != expectedWindows ||
                    (combos && aimCount != (expectedWindows == 4 ? 3 : 1)) ||
                    move.RecoveryStart <= lastClose || move.RecoveryEnd >= source.length * .98f)
                    throw new InvalidOperationException(move.Id + " 伤害/追踪事件或最后关窗后的收势时间不符合本批范围。");
                var changed = MakeClip(source, move.Id + "_ShoulderRecovery", target, indices, false,
                    move.RecoveryStart, move.RecoveryEnd, 0f, combos || air);
                generated.Add((changed, GreatswordRecoveryPreview.Folder + "/" + move.Id + ".anim"));
                SetGripCurves(changed, path, originalPosition, originalRotation, offset, shift, false,
                    move.RecoveryStart, move.RecoveryEnd, 0f);

                // 除允许的右臂与手指曲线，其他身体及根运动曲线必须逐关键帧保持相同。
                foreach (var binding in AnimationUtility.GetCurveBindings(source))
                {
                    if (binding.type == typeof(Animator) && allowed.Contains(binding.propertyName)) continue;
                    var originalCurve = AnimationUtility.GetEditorCurve(source, binding);
                    var changedCurve = AnimationUtility.GetEditorCurve(changed, binding);
                    if (changedCurve == null || !originalCurve.keys.SequenceEqual(changedCurve.keys))
                        throw new InvalidOperationException(move.Id + " 修改了范围外曲线：" + binding.propertyName);
                }
                var changedEvents = AnimationUtility.GetAnimationEvents(changed);
                if (!sourceEvents.Select(EventData).SequenceEqual(changedEvents.Select(EventData)) ||
                    Mathf.Abs(changed.length - source.length) > .0001f)
                    throw new InvalidOperationException(move.Id + " 改变了动画事件或长度。");

                float positionError = 0f, rotationError = 0f;
                for (int frame = 0; frame <= Mathf.CeilToInt(move.RecoveryStart * 60f); frame++)
                {
                    float time = Mathf.Min(move.RecoveryStart, frame / 60f);
                    Sample(source, time);
                    Vector3 originalHand = hand.position;
                    Vector3 originalCenter = blade.transform.TransformPoint(blade.center);
                    Vector3 originalTip = blade.transform.TransformPoint(blade.center - Vector3.up * blade.size.y * .5f);
                    Vector3 originalVisual = carry.transform.position;
                    Quaternion originalBladeRotation = blade.transform.rotation, originalVisualRotation = carry.transform.rotation;
                    Sample(changed, time);
                    GreatswordRecoveryPreview.TurnWrist(hand, middle, carry.transform,
                        GreatswordRecoveryPreview.WristWeight(changed.name, time));
                    positionError = Mathf.Max(positionError, Vector3.Distance(originalHand, hand.position),
                        Vector3.Distance(originalCenter, blade.transform.TransformPoint(blade.center)),
                        Vector3.Distance(originalTip, blade.transform.TransformPoint(blade.center - Vector3.up * blade.size.y * .5f)),
                        Vector3.Distance(originalVisual, carry.transform.position));
                    rotationError = Mathf.Max(rotationError, Quaternion.Angle(originalBladeRotation, blade.transform.rotation),
                        Quaternion.Angle(originalVisualRotation, carry.transform.rotation));
                }
                if (positionError > .001f || rotationError > .05f)
                    throw new InvalidOperationException($"{move.Id} 起手或挥砍发生偏差：{positionError} 米 / {rotationError} 度。");

                float maxSwordStep = 0f, maxHandStep = 0f;
                Quaternion previousSword = Quaternion.identity, previousHand = Quaternion.identity;
                int steps = Mathf.CeilToInt((source.length - move.RecoveryStart) * 60f);
                for (int frame = 0; frame <= steps; frame++)
                {
                    float time = Mathf.Lerp(move.RecoveryStart, source.length * .98f, frame / (float)steps);
                    Sample(changed, time);
                    GreatswordRecoveryPreview.TurnWrist(hand, middle, carry.transform,
                        GreatswordRecoveryPreview.WristWeight(changed.name, time));
                    if (frame > 0)
                    {
                        maxSwordStep = Mathf.Max(maxSwordStep, Quaternion.Angle(previousSword, carry.transform.rotation));
                        maxHandStep = Mathf.Max(maxHandStep, Quaternion.Angle(previousHand, hand.rotation));
                    }
                    previousSword = carry.transform.rotation;
                    previousHand = hand.rotation;
                    if (frame == steps / 2)
                        GreatswordBossAppearance.CaptureShoulderPreview(model.transform, "Logs/GroundRecovery-" + move.Id + "-middle.png",
                            model.transform.right * 5f - model.transform.forward * 3f);
                }
                float directionError = Vector3.Angle(restDirection, model.transform.InverseTransformDirection(-carry.transform.up));
                if (maxSwordStep > 25f || maxHandStep > 25f || directionError > 15f)
                    throw new InvalidOperationException($"{move.Id} 收势方向不连续或未回到肩背：剑步进 {maxSwordStep} / 手步进 {maxHandStep} / 终点 {directionError}。");
                GreatswordBossAppearance.CaptureShoulderPreview(model.transform, "Logs/GroundRecovery-" + move.Id + "-end.png",
                    model.transform.right * 5f - model.transform.forward * 3f);
                report.AppendLine($"{move.Label} [{move.Id}]：片长 {source.length:F3}s，关窗 {lastClose:F3}s，收势 {move.RecoveryStart:F2}–{move.RecoveryEnd:F2}s。");
                report.AppendLine($"  保留 {expectedWindows} 个伤害窗口、{aimCount} 个逐段追踪事件。");
                report.AppendLine($"  起手至收势前：位置差 {positionError:F6}m，方向差 {rotationError:F4}°；根运动、其余身体曲线、全部事件参数及片长一致。");
                report.AppendLine($"  收势相邻帧最大：剑 {maxSwordStep:F3}° / 手 {maxHandStep:F3}°；末端与认可待机的剑方向差 {directionError:F3}°。");
            }
            // 本批全部检查通过后才保存副本，不写入原招式或用户场景。
            foreach (var item in generated)
            {
                SaveClip(item.Clip, item.Path);
                AssetDatabase.SaveAssetIfDirty(AssetDatabase.LoadAssetAtPath<AnimationClip>(item.Path));
                var saved = AssetDatabase.LoadAssetAtPath<AnimationClip>(item.Path);
                Sample(item.Clip, item.Clip.length * .98f);
                Quaternion expectedHand = hand.rotation, expectedSword = carry.transform.rotation;
                Vector3 expectedSwordPosition = carry.transform.position;
                Sample(saved, saved.length * .98f);
                if (Quaternion.Angle(hand.rotation, expectedHand) > .05f ||
                    Quaternion.Angle(carry.transform.rotation, expectedSword) > .05f ||
                    Vector3.Distance(carry.transform.position, expectedSwordPosition) > .001f)
                    throw new InvalidOperationException("保存后的收势资产与生成结果不一致：" + item.Path);
                string sourceId = System.IO.Path.GetFileNameWithoutExtension(item.Path);
                if (!animator.runtimeAnimatorController.animationClips.Any(clip => clip.name == sourceId))
                    throw new InvalidOperationException("当前控制器中没有验收按钮需要覆盖的原片段：" + sourceId);
            }
            foreach (var item in protectedPaths)
                if (AssetDatabase.GetAssetDependencyHash(item.Key) != item.Value)
                    throw new InvalidOperationException("生成期间修改了受保护的原片段、状态图或追踪代码：" + item.Key);
            report.AppendLine($"保存后重新读取并采样 {moves.Length} 份资产，与内存结果一致；控制器引用有效，原片段、状态图和追踪代码依赖哈希未变。");
            report.AppendLine("编辑器采样与资产检查通过；完整连招按钮、移动目标追踪、真实命中和观感由用户 Play 验收。");
            File.WriteAllText(reportPath, report.ToString());
        }
        finally
        {
            animator.fireEvents = events;
            animator.applyRootMotion = rootMotion;
            for (int i = 0; i < transforms.Length; i++)
            {
                transforms[i].SetLocalPositionAndRotation(poses[i].localPosition, poses[i].localRotation);
                transforms[i].localScale = poses[i].localScale;
            }
            foreach (var item in generated)
                if (!AssetDatabase.Contains(item.Clip)) Object.DestroyImmediate(item.Clip);
        }
    }

    /// <summary>比较动画事件的全部调用参数，而不只比较名称和时间。</summary>
    private static (float, string, string, float, int, Object, SendMessageOptions) EventData(AnimationEvent item) =>
        (item.time, item.functionName, item.stringParameter, item.floatParameter, item.intParameter,
            item.objectReferenceParameter, item.messageOptions);

    /// <summary>识别收势需要回到原待机的右臂曲线，手指另由 IsGripDetail 识别。</summary>
    private static bool IsRightArm(string name) => name.StartsWith("Right Shoulder ") || name.StartsWith("Right Arm ") ||
        name.StartsWith("Right Forearm ") || name.StartsWith("Right Hand ");

    /// <summary>识别待机中需要微调的手腕和手指，不改变上臂或前臂姿势。</summary>
    private static bool IsGripDetail(string name) => name.StartsWith("Right Hand ") ||
        GripCurveName(name).StartsWith("RightHand.");

    /// <summary>把 Unity 肌肉名称转换为 Humanoid 手指曲线名，手指曲线使用 RightHand.Index 等路径。</summary>
    private static string GripCurveName(string name)
    {
        foreach (string finger in new[] { "Thumb", "Index", "Middle", "Ring", "Little" })
        {
            string prefix = "Right " + finger + " ";
            if (name.StartsWith(prefix)) return "RightHand." + finger + "." + name.Substring(prefix.Length);
        }
        return name;
    }

    /// <summary>读取认可的原待机作为收势目标，仅减小手腕侧折并让手指围握剑柄。</summary>
    private static float[] ReadAuthoredRestPose(AnimationClip idle, int[] indices, StringBuilder report)
    {
        float time = 0f;
        var muscles = new float[HumanTrait.MuscleCount];
        foreach (int index in indices)
        {
            var binding = EditorCurveBinding.FloatCurve("", typeof(Animator), GripCurveName(HumanTrait.MuscleName[index]));
            muscles[index] = AnimationUtility.GetEditorCurve(idle, binding).Evaluate(time);
            string name = GripCurveName(HumanTrait.MuscleName[index]);
            if (name == "Right Hand In-Out") muscles[index] += .18f;
            if (name == "Right Hand Down-Up") muscles[index] -= .05f;
            if (!name.StartsWith("RightHand.")) continue;
            // 原重定向手指存在较大的张开与中节内折，改为分散到三节的握柄弯曲。
            bool thumb = name.StartsWith("RightHand.Thumb.");
            if (name.EndsWith("Spread")) muscles[index] = thumb ? -.25f : 0f;
            else if (name.EndsWith("1 Stretched")) muscles[index] = thumb ? -.45f : -.35f;
            else if (name.EndsWith("2 Stretched")) muscles[index] = thumb ? -.45f : -.65f;
            else if (name.EndsWith("3 Stretched")) muscles[index] = -.35f;
        }
        report.AppendLine($"采用认可的 {idle.name} 待机姿势及原肩后握剑位置；微调手腕和手指，不另换整条手臂姿势。");
        report.AppendLine($"修改手指曲线：{indices.Count(i => GripCurveName(HumanTrait.MuscleName[i]).StartsWith("RightHand."))} 条。");
        return muscles;
    }

    /// <summary>复制工作剪辑并保留有效挥砍；连招从最终收势起点直接过渡到认可握姿，已验收单刀沿用原生成规则。</summary>
    private static AnimationClip MakeClip(AnimationClip source, string name, float[] muscles, int[] indices, bool idle,
        float recoveryStart = RecoveryStart, float recoveryEnd = RecoveryEnd, float openingSeconds = .20f, bool stableRecovery = false)
    {
        var clip = Object.Instantiate(source);
        clip.name = name;
        // 待机仅偏移手腕与手指，其他身体曲线及呼吸保持原样。
        foreach (int index in indices)
        {
            var binding = EditorCurveBinding.FloatCurve("", typeof(Animator), GripCurveName(HumanTrait.MuscleName[index]));
            var original = AnimationUtility.GetEditorCurve(source, binding);
            if (original == null) throw new InvalidOperationException("缺少肌肉曲线：" + binding.propertyName);
            float target = muscles[index];
            if (idle)
            {
                if (!IsGripDetail(binding.propertyName)) continue;
                float delta = target - original.Evaluate(0f);
                AnimationUtility.SetEditorCurve(clip, binding, new AnimationCurve(original.keys.Select(key =>
                    new Keyframe(key.time, key.value + delta, key.inTangent, key.outTangent)).ToArray()));
                continue;
            }
            // 已验收单刀保留原前摇处理；新增招式 openingSeconds 为零，原起手与有效攻击全部保留。
            float Value(float t) => openingSeconds > 0f && t < openingSeconds
                ? Mathf.LerpUnclamped(target, original.Evaluate(t), Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / openingSeconds)))
                // 连招收势从最后一刀结束姿势直接插值，避免继续叠入原片段快速翻手的收剑轨迹。
                : Mathf.LerpUnclamped(original.Evaluate(stableRecovery ? Mathf.Min(t, recoveryStart) : t), target,
                    Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(recoveryStart, recoveryEnd, t)));
            var keys = original.keys.Where(k => (openingSeconds == 0f || k.time > openingSeconds) && k.time < recoveryStart).ToList();
            var ranges = openingSeconds > 0f ? new[] { (0f, openingSeconds), (recoveryStart, source.length) }
                : new[] { (recoveryStart, source.length) };
            foreach (var range in ranges)
            {
                int steps = Mathf.CeilToInt((range.Item2 - range.Item1) * 60f);
                for (int i = 0; i <= steps; i++)
                {
                    float time = Mathf.Lerp(range.Item1, range.Item2, (float)i / steps);
                    float slope = (Value(time + .0005f) - Value(time - .0005f)) / .001f;
                    float incoming = stableRecovery && time == recoveryStart
                        ? (original.Evaluate(time + .0005f) - original.Evaluate(time - .0005f)) / .001f : slope;
                    keys.Add(new Keyframe(time, Value(time), incoming, slope));
                }
            }
            keys.Sort((a, b) => a.time.CompareTo(b.time));
            AnimationUtility.SetEditorCurve(clip, binding, new AnimationCurve(keys.ToArray()));
        }
        return clip;
    }

    /// <summary>把认可的握剑位置和方向写入同一段收势，避免回到 Ground 后再单独翻剑。</summary>
    private static void SetGripCurves(AnimationClip clip, string path, Vector3 position, Quaternion rotation,
        Quaternion shoulderRotation, Vector3 shift, bool idle,
        float recoveryStart = RecoveryStart, float recoveryEnd = RecoveryEnd, float openingSeconds = .20f)
    {
        float Weight(float time) => idle ? 1f : openingSeconds > 0f && time < openingSeconds
            ? 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(time / openingSeconds))
            : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(recoveryStart, recoveryEnd, time));
        for (int component = 0; component < 7; component++)
        {
            var keys = new System.Collections.Generic.List<Keyframe>();
            float Value(float time)
            {
                float weight = Weight(time);
                Quaternion offset = Quaternion.Slerp(Quaternion.identity, shoulderRotation, weight);
                if (component < 3) return (offset * position + shift * weight)[component];
                Quaternion value = offset * rotation;
                return Quaternion.Dot(value, rotation) < 0f ? -value[component - 3] : value[component - 3];
            }
            int steps = Mathf.CeilToInt(clip.length * 60f);
            for (int i = 0; i <= steps; i++)
            {
                float time = Mathf.Min(clip.length, i / 60f);
                float slope = (Value(time + .0005f) - Value(time - .0005f)) / .001f;
                keys.Add(new Keyframe(time, Value(time), slope, slope));
            }
            string property = component < 3 ? "m_LocalPosition." + "xyz"[component] : "m_LocalRotation." + "xyzw"[component - 3];
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), property),
                new AnimationCurve(keys.ToArray()));
        }
        clip.EnsureQuaternionContinuity();
    }

    /// <summary>手部旋转后反算剑的局部曲线，使剑继续沿上一版的世界轨迹运动；不移动手臂或修改伤害事件。</summary>
    private static void KeepSwordMotion(AnimationClip baseline, AnimationClip changed, Transform sword, string path,
        Action<AnimationClip, float> sample, StringBuilder report)
    {
        var bindings = Enumerable.Range(0, 7).Select(i => EditorCurveBinding.FloatCurve(path, typeof(Transform),
            i < 3 ? "m_LocalPosition." + "xyz"[i] : "m_LocalRotation." + "xyzw"[i - 3])).ToArray();
        var curves = bindings.Select(binding => AnimationUtility.GetEditorCurve(baseline, binding)).ToArray();
        var keys = curves.Select(curve => curve.keys).ToArray();
        Quaternion previous = Quaternion.identity;
        for (int frame = 0; frame < keys[0].Length; frame++)
        {
            float time = keys[0][frame].time;
            sample(baseline, time);
            Vector3 position = sword.position;
            Quaternion rotation = sword.rotation;
            sample(changed, time);
            Vector3 localPosition = sword.parent.InverseTransformPoint(position);
            Quaternion localRotation = Quaternion.Inverse(sword.parent.rotation) * rotation;
            if (Quaternion.Dot(localRotation, frame == 0 ? sword.localRotation : previous) < 0f)
                localRotation = new Quaternion(-localRotation.x, -localRotation.y, -localRotation.z, -localRotation.w);
            previous = localRotation;
            for (int component = 0; component < 7; component++)
                keys[component][frame].value = component < 3 ? localPosition[component] : localRotation[component - 3];
        }
        for (int component = 0; component < 7; component++)
        {
            var curve = new AnimationCurve(keys[component]);
            for (int key = 0; key < curve.length; key++) curve.SmoothTangents(key, 0f);
            AnimationUtility.SetEditorCurve(changed, bindings[component], curve);
        }
        changed.EnsureQuaternionContinuity();

        // 检查关键帧之间的插值，避免只核对首尾却漏掉收势中途把剑带偏。
        float positionError = 0f, rotationError = 0f;
        for (int frame = 0; frame <= Mathf.CeilToInt(changed.length * 60f); frame++)
        {
            float time = Mathf.Min(changed.length, (frame + .5f) / 60f);
            sample(baseline, time);
            Vector3 position = sword.position;
            Quaternion rotation = sword.rotation;
            sample(changed, time);
            positionError = Mathf.Max(positionError, Vector3.Distance(position, sword.position));
            rotationError = Mathf.Max(rotationError, Quaternion.Angle(rotation, sword.rotation));
        }
        report.AppendLine($"{changed.name} 对比本轮修改前的剑轨迹：位置差 {positionError:F6} 米，方向差 {rotationError:F4} 度。");
        if (positionError > .002f || rotationError > .5f)
            throw new InvalidOperationException("只转手的试验改变了剑的运动轨迹。");
    }

    /// <summary>用独立动画图采样当前模型，采样结束后释放动画图。</summary>
    private static void SampleClip(Animator animator, AnimationClip clip, float time)
    {
        var graph = PlayableGraph.Create("单刀收剑采样");
        try
        {
            var playable = AnimationClipPlayable.Create(graph, clip);
            var output = AnimationPlayableOutput.Create(graph, "单刀收剑", animator);
            output.SetSourcePlayable(playable);
            graph.Play();
            playable.SetTime(time);
            graph.Evaluate(0f);
        }
        finally { graph.Destroy(); }
    }

    /// <summary>只生成三种下劈末段和公共落地收势，再补齐空中前置片段的战斗握姿。</summary>
    [MenuItem("Tools/Enemy/生成空中落地收剑验收")]
    public static void BuildAirRecoveries()
    {
        BuildGroundRecoveries(GreatswordRecoveryPreview.AirRecoveries, false, true);
        BuildAttackGrips();
    }

    /// <summary>补写前置片段握姿，按原素材校正已报告招式的刀路；核对身体与事件、逐刀方向、握柄位置及最终收势。</summary>
    [MenuItem("Tools/Enemy/生成连招前段握剑修复")]
    public static void BuildAttackGrips() => BuildAttackGrips(null);

    /// <summary>只生成指定招式或全部招式的握姿副本，复查时避免重跑已经验收的无关动画。</summary>
    private static void BuildAttackGrips(string[] selected, bool reviewOnly = false)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("请停止播放后生成。");
        var model = Object.FindAnyObjectByType<EnemyCombatB4Panel>().Sword.PlayerModel;
        var animator = model.GetComponent<Animator>();
        var carry = model.GetComponentInChildren<GreatswordShoulderCarry>();
        var settings = new SerializedObject(carry);
        Vector3 gripPosition = settings.FindProperty("gripOffset").vector3Value;
        Quaternion gripRotation = settings.FindProperty("gripRotation").quaternionValue;
        var transforms = model.GetComponentsInChildren<Transform>();
        var poses = transforms.Select(t => (t.localPosition, t.localRotation, t.localScale)).ToArray();
        bool events = animator.fireEvents, rootMotion = animator.applyRootMotion;
        string path = AnimationUtility.CalculateTransformPath(carry.transform, model.transform);
        var report = new StringBuilder("前置片段握剑检查：事件关闭，仅编辑器动画求值，不代表实战命中验证。\n");
        var generated = new System.Collections.Generic.List<AnimationClip>();
        try
        {
            animator.fireEvents = false;
            animator.applyRootMotion = false;
            void Restore()
            {
                for (int i = 0; i < transforms.Length; i++)
                {
                    transforms[i].SetLocalPositionAndRotation(poses[i].localPosition, poses[i].localRotation);
                    transforms[i].localScale = poses[i].localScale;
                }
            }
            // 旧生成器首次保存会把 name 改成文件名；补齐标识，让实际播放也能识别最终收势。
            foreach (var move in GreatswordRecoveryPreview.GroundCombos)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(GreatswordRecoveryPreview.Folder + "/" + move.ClipId + ".anim");
                if (clip.name == move.ClipId + "_ShoulderRecovery") continue;
                clip.name = move.ClipId + "_ShoulderRecovery";
                EditorUtility.SetDirty(clip);
                AssetDatabase.SaveAssetIfDirty(clip);
            }
            foreach (string id in GreatswordRecoveryPreview.AttackGripSources.Where(id =>
                !reviewOnly && (selected == null || (selected.Contains(id) && id != "Combo_Attack_01_01"))))
            {
                var source = AssetDatabase.LoadAssetAtPath<AnimationClip>(Source + id + ".anim");
                var clip = Object.Instantiate(source);
                generated.Add(clip);
                clip.name = id + "_AttackGrip";
                // 权重恒定且偏转为零，只写原战斗握姿，不增加手臂动作或收剑。
                SetGripCurves(clip, path, gripPosition, gripRotation, Quaternion.identity, Vector3.zero, true);
                foreach (var binding in AnimationUtility.GetCurveBindings(source))
                    if (!AnimationUtility.GetEditorCurve(source, binding).keys.SequenceEqual(AnimationUtility.GetEditorCurve(clip, binding).keys))
                        throw new InvalidOperationException(id + " 改变了原曲线：" + binding.propertyName);
                if (AnimationUtility.GetCurveBindings(clip).Length != AnimationUtility.GetCurveBindings(source).Length + 7 ||
                    !AnimationUtility.GetAnimationEvents(source).Select(EventData).SequenceEqual(AnimationUtility.GetAnimationEvents(clip).Select(EventData)) ||
                    Mathf.Abs(source.length - clip.length) > .0001f)
                    throw new InvalidOperationException(id + " 修改超出剑的七条局部变换曲线。");
                SaveClip(clip, GreatswordRecoveryPreview.Folder + "/" + clip.name + ".anim");
                var saved = AssetDatabase.LoadAssetAtPath<AnimationClip>(GreatswordRecoveryPreview.Folder + "/" + clip.name + ".anim");
                AssetDatabase.SaveAssetIfDirty(saved);
                float maxAngle = 0f, maxPosition = 0f;
                for (int frame = 0; frame <= Mathf.CeilToInt(source.length * 60f); frame++)
                {
                    float time = Mathf.Min(source.length, frame / 60f);
                    Restore();
                    carry.transform.SetLocalPositionAndRotation(gripPosition, gripRotation);
                    SampleClip(animator, source, time);
                    Quaternion expected = carry.transform.rotation;
                    Vector3 expectedPosition = carry.transform.position;
                    Restore();
                    // 故意从背剑偏角开始，不能像上一轮一样预先替新片段摆正剑。
                    carry.transform.SetLocalPositionAndRotation(gripPosition + Vector3.one * .1f,
                        Quaternion.Euler(45f, 80f, 30f) * gripRotation);
                    SampleClip(animator, saved, time);
                    maxAngle = Mathf.Max(maxAngle, Quaternion.Angle(expected, carry.transform.rotation));
                    maxPosition = Mathf.Max(maxPosition, Vector3.Distance(expectedPosition, carry.transform.position));
                    if (frame == 10 && id == "Tornado_Attack_Loop")
                        GreatswordBossAppearance.CaptureShoulderPreview(model.transform, "Logs/TornadoAttackGrip-loop.png",
                            model.transform.right * 5f + model.transform.forward * 3f);
                }
                if (maxAngle > .05f || maxPosition > .001f || GreatswordRecoveryPreview.WristWeight(saved.name, source.length) != 0f)
                    throw new InvalidOperationException(id + " 未恢复原战斗握姿。");
                report.AppendLine($"{id}：原身体曲线、全部事件及片长一致；保存回读后，从错误背剑偏角采样与原战斗握姿最大差 {maxPosition:F6}m / {maxAngle:F4}°；手腕修正为零。");
            }
            // 对照素材原角色，区分新模型挂剑偏角与素材本来就采用的刀路。
            var reference = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/ThirdParty/GreatSwordAnimations/Prefabs/9CG_Great_Sword.prefab"));
            reference.hideFlags = HideFlags.HideAndDontSave;
            reference.transform.position = Vector3.right * 1000f;
            try
            {
                var referenceAnimator = reference.AddComponent<Animator>();
                referenceAnimator.avatar = AssetDatabase.LoadAllAssetsAtPath(
                    "Assets/ThirdParty/GreatSwordAnimations/Model/9CG_Great_Sword.FBX").OfType<Avatar>().First();
                referenceAnimator.fireEvents = false;
                SampleClip(referenceAnimator, AssetDatabase.LoadAssetAtPath<AnimationClip>(Source + "Tornado_Attack_Loop.anim"), 1f / 6f);
                GreatswordBossAppearance.CaptureShoulderPreview(reference.transform, "Logs/TornadoAttackGrip-source.png",
                    Vector3.right * 5f + Vector3.forward * 3f);
                // E03 的固定挂剑方向不能直接复现原角色的刀路。
                // 对已报告的招式烘焙剑节点旋转；剑网格和伤害盒共用节点，保持方向一致。
                var referenceSword = reference.GetComponentsInChildren<MeshFilter>().First(item => item.name == "Great_Sword");
                var referenceBounds = referenceSword.sharedMesh.bounds;
                int axis = referenceBounds.size.x > referenceBounds.size.y ? 0 : 1;
                if (referenceBounds.size.z > referenceBounds.size[axis]) axis = 2;
                Vector3 tipAxis = Vector3.zero;
                tipAxis[axis] = Mathf.Abs(referenceBounds.max[axis]) > Mathf.Abs(referenceBounds.min[axis]) ? 1f : -1f;
                int normalAxis = Enumerable.Range(0, 3).Where(i => i != axis).OrderBy(i => referenceBounds.size[i]).First();
                Vector3 bladeNormal = Vector3.zero;
                bladeNormal[normalAxis] = 1f;
                Quaternion sourceFrame = Quaternion.LookRotation(tipAxis, bladeNormal);
                Quaternion visibleFrame = Quaternion.LookRotation(Vector3.down, Vector3.forward);
                Quaternion SourceSwordRotation() => model.transform.rotation * Quaternion.Inverse(reference.transform.rotation) *
                    referenceSword.transform.rotation * sourceFrame * Quaternion.Inverse(visibleFrame);
                var referenceTransforms = reference.GetComponentsInChildren<Transform>();
                var referencePoses = referenceTransforms.Select(t => (t.localPosition, t.localRotation)).ToArray();
                var blade = carry.GetComponentInParent<BoxCollider>();
                string bladePath = AnimationUtility.CalculateTransformPath(blade.transform, model.transform);
                var bindings = Enumerable.Range(0, 4).Select(component =>
                    EditorCurveBinding.FloatCurve(bladePath, typeof(Transform), "m_LocalRotation." + "xyzw"[component])).ToArray();
                foreach (var correction in new (string Id, float FadeIn, float FadeOutStart, float FadeOutEnd)[]
                {
                    (Id: "Combo_Attack_01_01", FadeIn: .20f, FadeOutStart: .85f, FadeOutEnd: 1.98f),
                    ("Tornado_Attack_Start", .15f, float.PositiveInfinity, float.PositiveInfinity),
                    ("Tornado_Attack_Loop", 0f, float.PositiveInfinity, float.PositiveInfinity),
                    ("Tornado_Attack_End", 0f, .30f, .60f),
                    ("Tornado_Attack_Air_Start", .12f, float.PositiveInfinity, float.PositiveInfinity),
                    ("Tornado_Attack_Air_Loop", 0f, float.PositiveInfinity, float.PositiveInfinity),
                    ("Tornado_Attack_Air_End", 0f, .35f, 1.10f),
                    ("Dash_Air_Attack", .12f, .38f, .62f),
                    ("Attack_Up_Floor_To_Air", .12f, .50f, .94f),
                    // 第四刀在空中翻剑后才落地。沿原片采到起身，再接回 K25 的肩后待机。
                    ("Combo_Attack_01_All", .12f, 3.52f, 4.06f),
                    ("Combo_Attack_02_All", .12f, 3.08f, 4.12f),
                    ("Combo_Attack_03_All", .12f, 2.33f, 3.40f),
                    ("Combo_Attack_04_All", .12f, 3.93f, 4.72f),
                    ("Combo_Attack_Air_All", .12f, 2.93f, 3.45f)
                }.Where(item => !reviewOnly && (selected == null || selected.Contains(item.Id))))
                {
                    string id = correction.Id;
                    bool groundRecovery = GreatswordRecoveryPreview.GroundCombos.Any(move => move.ClipId == id);
                    bool groundFour = groundRecovery && id.EndsWith("_All");
                    // 这三招需要同时匹配刀尖与剑面；只对齐长轴会留下绕剑身自转的自由度。
                    bool fullOrientation = id == "Combo_Attack_01_01" || id == "Combo_Attack_01_All" ||
                        id == "Combo_Attack_04_All" || id == "Attack_Up_Floor_To_Air";
                    string clipPath = GreatswordRecoveryPreview.Folder + "/" +
                        (id == "Combo_Attack_01_01" ? "SingleAttack" : id + (groundRecovery ? "" : "_AttackGrip")) + ".anim";
                    var saved = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
                    var corrected = Object.Instantiate(saved);
                    corrected.name = id == "Combo_Attack_01_01" ? "SingleAttack_ShoulderRecovery" :
                        id + (groundRecovery ? "_ShoulderRecovery" : "_AttackGrip");
                    generated.Add(corrected);
                    // 重复生成时先移除上一轮挂剑修正，不能在已经校正的角度上再叠加。
                    foreach (var binding in bindings) AnimationUtility.SetEditorCurve(corrected, binding, null);
                    var baseline = Object.Instantiate(corrected);
                    generated.Add(baseline);
                    var source = AssetDatabase.LoadAssetAtPath<AnimationClip>(Source + id + ".anim");
                    // 收势用两个完整朝向插值，避免逐帧求最短转向在接近反向时突然换轴。
                    Quaternion recoveryFrom = Quaternion.identity, recoveryTo = Quaternion.identity;
                    if (groundFour)
                    {
                        for (int i = 0; i < referenceTransforms.Length; i++)
                            referenceTransforms[i].SetLocalPositionAndRotation(referencePoses[i].localPosition, referencePoses[i].localRotation);
                        SampleClip(referenceAnimator, source, correction.FadeOutStart);
                        Vector3 direction = model.transform.TransformDirection(reference.transform.InverseTransformDirection(
                            referenceSword.transform.TransformDirection(tipAxis)));
                        Restore();
                        SampleClip(animator, baseline, correction.FadeOutStart);
                        recoveryFrom = Quaternion.Inverse(model.transform.rotation) * (fullOrientation
                            ? SourceSwordRotation()
                            : Quaternion.FromToRotation(-carry.transform.up, direction) * carry.transform.rotation);
                        Restore();
                        SampleClip(animator, baseline, correction.FadeOutEnd);
                        recoveryTo = Quaternion.Inverse(model.transform.rotation) * carry.transform.rotation;
                    }
                    var keys = bindings.Select(_ => new System.Collections.Generic.List<Keyframe>()).ToArray();
                    // 连招中途翻刀更快，用 120 Hz 烘焙，后面再检查关键帧之间的插值。
                    int steps = Mathf.CeilToInt(source.length * 120f);
                    Quaternion previous = Quaternion.identity;
                    float maxAngle = 0f, maxOrientationError = 0f;
                    for (int frame = 0; frame <= steps; frame++)
                    {
                        float time = Mathf.Min(source.length, frame / 120f);
                        for (int i = 0; i < referenceTransforms.Length; i++)
                            referenceTransforms[i].SetLocalPositionAndRotation(referencePoses[i].localPosition, referencePoses[i].localRotation);
                        // 地面四连斩关窗后，从最后刀路平滑收回；不继续带入原素材收剑时的快速翻刀。
                        SampleClip(referenceAnimator, source, groundFour ? Mathf.Min(time, correction.FadeOutStart) : time);
                        Vector3 direction = model.transform.TransformDirection(reference.transform.InverseTransformDirection(
                            referenceSword.transform.TransformDirection(tipAxis)));
                        Restore();
                        SampleClip(animator, corrected, time);
                        // 沿原素材恢复刀路；出刀前进入完整校正，关窗后才退出，接回原空中等待或收势。
                        float weight = correction.FadeIn > 0f ? Mathf.SmoothStep(0f, 1f, time / correction.FadeIn) : 1f;
                        if (!float.IsPositiveInfinity(correction.FadeOutStart))
                            weight *= 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(correction.FadeOutStart, correction.FadeOutEnd, time));
                        Quaternion turn = Quaternion.FromToRotation(-carry.transform.up, direction);
                        Quaternion world = fullOrientation
                            ? Quaternion.Slerp(carry.transform.rotation, SourceSwordRotation(), weight) * Quaternion.Inverse(carry.transform.localRotation)
                            : Quaternion.Slerp(Quaternion.identity, turn, weight) * blade.transform.rotation;
                        if (id == "Combo_Attack_02_All" && time > .78f && time < 1.62f)
                        {
                            // 第二刀剑尖已经对准原片，再补绕剑身的转角，并在相邻两刀之间平滑接回。
                            float roll = SmoothRange(.78f, .87f, time) * (1f - SmoothRange(1.52f, 1.62f, time));
                            Quaternion original = SourceSwordRotation() * Quaternion.Inverse(carry.transform.localRotation);
                            world = Quaternion.Slerp(world, original, roll);
                        }
                        if (groundFour && time >= correction.FadeOutStart && time < correction.FadeOutEnd)
                        {
                            float recovery = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(correction.FadeOutStart, correction.FadeOutEnd, time));
                            Quaternion visibleWorld = model.transform.rotation * Quaternion.Slerp(recoveryFrom, recoveryTo, recovery);
                            world = visibleWorld * Quaternion.Inverse(carry.transform.localRotation);
                        }
                        Quaternion local = Quaternion.Inverse(blade.transform.parent.rotation) * world;
                        if (frame > 0 && Quaternion.Dot(previous, local) < 0f)
                            local = new Quaternion(-local.x, -local.y, -local.z, -local.w);
                        previous = local;
                        for (int component = 0; component < 4; component++) keys[component].Add(new Keyframe(time, local[component]));
                    }
                    for (int component = 0; component < 4; component++)
                    {
                        var curve = new AnimationCurve(keys[component].ToArray());
                        for (int key = 0; key < curve.length; key++) curve.SmoothTangents(key, 0f);
                        AnimationUtility.SetEditorCurve(corrected, bindings[component], curve);
                    }
                    corrected.EnsureQuaternionContinuity();
                    if (!AnimationUtility.GetAnimationEvents(saved).Select(EventData).SequenceEqual(AnimationUtility.GetAnimationEvents(corrected).Select(EventData)) ||
                        Mathf.Abs(saved.length - corrected.length) > .0001f)
                        throw new InvalidOperationException(id + " 改变了事件或长度。");
                    foreach (var binding in AnimationUtility.GetCurveBindings(saved).Where(item => item.path != bladePath))
                        if (!AnimationUtility.GetEditorCurve(saved, binding).keys.SequenceEqual(AnimationUtility.GetEditorCurve(corrected, binding).keys))
                            throw new InvalidOperationException(id + " 改变了剑节点以外的原曲线。");
                    SaveClip(corrected, clipPath);
                    AssetDatabase.SaveAssetIfDirty(saved);
                    // 在所有有效伤害帧核对校正后的刀尖方向，不能只看单张截图。
                    var eventsToCheck = AnimationUtility.GetAnimationEvents(source);
                    float open = eventsToCheck.Where(item => item.functionName == "OpenGreatswordWindow").Select(item => item.time).DefaultIfEmpty(source.length).Min();
                    float close = eventsToCheck.Where(item => item.functionName == "WeaponDisable").Select(item => item.time).DefaultIfEmpty(source.length).Max();
                    for (float time = open; time <= close; time += 1f / 240f)
                    {
                        for (int i = 0; i < referenceTransforms.Length; i++)
                            referenceTransforms[i].SetLocalPositionAndRotation(referencePoses[i].localPosition, referencePoses[i].localRotation);
                        SampleClip(referenceAnimator, source, time);
                        Vector3 direction = model.transform.TransformDirection(reference.transform.InverseTransformDirection(
                            referenceSword.transform.TransformDirection(tipAxis)));
                        Restore();
                        SampleClip(animator, saved, time);
                        maxAngle = Mathf.Max(maxAngle, Vector3.Angle(-carry.transform.up, direction));
                        if (fullOrientation)
                            maxOrientationError = Mathf.Max(maxOrientationError, Quaternion.Angle(carry.transform.rotation, SourceSwordRotation()));
                    }
                    if (fullOrientation && maxOrientationError > 2f)
                        throw new InvalidOperationException(id + " 剑面朝向与原素材不符：" + maxOrientationError);
                    if (fullOrientation)
                    {
                        // 除伤害窗口外，也检查整招的翻刀和退出，不能只在截帧时方向正确。
                        Quaternion lastActual = Quaternion.identity, lastSource = Quaternion.identity;
                        float maximumStep = 0f, maximumAt = 0f, originalAtMaximum = 0f, swingAtMaximum = 0f;
                        for (int frame = 0; frame <= steps; frame++)
                        {
                            float time = Mathf.Min(source.length * .98f, frame / 120f);
                            for (int i = 0; i < referenceTransforms.Length; i++)
                                referenceTransforms[i].SetLocalPositionAndRotation(referencePoses[i].localPosition, referencePoses[i].localRotation);
                            SampleClip(referenceAnimator, source, time);
                            Quaternion expected = SourceSwordRotation();
                            Restore();
                            SampleClip(animator, saved, time);
                            if (frame > 0)
                            {
                                float step = Quaternion.Angle(lastActual, carry.transform.rotation);
                                float originalStep = Quaternion.Angle(lastSource, expected);
                                if (step > maximumStep)
                                {
                                    maximumStep = step;
                                    maximumAt = time;
                                    originalAtMaximum = originalStep;
                                    swingAtMaximum = Vector3.Angle(lastActual * Vector3.down, -carry.transform.up);
                                }
                                if (step > Mathf.Max(20f, originalStep + 5f))
                                    throw new InvalidOperationException($"{id} 在 {time:F3}s 额外翻转：{step:F3}°，原素材 {originalStep:F3}°。");
                            }
                            lastActual = carry.transform.rotation;
                            lastSource = expected;
                        }
                        report.AppendLine($"{id}：刀尖与剑面完整朝向最大差 {maxOrientationError:F3}°；整招 120 Hz 最大相邻转角 {maximumStep:F3}°（{maximumAt:F3}s，原素材 {originalAtMaximum:F3}°，剑尖摆动 {swingAtMaximum:F3}°），无超过原素材速度的额外突转。");
                    }
                    if (maxAngle > 2f) throw new InvalidOperationException(id + " 有效阶段方向与素材不符：" + maxAngle);
                    if (id.StartsWith("Combo_Attack_") && id.EndsWith("_All"))
                    {
                        var opens = eventsToCheck.Where(item => item.functionName == "OpenGreatswordWindow").Select(item => item.time).ToArray();
                        var closes = eventsToCheck.Where(item => item.functionName == "WeaponDisable").Select(item => item.time).ToArray();
                        if (opens.Length != 4 || closes.Length != 4)
                            throw new InvalidOperationException(id + " 不再包含四个完整伤害窗口。");
                        for (int strike = 0; strike < opens.Length; strike++)
                        {
                            float beforeError = 0f, afterError = 0f, gripError = 0f;
                            var bounds = carry.GetComponent<MeshFilter>().sharedMesh.bounds;
                            Vector3 grip = new Vector3(bounds.center.x, Mathf.Lerp(bounds.min.y, bounds.max.y, .895f), bounds.center.z);
                            for (int frame = 0; frame <= Mathf.CeilToInt((closes[strike] - opens[strike]) * 240f); frame++)
                            {
                                float time = Mathf.Min(closes[strike], opens[strike] + frame / 240f);
                                for (int i = 0; i < referenceTransforms.Length; i++)
                                    referenceTransforms[i].SetLocalPositionAndRotation(referencePoses[i].localPosition, referencePoses[i].localRotation);
                                SampleClip(referenceAnimator, source, time);
                                Vector3 direction = model.transform.TransformDirection(reference.transform.InverseTransformDirection(
                                    referenceSword.transform.TransformDirection(tipAxis)));
                                Restore();
                                SampleClip(animator, baseline, time);
                                beforeError = Mathf.Max(beforeError, Vector3.Angle(-carry.transform.up, direction));
                                Vector3 originalGrip = carry.transform.TransformPoint(grip);
                                Restore();
                                SampleClip(animator, saved, time);
                                gripError = Mathf.Max(gripError, Vector3.Distance(originalGrip, carry.transform.TransformPoint(grip)));
                                afterError = Mathf.Max(afterError, Vector3.Angle(-carry.transform.up, direction));
                            }
                            report.AppendLine($"{id} 第 {strike + 1} 刀 [{opens[strike]:F3}–{closes[strike]:F3}s]：修正前方向差 {beforeError:F3}°，修正后 {afterError:F3}°；握柄位置变化 {gripError:F6} 米。");
                            if (afterError > 2f || gripError > .001f) throw new InvalidOperationException(id + " 第 " + (strike + 1) + " 刀方向或握柄偏差超限。");
                            float captureTime = (opens[strike] + closes[strike]) * .5f;
                            Restore();
                            SampleClip(animator, saved, captureTime);
                            GreatswordBossAppearance.CaptureShoulderPreview(model.transform,
                                $"Logs/ComboGrip-{id}-{strike + 1}.png", model.transform.right * 5f - model.transform.forward * 3f);
                        }
                    }
                    if (id.StartsWith("Tornado_Attack_Air") || id == "Dash_Air_Attack" || id == "Attack_Up_Floor_To_Air")
                    {
                        float captureTime = (open + close) * .5f;
                        Restore();
                        SampleClip(animator, saved, captureTime);
                        GreatswordBossAppearance.CaptureShoulderPreview(model.transform, "Logs/AirGrip-" + id + "-corrected.png",
                            model.transform.right * 5f - model.transform.forward * 3f);
                        for (int i = 0; i < referenceTransforms.Length; i++)
                            referenceTransforms[i].SetLocalPositionAndRotation(referencePoses[i].localPosition, referencePoses[i].localRotation);
                        SampleClip(referenceAnimator, source, captureTime);
                        GreatswordBossAppearance.CaptureShoulderPreview(reference.transform, "Logs/AirGrip-" + id + "-source.png",
                            Vector3.right * 5f - Vector3.forward * 3f);
                    }
                    report.AppendLine($"{id}：有效攻击阶段剑方向与原素材最大差 {maxAngle:F3}°；只新增剑节点旋转，伤害盒随剑转向，事件、身体曲线和长度不变。");
                    if (groundRecovery)
                    {
                        float maximumStep = 0f, maximumStepAt = 0f;
                        Quaternion last = Quaternion.identity;
                        var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
                        var finger = animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
                        float recoveryStart = id == "Combo_Attack_01_All" ? correction.FadeOutStart : close;
                        for (int frame = 0; frame <= 86; frame++)
                        {
                            float time = Mathf.Lerp(recoveryStart, saved.length * .98f, frame / 86f);
                            Restore();
                            SampleClip(animator, saved, time);
                            GreatswordRecoveryPreview.TurnWrist(hand, finger, carry.transform,
                                GreatswordRecoveryPreview.WristWeight(saved.name, time));
                            if (frame > 0)
                            {
                                float step = Quaternion.Angle(last, carry.transform.rotation);
                                if (step > maximumStep) { maximumStep = step; maximumStepAt = time; }
                            }
                            last = carry.transform.rotation;
                            if (frame == 10 || frame == 86)
                                GreatswordBossAppearance.CaptureShoulderPreview(model.transform,
                                    "Logs/RecoveryGrip-" + id + "-" + (frame == 10 ? "return" : "end") + ".png",
                                    model.transform.right * 5f - model.transform.forward * 3f);
                        }
                        if (maximumStep > 25f) throw new InvalidOperationException(id + " 结束收势存在方向跳变：" + maximumStep + " at " + maximumStepAt);
                        report.AppendLine($"终结段关窗至收势末端：最大相邻方向步进 {maximumStep:F3}°，已包含手腕修正。");
                    }
                    if (id == "Tornado_Attack_Loop")
                    {
                        Restore();
                        SampleClip(animator, saved, 1f / 6f);
                        GreatswordBossAppearance.CaptureShoulderPreview(model.transform, "Logs/TornadoAttackGrip-corrected.png",
                            model.transform.right * 5f + model.transform.forward * 3f);
                    }
                }

                void SampleOriginal(float time, AnimationClip source)
                {
                    for (int i = 0; i < referenceTransforms.Length; i++)
                        referenceTransforms[i].SetLocalPositionAndRotation(referencePoses[i].localPosition, referencePoses[i].localRotation);
                    SampleClip(referenceAnimator, source, time);
                }
                if (!reviewOnly && (selected == null || selected.Length == 0))
                    BakeReportedStrikes(animator, blade.transform, carry.transform, bindings, Restore,
                        SampleOriginal, SourceSwordRotation, gripPosition, gripRotation, selected != null, report);
                if (!reviewOnly && (selected == null || selected.Length == 0 || selected.Any(id => id.StartsWith("Attack_Air_to_Floor_"))))
                    BakeDiveSwordPaths(animator, blade.transform, carry.transform, Restore, SampleOriginal,
                        SourceSwordRotation, gripPosition, gripRotation, selected);
                if (reviewOnly || selected == null || selected.Length == 0)
                {
                    var rawHand = referenceAnimator.GetBoneTransform(HumanBodyBones.RightHand);
                    Vector3 rawGrip = referenceBounds.center;
                    rawGrip[axis] = Mathf.Lerp(referenceBounds.min[axis], referenceBounds.max[axis], tipAxis[axis] > 0 ? .105f : .895f);
                    Vector3 SourceGripOffset() => reference.transform.InverseTransformVector(
                        referenceSword.transform.TransformPoint(rawGrip) - rawHand.position);
                    BakeReviewedSwordDirections(animator, blade.transform, carry.transform, bindings, Restore,
                        SampleOriginal, SourceSwordRotation, SourceGripOffset,
                        animator.humanScale / referenceAnimator.humanScale, gripPosition, gripRotation, selected);
                }
            }
            finally { Object.DestroyImmediate(reference); }
            File.WriteAllText("Logs/GreatswordAttackGripCheck.txt", report.ToString());
        }
        finally
        {
            animator.fireEvents = events;
            animator.applyRootMotion = rootMotion;
            for (int i = 0; i < transforms.Length; i++)
            {
                transforms[i].SetLocalPositionAndRotation(poses[i].localPosition, poses[i].localRotation);
                transforms[i].localScale = poses[i].localScale;
            }
            foreach (var clip in generated)
                if (!AssetDatabase.Contains(clip)) Object.DestroyImmediate(clip);
        }
    }

    /// <summary>只重做剑向复查涉及的武器曲线，供当前 B5 场景重新生成。</summary>
    [MenuItem("Tools/Enemy/生成 B5 剑向复查修正")]
    public static void BuildReviewedSwordDirections() => BuildAttackGrips(Array.Empty<string>(), reviewOnly: true);

    /// <summary>从素材角色采样剑轴和剑面，保留 B5 握点和事件，并让异常的起手和收势平缓接入。</summary>
    private static void BakeReviewedSwordDirections(Animator animator, Transform blade, Transform visible,
        EditorCurveBinding[] rotations, Action restore, Action<float, AnimationClip> sampleOriginal,
        Func<Quaternion> sourceSword, Func<Vector3> sourceGripOffset, float gripScale,
        Vector3 gripPosition, Quaternion gripRotation, string[] selected)
    {
        const string vendor = "Assets/ThirdParty/GreatSwordAnimations/Animation/Humanoid/02_Attack";
        string preview = GreatswordRecoveryPreview.Folder + "/";
        var sources = AssetDatabase.FindAssets("t:AnimationClip", new[] { vendor })
            .Select(guid => AssetDatabase.LoadAssetAtPath<AnimationClip>(AssetDatabase.GUIDToAssetPath(guid)))
            .ToDictionary(clip => clip.name);
        var positions = "xyz".Select(axis =>
            EditorCurveBinding.FloatCurve(rotations[0].path, typeof(Transform), "m_LocalPosition." + axis)).ToArray();
        var bindings = rotations.Concat(positions).ToArray();
        var bounds = visible.GetComponent<MeshFilter>().sharedMesh.bounds;
        var grip = new Vector3(bounds.center.x, Mathf.Lerp(bounds.min.y, bounds.max.y, .895f), bounds.center.z);
        var tip = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        var plans = new (string Id, string Clip, float Begin, float In, float Out, float End, string Entry)[]
        {
            // 只重采两段连斩专用的第一刀，拔剑从肩后接入，挥击按素材读取剑轴和剑面。
            ("Combo_Attack_01_01", preview + "Combo_Attack_01_01_AttackGrip", 0f, .19f, .50f, .67f, "Idle"),
            ("Combo_Attack_01_02", preview + "Combo_Attack_01_02", 0f, .04f, .76f, 1.42f, null),
            ("Run_Attack_01", preview + "Run_Attack_01", 0f, .20f, .84f, 1.52f, "Idle"),
            ("Attack_Up", preview + "Attack_Up", .06f, .06f, .30f, .30f, null),
            ("Attack_Up_Air_To_Air", preview + "Attack_Up_Air_To_Air_AttackGrip", .07f, .07f, .28f, .28f, null),
            ("Combo_Attack_Air_All", preview + "Combo_Attack_Air_All_AttackGrip", 0f, .18f, .20f, .22f, "Jump_Combat_Loop_0_AttackGrip"),
            ("Attack_Air_to_Floor_03_Start", preview + "Attack_Air_to_Floor_03_Start_AttackGrip", 0f, .10f, .12f, .14f, null),
            ("Attack_Air_to_Floor_03_Start", Source + "Attack_Air_to_Floor_03_Start", 0f, .10f, .12f, .14f, null),
            ("Execution_01", Source + "Execution_01", 0f, .18f, 2.28f, 2.60f, "Idle"),
            ("Execution_02", Source + "Execution_02", 0f, .18f, 2.39f, 2.68f, "Idle"),
            ("Execution_03", Source + "Execution_03", 0f, .16f, 2.24f, 2.50f, "Idle"),
        };
        foreach (var plan in plans)
        {
            if (selected is { Length: > 0 } && !selected.Contains(plan.Id)) continue;
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(plan.Clip + ".anim");
            var original = sources[plan.Id];
            bool pairedDrop = plan.Id == "Execution_02";
            var input = pairedDrop ? Object.Instantiate(clip) : clip;
            if (pairedDrop)
            {
                // 每次都从未离手的握点开始取样，避免重新生成时再次叠加上一轮的离手位移。
                foreach (var binding in bindings) AnimationUtility.SetEditorCurve(input, binding, null);
            }
            if (plan.Id.StartsWith("Execution_"))
            {
                string visiblePath = AnimationUtility.CalculateTransformPath(visible, animator.transform);
                SetGripCurves(input, visiblePath, gripPosition, gripRotation, Quaternion.identity, Vector3.zero, true);
                if (pairedDrop)
                    SetGripCurves(clip, visiblePath, gripPosition, gripRotation, Quaternion.identity, Vector3.zero, true);
            }
            // 先记录修正区间两端，在区间外继续使用原有挂剑与收势。
            float begin = plan.Begin;
            float end = Mathf.Min(plan.End, clip.length);
            void SampleBoss(AnimationClip animation, float time)
            {
                restore();
                visible.SetLocalPositionAndRotation(gripPosition, gripRotation);
                SampleClip(animator, animation, time);
            }

            SampleBoss(input, end);
            Quaternion exit = visible.rotation;
            if (plan.Entry != null)
                SampleBoss(AssetDatabase.LoadAssetAtPath<AnimationClip>(preview + plan.Entry + ".anim"),
                    plan.Entry == "Idle" ? .25f : .12f);
            else
                SampleBoss(input, begin);
            Quaternion entry = visible.rotation;
            if (plan.Id is "Combo_Attack_01_02" or "Attack_Air_to_Floor_03_Start")
            {
                // 第二刀接第一刀的挥过姿势。下劈三用原片自己的起手，避免旧挂点从另一侧追转。
                sampleOriginal(0f, original);
                entry = sourceSword();
            }
            sampleOriginal(0f, original);
            Vector3 heldOffset = sourceGripOffset();

            const float sweepFrom = 14f / 120f;
            const float sweepTo = 26f / 120f;
            bool groundUppercut = plan.Id == "Attack_Up";
            Quaternion sweepStart = Quaternion.identity, sweepEnd = Quaternion.identity, shoulder = Quaternion.identity;
            if (groundUppercut)
            {
                // 压低时先取两端的贴地剑姿。中间直接转过去，避免逐帧投影把原本向下的变化变成横摆。
                Quaternion ReadGroundPose(float time)
                {
                    SampleBoss(input, time);
                    Vector3 hilt = visible.TransformPoint(grip);
                    return LimitSwordPitch(visible.rotation, Vector3.Distance(hilt, visible.TransformPoint(tip)),
                        animator.transform.position.y + .055f - hilt.y);
                }
                sweepStart = ReadGroundPose(sweepFrom);
                sweepEnd = ReadGroundPose(sweepTo);
                SampleBoss(AssetDatabase.LoadAssetAtPath<AnimationClip>(preview + "Idle.anim"), .03f);
                shoulder = visible.rotation;
            }

            var curves = bindings.Select(_ => new AnimationCurve()).ToArray();
            Quaternion previous = Quaternion.identity;
            int steps = Mathf.CeilToInt(clip.length * 120f);
            for (int frame = 0; frame <= steps; frame++)
            {
                float time = Mathf.Min(frame / 120f, clip.length);
                SampleBoss(input, time);
                bool uppercutRecovery = groundUppercut && time >= 1.16f;
                if ((time >= begin && time <= end) || uppercutRecovery)
                {
                    Vector3 anchor = visible.TransformPoint(grip);
                    sampleOriginal(Mathf.Clamp(time, 0f, original.length - .00001f), original);
                    Quaternion target = sourceSword();
                    Quaternion rotation = Quaternion.Slerp(entry, target, SmoothRange(begin, plan.In, time));
                    if (plan.Out < end)
                        rotation = Quaternion.Slerp(rotation, exit, SmoothRange(plan.Out, end, time));
                    bool uppercut = plan.Id is "Attack_Up" or "Attack_Up_Air_To_Air";
                    if (uppercut) rotation = visible.rotation;
                    if (groundUppercut && time >= sweepFrom && time <= sweepTo)
                    {
                        float progress = Mathf.InverseLerp(sweepFrom, sweepTo, time);
                        float blend = Mathf.Lerp(progress, Mathf.SmoothStep(0f, 1f, progress), .4f);
                        rotation = Quaternion.Slerp(sweepStart, sweepEnd, blend);
                    }
                    if (uppercutRecovery)
                    {
                        // 在片段结束前把剑面和剑尖一起转到待机角度，进入 Ground 时不再补转一次。
                        rotation = Quaternion.Slerp(rotation, shoulder, SmoothRange(1.16f, 1.58f, time));
                    }

                    if ((uppercut && !uppercutRecovery) || plan.Id == "Run_Attack_01" && time <= .69f)
                    {
                        // K25 剑更长。保持原片的水平转向，当剑尖要穿地时只抬到地面边缘。
                        float length = Vector3.Distance(anchor, visible.TransformPoint(tip));
                        // 空中上挑从原有的低空待机起招，此处用相对于模型根部的地面高度。
                        float floor = animator.transform.position.y + (plan.Id == "Attack_Up_Air_To_Air"
                            ? -.78f - .40f * SmoothRange(.151f, .202f, time) : .055f);
                        rotation = LimitSwordPitch(rotation, length, floor - anchor.y);
                    }
                    if (pairedDrop)
                    {
                        // 素材的剑有独立位移。用素材剑柄相对手掌的位移，让剑离手、停留和回来。
                        Vector3 offset = sourceGripOffset() - heldOffset;
                        float release = SmoothRange(.10f, .22f, offset.magnitude) *
                            (1f - SmoothRange(plan.Out, end, time));
                        anchor += animator.transform.TransformVector(offset * (release * gripScale));
                    }
                    blade.rotation = rotation * Quaternion.Inverse(visible.localRotation);
                    blade.position += anchor - visible.TransformPoint(grip);
                    if (pairedDrop)
                        blade.position += Vector3.up * Mathf.Max(0f,
                            animator.transform.position.y + .035f - Mathf.Min(visible.TransformPoint(tip).y, anchor.y));
                }
                Quaternion local = blade.localRotation;
                if (frame > 0 && Quaternion.Dot(previous, local) < 0f)
                    local = new Quaternion(-local.x, -local.y, -local.z, -local.w);
                previous = local;
                for (int axis = 0; axis < 4; axis++) curves[axis].AddKey(time, local[axis]);
                for (int axis = 0; axis < 3; axis++) curves[axis + 4].AddKey(time, blade.localPosition[axis]);
            }
            foreach (var curve in curves)
                for (int key = 0; key < curve.length; key++)
                {
                    AnimationUtility.SetKeyLeftTangentMode(curve, key, AnimationUtility.TangentMode.Linear);
                    AnimationUtility.SetKeyRightTangentMode(curve, key, AnimationUtility.TangentMode.Linear);
                }
            AnimationUtility.SetEditorCurves(clip, bindings, curves);
            EditorUtility.SetDirty(clip);
            AssetDatabase.SaveAssetIfDirty(clip);
            if (pairedDrop) Object.DestroyImmediate(input);
        }
    }

    /// <summary>剑尖低于允许高度时保留水平方向，仅把剑沿俯仰方向抬到指定高度。</summary>
    private static Quaternion LimitSwordPitch(Quaternion rotation, float length, float tipHeightFromGrip)
    {
        Vector3 axis = rotation * Vector3.down;
        float lowestPitch = Mathf.Clamp(tipHeightFromGrip / length, -.999f, .999f);
        if (axis.y >= lowestPitch) return rotation;

        Vector3 level = Vector3.ProjectOnPlane(axis, Vector3.up).normalized;
        Vector3 raised = level * Mathf.Sqrt(1f - lowestPitch * lowestPitch) + Vector3.up * lowestPitch;
        return Quaternion.FromToRotation(axis, raised) * rotation;
    }

    /// <summary>在隐藏的临时模型上让真实 Animator 混合末段与待机，验证片段权重和实际修正；不操作用户场景。</summary>
    private static void CheckAnimatorExit(GameObject sourceModel, StringBuilder report, string clipId = "Tornado_Attack_End")
    {
        bool launch = clipId == "Attack_Up_Floor_To_Air_AttackGrip";
        float blendSeconds = launch ? .12f : .035f;
        var host = new GameObject("动作退出检查") { hideFlags = HideFlags.HideAndDontSave };
        host.SetActive(false);
        var controller = new UnityEditor.Animations.AnimatorController { hideFlags = HideFlags.HideAndDontSave };
        var machine = new UnityEditor.Animations.AnimatorStateMachine { name = "Base Layer", hideFlags = HideFlags.HideAndDontSave };
        controller.layers = new[] { new UnityEditor.Animations.AnimatorControllerLayer { name = "Base Layer", stateMachine = machine, defaultWeight = 1f } };
        var endState = machine.AddState("End");
        var idleState = machine.AddState("Idle");
        endState.motion = AssetDatabase.LoadAssetAtPath<AnimationClip>(GreatswordRecoveryPreview.Folder + "/" + clipId + ".anim");
        idleState.motion = AssetDatabase.LoadAssetAtPath<AnimationClip>(GreatswordRecoveryPreview.Folder + (launch ? "/Jump_Combat_Loop_0_AttackGrip.anim" : "/Idle.anim"));
        machine.defaultState = endState;
        try
        {
            var model = Object.Instantiate(sourceModel, host.transform);
            foreach (var component in model.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(component);
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
            foreach (var collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            var animator = model.GetComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.fireEvents = false;
            animator.applyRootMotion = false;
            animator.updateMode = AnimatorUpdateMode.Normal;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            host.SetActive(true);
            animator.Rebind();
            animator.Update(0f);
            if (!animator.HasState(0, Animator.StringToHash("Base Layer.End")) || !animator.HasState(0, Animator.StringToHash("Base Layer.Idle")))
                throw new InvalidOperationException("临时 Animator 状态路径无效。");
            animator.Play("Base Layer.End", 0, .98f);
            animator.Update(0f);
            var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            animator.CrossFadeInFixedTime("Base Layer.Idle", blendSeconds, 0, 0f);
            float maximumShift = 0f, oldMaximumShift = 0f;
            report.AppendLine("Animator 退出片段：" + clipId);
            Vector3? initial = null, rawInitial = null;
            for (int frame = 0; frame <= 12; frame++)
            {
                animator.Update(frame == 0 ? 0f : blendSeconds / 10f);
                var clips = animator.GetCurrentAnimatorClipInfo(0);
                float total = clips.Sum(clip => clip.weight);
                float correction = GreatswordRecoveryPreview.BlendedWeight(animator, GreatswordRecoveryPreview.ExitWeight);
                Vector3 raw = model.transform.InverseTransformPoint(hips.position);
                Vector3 corrected = raw + GreatswordRecoveryPreview.BlendedExitOffset(animator);
                initial ??= corrected;
                rawInitial ??= raw;
                maximumShift = Mathf.Max(maximumShift, launch ? Mathf.Abs(corrected.y - initial.Value.y)
                    : Vector3.ProjectOnPlane(corrected - initial.Value, Vector3.up).magnitude);
                Vector3 oldPosition = model.transform.InverseTransformPoint(hips.position) + GreatswordRecoveryPreview.ExitOffset(clipId + "_ShoulderRecovery") * correction * total;
                oldMaximumShift = Mathf.Max(oldMaximumShift, launch ? Mathf.Abs(raw.y - rawInitial.Value.y)
                    : Vector3.ProjectOnPlane(oldPosition - initial.Value, Vector3.up).magnitude);
                report.AppendLine($"Animator frame={frame} currentClipWeight={total:F4} correction={correction:F4} hips={corrected:F5} state={animator.GetCurrentAnimatorStateInfo(0).fullPathHash} time={animator.GetCurrentAnimatorStateInfo(0).normalizedTime} transitioning={animator.IsInTransition(0)} clips={string.Join(",", clips.Select(item => item.clip.name))}");
            }
            report.AppendLine(launch
                ? $"真实 Animator 挑斩接等待的竖直变动：修复前 {oldMaximumShift:F6}，修复后 {maximumShift:F6} 模型单位；不包含刚体物理。"
                : $"真实 Animator 退出混合的最大水平偏移 {maximumShift:F6} 模型单位；重复权重旧算法 {oldMaximumShift:F6}；不包含刚体物理与玩家命中。");
            File.WriteAllText(launch ? "Logs/GreatswordLaunchTransition.txt" : "Logs/GreatswordTornadoAnimator.txt", report.ToString());
            if (maximumShift > (launch ? .02f : .003f))
                throw new InvalidOperationException("真实 Animator 退出混合仍有明显位置跳变：" + maximumShift);
        }
        finally
        {
            Object.DestroyImmediate(host);
            Object.DestroyImmediate(endState);
            Object.DestroyImmediate(idleState);
            Object.DestroyImmediate(machine);
            Object.DestroyImmediate(controller);
        }
    }

    /// <summary>只读采样旋风斩终结段与待机的根位置、骨盆和双脚，区分片段位移与退出姿势差。</summary>
    [MenuItem("Tools/Enemy/检查旋风斩退出位移")]
    public static void CheckTornadoExit()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var model = Object.FindAnyObjectByType<EnemyCombatB4Panel>().Sword.PlayerModel;
        var animator = model.GetComponent<Animator>();
        var transforms = model.GetComponentsInChildren<Transform>();
        var poses = transforms.Select(t => (t.localPosition, t.localRotation, t.localScale)).ToArray();
        bool events = animator.fireEvents, motion = animator.applyRootMotion;
        var report = new StringBuilder("编辑器静态采样：model=模型局部位置，hips/feet=相对模型的位置；不是刚体实测。\n");
        Vector3[] settled = null;
        var bones = new[] { HumanBodyBones.Hips, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot };
        try
        {
            animator.fireEvents = false;
            animator.applyRootMotion = false;
            foreach (string path in new[] { Source + "Tornado_Attack_End.anim",
                GreatswordRecoveryPreview.Folder + "/Tornado_Attack_End.anim", GreatswordRecoveryPreview.Folder + "/Idle.anim" })
            {
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                foreach (float time in path.EndsWith("/Idle.anim") ? new[] { 0f, .035f } : new[] { .2833333f, .6f, 1f, 1.5f, 1.715f, 1.75f })
                {
                    for (int i = 0; i < transforms.Length; i++)
                    {
                        transforms[i].SetLocalPositionAndRotation(poses[i].localPosition, poses[i].localRotation);
                        transforms[i].localScale = poses[i].localScale;
                    }
                    SampleClip(animator, clip, time);
                    animator.GetBoneTransform(HumanBodyBones.Hips).position += model.transform.TransformVector(
                        GreatswordRecoveryPreview.TornadoExitOffset) * GreatswordRecoveryPreview.TornadoExitWeight(clip.name, time);
                    Vector3 Bone(HumanBodyBones bone) => model.transform.InverseTransformPoint(animator.GetBoneTransform(bone).position);
                    float Curve(string name) => AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), name)).Evaluate(time);
                    if (clip.name == "Tornado_Attack_End_ShoulderRecovery" && Mathf.Abs(time - 1.715f) < .0001f)
                        settled = bones.Select(Bone).ToArray();
                    if (clip.name == "Idle_ShoulderRecovery" && time == 0f)
                    {
                        float error = bones.Select((bone, index) => Vector3.ProjectOnPlane(Bone(bone) - settled[index], Vector3.up).magnitude).Max();
                        if (error > .002f || GreatswordRecoveryPreview.TornadoExitWeight("Tornado_Attack_End_ShoulderRecovery", .2833333f) != 0f)
                            throw new InvalidOperationException("旋风斩退出位置未对齐或有效挥砍启用了修正。");
                        report.AppendLine($"退出点至待机骨盆及双脚最大水平差 {error:F6} 模型单位；有效伤害末帧修正为零。");
                    }
                    report.AppendLine($"{clip.name} {time:F3}: root=({Curve("RootT.x"):F4},{Curve("RootT.y"):F4},{Curve("RootT.z"):F4}) model={model.transform.localPosition:F4} hips={Bone(HumanBodyBones.Hips):F4} left={Bone(HumanBodyBones.LeftFoot):F4} right={Bone(HumanBodyBones.RightFoot):F4}");
                }
            }
            // 连续混合两段动画，不能只比较两端；同时记录动画提取出的根位移。
            var graph = PlayableGraph.Create("旋风斩退出混合检查");
            try
            {
                var end = AssetDatabase.LoadAssetAtPath<AnimationClip>(GreatswordRecoveryPreview.Folder + "/Tornado_Attack_End.anim");
                var idle = AssetDatabase.LoadAssetAtPath<AnimationClip>(GreatswordRecoveryPreview.Folder + "/Idle.anim");
                var outgoing = AnimationClipPlayable.Create(graph, end);
                var incoming = AnimationClipPlayable.Create(graph, idle);
                var mixer = AnimationMixerPlayable.Create(graph, 2);
                graph.Connect(outgoing, 0, mixer, 0);
                graph.Connect(incoming, 0, mixer, 1);
                AnimationPlayableOutput.Create(graph, "退出混合", animator).SetSourcePlayable(mixer);
                graph.Play();
                for (int step = 0; step <= 10; step++)
                {
                    for (int i = 0; i < transforms.Length; i++)
                    {
                        transforms[i].SetLocalPositionAndRotation(poses[i].localPosition, poses[i].localRotation);
                        transforms[i].localScale = poses[i].localScale;
                    }
                    float weight = step / 10f;
                    outgoing.SetTime(1.715f + .035f * weight);
                    incoming.SetTime(.035f * weight);
                    mixer.SetInputWeight(0, 1f - weight);
                    mixer.SetInputWeight(1, weight);
                    graph.Evaluate(0f);
                    var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                    hips.position += model.transform.TransformVector(GreatswordRecoveryPreview.TornadoExitOffset) * (1f - weight);
                    report.AppendLine($"blend={weight:F2} hips={model.transform.InverseTransformPoint(hips.position):F5} delta={animator.deltaPosition:F5}");
                }
            }
            finally { graph.Destroy(); }
            // 先测量新报告的两个出口；只记录相对待机的姿势差，不能把它当成刚体位移。
            var exitMeasurements = new StringBuilder("E03 骨盆在模型空间的水平差，采样时间为退出点 98%。\n");
            foreach (string id in new[] { "Run_Attack_01", "Combo_Attack_01_02" })
            {
                Vector3 Position(AnimationClip clip, float time)
                {
                    for (int i = 0; i < transforms.Length; i++)
                    {
                        transforms[i].SetLocalPositionAndRotation(poses[i].localPosition, poses[i].localRotation);
                        transforms[i].localScale = poses[i].localScale;
                    }
                    SampleClip(animator, clip, time);
                    return model.transform.InverseTransformPoint(animator.GetBoneTransform(HumanBodyBones.Hips).position);
                }
                var idle = AssetDatabase.LoadAssetAtPath<AnimationClip>(GreatswordRecoveryPreview.Folder + "/Idle.anim");
                var end = AssetDatabase.LoadAssetAtPath<AnimationClip>(GreatswordRecoveryPreview.Folder + "/" + id + ".anim");
                Vector3 offset = Vector3.ProjectOnPlane(Position(idle, 0f) - Position(end, end.length * .98f), Vector3.up);
                exitMeasurements.AppendLine($"{id}: offset={offset:F7} name={end.name}");
            }
            File.WriteAllText("Logs/GreatswordAdditionalExitMeasurements.txt", exitMeasurements.ToString());
            CheckAnimatorExit(model.gameObject, report);
            CheckAnimatorExit(model.gameObject, report, "Run_Attack_01");
            CheckAnimatorExit(model.gameObject, report, "Combo_Attack_01_02");
            foreach (var move in GreatswordRecoveryPreview.AirRecoveries)
                CheckAnimatorExit(model.gameObject, report, move.Id);
            File.WriteAllText("Logs/GreatswordTornadoExit.txt", report.ToString());
        }
        finally
        {
            animator.fireEvents = events;
            animator.applyRootMotion = motion;
            for (int i = 0; i < transforms.Length; i++)
            {
                transforms[i].SetLocalPositionAndRotation(poses[i].localPosition, poses[i].localRotation);
                transforms[i].localScale = poses[i].localScale;
            }
        }
    }

    /// <summary>只读比较挑斩、空中等待与落地的骨盆和脚高，区分动画姿势跳变与控制器再次起跳。</summary>
    private static void CheckLaunchHeight()
    {
        var model = Object.FindAnyObjectByType<EnemyCombatB4Panel>().Sword.PlayerModel;
        var animator = model.GetComponent<Animator>();
        var transforms = model.GetComponentsInChildren<Transform>();
        var poses = transforms.Select(t => (t.localPosition, t.localRotation, t.localScale)).ToArray();
        bool events = animator.fireEvents, motion = animator.applyRootMotion;
        var report = new StringBuilder("编辑器骨骼采样，不包含刚体高度；用于检查挑斩末帧到空中等待的姿势差。\n");
        try
        {
            animator.fireEvents = false;
            animator.applyRootMotion = false;
            foreach (string path in new[]
            {
                Source + "Attack_Up_Floor_To_Air.anim",
                GreatswordRecoveryPreview.Folder + "/Attack_Up_Floor_To_Air_AttackGrip.anim",
                GreatswordRecoveryPreview.Folder + "/Jump_Combat_Loop_0_AttackGrip.anim",
                GreatswordRecoveryPreview.Folder + "/Jump_Combat_End_0.anim"
            })
            {
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                var settings = AnimationUtility.GetAnimationClipSettings(clip);
                report.AppendLine($"{clip.name}: bakeY={settings.loopBlendPositionY} keepY={settings.keepOriginalPositionY} feet={settings.heightFromFeet}");
                foreach (float ratio in new[] { 0f, .25f, .5f, .75f, .98f })
                {
                    for (int i = 0; i < transforms.Length; i++)
                    {
                        transforms[i].SetLocalPositionAndRotation(poses[i].localPosition, poses[i].localRotation);
                        transforms[i].localScale = poses[i].localScale;
                    }
                    SampleClip(animator, clip, ratio * clip.length);
                    float Height(HumanBodyBones bone) => model.transform.InverseTransformPoint(animator.GetBoneTransform(bone).position).y;
                    report.AppendLine($"t={ratio * clip.length:F3} hips={Height(HumanBodyBones.Hips):F5} left={Height(HumanBodyBones.LeftFoot):F5} right={Height(HumanBodyBones.RightFoot):F5}");
                }
            }
            var candidate = Object.Instantiate(AssetDatabase.LoadAssetAtPath<AnimationClip>(Source + "Attack_Up_Floor_To_Air.anim"));
            try
            {
                // 只在临时片段比较高度设置，不写回原素材或验收副本。
                foreach (bool bakeHeight in new[] { true, false })
                {
                    var settings = AnimationUtility.GetAnimationClipSettings(candidate);
                    settings.loopBlendPositionY = bakeHeight;
                    settings.keepOriginalPositionY = bakeHeight;
                    settings.heightFromFeet = false;
                    AnimationUtility.SetAnimationClipSettings(candidate, settings);
                    report.AppendLine($"临时挑斩：bakeY={bakeHeight} feet=False");
                    foreach (float ratio in new[] { 0f, .25f, .5f, .75f, .98f })
                    {
                        for (int i = 0; i < transforms.Length; i++)
                        {
                            transforms[i].SetLocalPositionAndRotation(poses[i].localPosition, poses[i].localRotation);
                            transforms[i].localScale = poses[i].localScale;
                        }
                        SampleClip(animator, candidate, ratio * candidate.length);
                        float Height(HumanBodyBones bone) => model.transform.InverseTransformPoint(animator.GetBoneTransform(bone).position).y;
                        report.AppendLine($"t={ratio * candidate.length:F3} hips={Height(HumanBodyBones.Hips):F5} left={Height(HumanBodyBones.LeftFoot):F5} right={Height(HumanBodyBones.RightFoot):F5}");
                    }
                }
            }
            finally { Object.DestroyImmediate(candidate); }
            File.WriteAllText("Logs/GreatswordLaunchHeight.txt", report.ToString());
            if (GreatswordRecoveryPreview.ExitWeight("Attack_Up_Floor_To_Air_AttackGrip", 20f / 60f) != 0f)
                throw new InvalidOperationException("挑斩高度修正不能提前进入有效伤害阶段。");
            CheckAnimatorExit(model, report, "Attack_Up_Floor_To_Air_AttackGrip");
        }
        finally
        {
            animator.fireEvents = events;
            animator.applyRootMotion = motion;
            for (int i = 0; i < transforms.Length; i++)
            {
                transforms[i].SetLocalPositionAndRotation(poses[i].localPosition, poses[i].localRotation);
                transforms[i].localScale = poses[i].localScale;
            }
        }
    }

    /// <summary>只重新生成收剑面板的空中下劈 2。</summary>
    [MenuItem("Tools/Enemy/生成 B5 本轮大剑刀路")]
    public static void BuildReportedStrikes() => BuildAttackGrips(Array.Empty<string>());

    /// <summary>只重烘两段连斩第一刀的正式和验收剪辑。保持模型、场景和攻击事件原样。</summary>
    [MenuItem("Tools/Enemy/生成两段连斩第一刀水平刀路")]
    public static void BuildLevelFirstSweep()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("请在编辑模式下生成第一刀刀路。");
        var model = Object.FindAnyObjectByType<EnemyCombatB4Panel>().Sword.PlayerModel;
        var animator = model.GetComponent<Animator>();
        var carry = model.GetComponentInChildren<GreatswordShoulderCarry>();
        Transform blade = carry.GetComponentInParent<BoxCollider>().transform;
        var settings = new SerializedObject(carry);
        Vector3 gripPosition = settings.FindProperty("gripOffset").vector3Value;
        Quaternion gripRotation = settings.FindProperty("gripRotation").quaternionValue;
        var transforms = model.GetComponentsInChildren<Transform>();
        var poses = transforms.Select(t => (t.localPosition, t.localRotation, t.localScale)).ToArray();
        bool events = animator.fireEvents, rootMotion = animator.applyRootMotion;
        string path = AnimationUtility.CalculateTransformPath(blade, model.transform);
        var bindings = "xyzw".Select(axis => EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation." + axis)).ToArray();
        var report = new StringBuilder();
        void Restore()
        {
            for (int i = 0; i < transforms.Length; i++)
            {
                transforms[i].SetLocalPositionAndRotation(poses[i].localPosition, poses[i].localRotation);
                transforms[i].localScale = poses[i].localScale;
            }
        }
        try
        {
            animator.fireEvents = false;
            animator.applyRootMotion = false;
            BakeReportedStrikes(animator, blade, carry.transform, bindings, Restore, null, null,
                gripPosition, gripRotation, false, report, horizontalSweepOnly: true);
            File.WriteAllText("Logs/GreatswordHorizontalSweep.txt", report.ToString());
        }
        finally
        {
            Restore();
            animator.fireEvents = events;
            animator.applyRootMotion = rootMotion;
        }
    }

    /// <summary>在原角色上采样三个下劈的剑尖和剑面方向，将结果分别写进 B5 战斗剪辑和收剑验收剪辑的武器挂点。</summary>
    private static void BakeDiveSwordPaths(Animator animator, Transform blade, Transform visible,
        Action restore, Action<float, AnimationClip> sampleOriginal, Func<Quaternion> sourceSword,
        Vector3 gripPosition, Quaternion gripRotation, string[] selected)
    {
        string path = AnimationUtility.CalculateTransformPath(blade, animator.transform);
        var bindings = new[] { "m_LocalRotation.x", "m_LocalRotation.y", "m_LocalRotation.z", "m_LocalRotation.w",
            "m_LocalPosition.x", "m_LocalPosition.y", "m_LocalPosition.z" }
            .Select(name => EditorCurveBinding.FloatCurve(path, typeof(Transform), name)).ToArray();
        var bounds = visible.GetComponent<MeshFilter>().sharedMesh.bounds;
        Vector3 grip = new Vector3(bounds.center.x, Mathf.Lerp(bounds.min.y, bounds.max.y, .895f), bounds.center.z);
        const string vendor = "Assets/ThirdParty/GreatSwordAnimations/Animation/Humanoid/02_Attack/";
        for (int move = 1; move <= 3; move++)
        {
            string attack = $"Attack_Air_to_Floor_{move:D2}";
            foreach (string part in new[] { "Start", "Loop", "End" })
            {
                string id = attack + "_" + part;
                // 单独重做下劈二或指定前置片段时，保留其他已验收的剪辑。
                if (selected != null && (selected.Length == 0 ? move != 2 : !selected.Contains(id))) continue;
                var original = AssetDatabase.LoadAssetAtPath<AnimationClip>($"{vendor}{move + 7:D2}_{attack}/{id}.anim");
                foreach (bool preview in new[] { false, true })
                {
                    string file = preview ? GreatswordRecoveryPreview.Folder + "/" + id + (part == "End" ? "" : "_AttackGrip") : Source + id;
                    var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(file + ".anim");
                    var curves = bindings.Select(_ => new AnimationCurve()).ToArray();
                    restore();
                    visible.SetLocalPositionAndRotation(gripPosition, gripRotation);
                    SampleClip(animator, clip, clip.length);
                    Quaternion exitGrip = blade.localRotation;
                    Quaternion previous = Quaternion.identity;
                    int frames = Mathf.RoundToInt(clip.length * 60f);
                    for (int frame = 0; frame <= frames; frame++)
                    {
                        float progress = (float)frame / frames;
                        float time = clip.length * progress;
                        restore();
                        visible.SetLocalPositionAndRotation(gripPosition, gripRotation);
                        SampleClip(animator, clip, time);
                        Vector3 anchor = visible.TransformPoint(grip);
                        // 素材包把部分一次性片段标为循环。最后一帧取末端姿势，避免重新采到第一帧。
                        sampleOriginal(Mathf.Min(original.length * progress, original.length - .00001f), original);
                        Quaternion local = Quaternion.Inverse(blade.parent.rotation) * sourceSword() * Quaternion.Inverse(visible.localRotation);
                        if (part == "End")
                            local = Quaternion.Slerp(local, exitGrip, SmoothRange(.76f, .97f, progress));
                        if (frame > 0 && Quaternion.Dot(previous, local) < 0f)
                            local = new Quaternion(-local.x, -local.y, -local.z, -local.w);
                        previous = local;
                        blade.localRotation = local;
                        blade.position += anchor - visible.TransformPoint(grip);
                        for (int axis = 0; axis < 4; axis++) curves[axis].AddKey(time, local[axis]);
                        for (int axis = 0; axis < 3; axis++) curves[axis + 4].AddKey(time, blade.localPosition[axis]);
                    }
                    foreach (var curve in curves)
                        for (int key = 0; key < curve.length; key++)
                        {
                            AnimationUtility.SetKeyLeftTangentMode(curve, key, AnimationUtility.TangentMode.Linear);
                            AnimationUtility.SetKeyRightTangentMode(curve, key, AnimationUtility.TangentMode.Linear);
                        }
                    AnimationUtility.SetEditorCurves(clip, bindings, curves);
                    EditorUtility.SetDirty(clip);
                    AssetDatabase.SaveAssetIfDirty(clip);
                }
            }
        }
    }


    /// <summary>在指定动作区间烘焙模型空间刀路，保留武器握点、其他曲线、原有动画事件和片长。</summary>
    private static void BakeReportedStrikes(Animator animator, Transform blade,
        Transform visible, EditorCurveBinding[] bindings, Action restore, Action<float, AnimationClip> sampleSource,
        Func<Quaternion> originalSword, Vector3 gripPosition, Quaternion gripRotation, bool followupOnly, StringBuilder report,
        bool horizontalSweepOnly = false)
    {
        var model = animator.transform;
        var bladeCollider = blade.GetComponent<BoxCollider>();
        float combatCenterY = bladeCollider.center.y;
        float bladeCenterDistance = Mathf.Abs(combatCenterY);
        Quaternion swordFrame = Quaternion.LookRotation(Vector3.down, Vector3.forward);
        restore();
        Quaternion combatGrip = blade.localRotation;
        Vector3 combatPosition = blade.localPosition;
        var rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
        var middle = animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
        var middleTip = animator.GetBoneTransform(HumanBodyBones.RightMiddleDistal);
        var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
        var chest = animator.GetBoneTransform(HumanBodyBones.Chest);
        var bounds = visible.GetComponent<MeshFilter>().sharedMesh.bounds;
        var localGrip = new Vector3(bounds.center.x, Mathf.Lerp(bounds.min.y, bounds.max.y, .895f), bounds.center.z);
        var localTip = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        if (!horizontalSweepOnly)
            SampleClip(animator, AssetDatabase.LoadAssetAtPath<AnimationClip>(
                GreatswordRecoveryPreview.Folder + "/Jump_Combat_Loop_0_AttackGrip.anim"), .12f);
        Quaternion airReady = Quaternion.Inverse(model.rotation) * visible.rotation;
        var plans = new (string Id, string File, float Start, float End, bool NormalDive)[]
        {
            ("Combo_Attack_01_01", "Combo_Attack_01_01_AttackGrip", .065f, .65f, false),
            ("Combo_Attack_01_01", "Combo_Attack_01_01", .065f, .65f, true),
            ("Attack_Up", "Attack_Up", 0f, 1.14f, false),
            ("Attack_Up_Air_To_Air", "Attack_Up_Air_To_Air_AttackGrip", 0f, .78f, false),
            ("Combo_Attack_04_All", "Combo_Attack_04_All", 1.72f, 3.46f, false),
            ("Run_Attack_01", "Run_Attack_01", .29f, 1.62f, false),
            ("Attack_Air_to_Floor_01_Start", "Attack_Air_to_Floor_01_Start_AttackGrip", 0f, .30f, false),
            ("Attack_Air_to_Floor_01_Loop", "Attack_Air_to_Floor_01_Loop_AttackGrip", 0f, .15f, false),
            ("Attack_Air_to_Floor_02_Start", "Attack_Air_to_Floor_02_Start_AttackGrip", 0f, .40f, false),
            ("Attack_Air_to_Floor_02_Loop", "Attack_Air_to_Floor_02_Loop_AttackGrip", 0f, .325f, false),
            ("Attack_Air_to_Floor_03_Start", "Attack_Air_to_Floor_03_Start_AttackGrip", 0f, .28f, false),
            ("Attack_Air_to_Floor_03_Loop", "Attack_Air_to_Floor_03_Loop_AttackGrip", 0f, .15f, false),
            ("Attack_Air_to_Floor_01_End", "Attack_Air_to_Floor_01_End", 0f, 1.25f, false),
            ("Attack_Air_to_Floor_02_End", "Attack_Air_to_Floor_02_End", 0f, .55f, false),
            ("Attack_Air_to_Floor_03_End", "Attack_Air_to_Floor_03_End", 0f, .52f, false),
            ("Attack_Air_to_Floor_01_End", "Attack_Air_to_Floor_01_End", .045f, .56f, true),
            ("Attack_Air_to_Floor_02_End", "Attack_Air_to_Floor_02_End", 0f, .55f, true),
            ("Attack_Air_to_Floor_03_End", "Attack_Air_to_Floor_03_End", 0f, .52f, true)
        };
        foreach (var plan in plans)
        {
            bool firstSweep = plan.Id == "Combo_Attack_01_01";
            if (horizontalSweepOnly && !firstSweep) continue;
            bool thirdStrike = plan.Id == "Combo_Attack_04_All";
            bool secondDive = !plan.NormalDive && plan.Id.StartsWith("Attack_Air_to_Floor_02_");
            bool rollingDive = !plan.NormalDive && plan.Id.StartsWith("Attack_Air_to_Floor_03_");
            if (followupOnly && !secondDive)
                continue;
            bool four = plan.Id.EndsWith("_All");
            bool airUppercut = plan.Id == "Attack_Up_Air_To_Air";
            bool rush = plan.Id == "Run_Attack_01";
            bool previewDive = !plan.NormalDive && plan.Id.StartsWith("Attack_Air_to_Floor_");
            bool diveStart = previewDive && plan.Id.EndsWith("_Start");
            bool diveLoop = previewDive && plan.Id.EndsWith("_Loop");
            bool flatDiveImpact = secondDive && plan.Id.EndsWith("_End");
            var colliderCenter = EditorCurveBinding.FloatCurve(bindings[0].path, typeof(BoxCollider), "m_Center.y");
            bool firstDive = plan.Id.Contains("_01_");
            float entryPitch = firstDive ? -40f : secondDive ? 84f : 14f;
            Quaternion diveEntry = ForwardSword(entryPitch, firstDive ? -.13f : -.03f, swordFrame);
            Quaternion diveRaised = secondDive ? ForwardSword(0f, -.03f, swordFrame) :
                ForwardSword(firstDive ? -40f : -18f, firstDive ? -.13f : -.05f, swordFrame);
            string path = (plan.NormalDive ? Source : GreatswordRecoveryPreview.Folder + "/") + plan.File + ".anim";
            var saved = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            var source = AssetDatabase.LoadAssetAtPath<AnimationClip>(Source + plan.Id + ".anim");
            var basePose = Object.Instantiate(saved);
            bool retimeDiveStart = secondDive && diveStart;
            var poseBindings = retimeDiveStart ? RetimeSecondDivePose(source, basePose) : Array.Empty<EditorCurveBinding>();
            // 烘焙握柄位置到承载剑盒的节点，让动画求值、碰撞和显示使用同一位置。
            var positionBindings = thirdStrike || secondDive || rollingDive
                ? "xyz".Select(axis => EditorCurveBinding.FloatCurve(bindings[0].path, typeof(Transform),
                    "m_LocalPosition." + axis)).ToArray()
                : Array.Empty<EditorCurveBinding>();
            var gripKeys = positionBindings.Select(_ => new System.Collections.Generic.List<Keyframe>()).ToArray();
            try
            {
                if (!four)
                    foreach (var binding in bindings) AnimationUtility.SetEditorCurve(basePose, binding, null);
                foreach (var binding in positionBindings) AnimationUtility.SetEditorCurve(basePose, binding, null);
                if (flatDiveImpact) AnimationUtility.SetEditorCurve(basePose, colliderCenter, null);
                var keys = bindings.Select(binding => new System.Collections.Generic.List<Keyframe>(
                    four ? AnimationUtility.GetEditorCurve(saved, binding).keys.Where(key => key.time < plan.Start || key.time > plan.End) :
                    Array.Empty<Keyframe>())).ToArray();
                void Pose(float time)
                {
                    restore();
                    // 普通下劈的显示组件在开打时使用战斗握姿。采样也用该握姿，避免把肩后展示偏角烘焙到伤害轨迹。
                    visible.SetLocalPositionAndRotation(gripPosition, gripRotation);
                    SampleClip(animator, basePose, time);
                }

                bool uppercut = plan.Id is "Attack_Up" or "Attack_Up_Air_To_Air";
                Pose(plan.Start);
                if (uppercut)
                {
                    string entry = plan.Id == "Attack_Up" ? "Idle" : "Jump_Combat_Loop_0_AttackGrip";
                    SampleClip(animator, AssetDatabase.LoadAssetAtPath<AnimationClip>(
                        GreatswordRecoveryPreview.Folder + "/" + entry + ".anim"), .12f);
                }
                Quaternion before = Quaternion.Inverse(model.rotation) * visible.rotation;
                Pose(plan.End);
                Quaternion after = Quaternion.Inverse(model.rotation) * visible.rotation;
                Vector3 recoveryPivot = Vector3.zero;
                if (uppercut)
                {
                    Pose(.34f);
                    recoveryPivot = model.InverseTransformPoint(blade.position);
                }
                Quaternion rushContact = Quaternion.identity;
                if (rush)
                {
                    Pose(.44f);
                    rushContact = ReportedStrikeRotation(plan.Id, .44f,
                        model.InverseTransformPoint(blade.position), bladeCenterDistance, swordFrame);
                }
                Quaternion rushLow = ForwardSword(91f, -.32f, swordFrame);
                Quaternion diveLifted = ForwardSword(48f, -.22f, swordFrame);
                float originalStep = 0f, originalTipStep = 0f, originalFaceStep = 0f;
                if (plan.Id == "Combo_Attack_04_All")
                {
                    sampleSource(2.1f, source);
                    Quaternion first = originalSword();
                    sampleSource(2.12f, source);
                    Quaternion second = originalSword();
                    originalStep = Quaternion.Angle(first, second);
                    originalTipStep = Vector3.Angle(first * Vector3.down, second * Vector3.down);
                    originalFaceStep = Vector3.Angle(first * Vector3.forward, second * Vector3.forward);
                }

                // 接缝两端从未调整的时间取样。重复生成时，区间外的四连斩曲线仍原样使用。
                int steps = Mathf.CeilToInt((plan.End - plan.Start) * 120f);
                if (!four) steps = Mathf.CeilToInt(saved.length * 120f);
                var patch = bindings.Select(_ => new System.Collections.Generic.List<Keyframe>()).ToArray();
                Quaternion previous = Quaternion.identity;
                float maxTip = 0f, maxFace = 0f;
                Quaternion previousVisible = Quaternion.identity;
                for (int frame = 0; frame <= steps; frame++)
                {
                    float time = four ? Mathf.Lerp(plan.Start, plan.End, frame / (float)steps) : Mathf.Min(saved.length, frame / 120f);
                    Pose(time);
                    Quaternion original = Quaternion.Inverse(model.rotation) * visible.rotation;
                    Vector3 pivot = model.InverseTransformPoint(blade.position);
                    float tipReach = firstSweep ? Vector3.Distance(pivot, model.InverseTransformPoint(visible.TransformPoint(localTip))) : 0f;
                    Quaternion correction = firstSweep
                        ? LevelSweepRotation(time, pivot.y, tipReach,
                            model.InverseTransformVector(Vector3.up * 1.04f).y, swordFrame)
                        : ReportedStrikeRotation(plan.Id, time, pivot, bladeCenterDistance, swordFrame, plan.NormalDive);
                    Quaternion use = original;
                    if (thirdStrike)
                    {
                        // 前摇举剑，伤害窗内从上向前扫落。关窗后在低位止住，接回第四刀前摇。
                        use = time < 1.89f ? Quaternion.Slerp(before, correction, SmoothRange(1.72f, 1.89f, time)) :
                            Quaternion.Slerp(correction, after, SmoothRange(2.96f, plan.End, time));
                    }
                    else if (uppercut)
                    {
                        if (time < .20f)
                        {
                            Quaternion startSwing = ReportedStrikeRotation(plan.Id, .20f, pivot, bladeCenterDistance, swordFrame);
                            use = Quaternion.Slerp(before, startSwing, SmoothRange(0f, .20f, time));
                        }
                        else if (time > .34f)
                        {
                            Quaternion endSwing = ReportedStrikeRotation(plan.Id, .34f, recoveryPivot, bladeCenterDistance, swordFrame);
                            use = Quaternion.Slerp(endSwing, airUppercut ? airReady : after, SmoothRange(.34f, plan.End, time));
                        }
                        else use = correction;
                    }
                    else if (rush && time > .44f)
                    {
                        // 原下劈经过受击体后，沿同一前向平面降到低位，由低位直接抬剑接回收势。
                        // 把落刀到低位的转角分配到相邻帧，减少刀尖在地面下停留的时间。
                        float lower = Mathf.InverseLerp(.44f, .494f, time);
                        lower = Mathf.Lerp(lower, Mathf.SmoothStep(0f, 1f, lower), .35f);
                        use = time < .494f ? Quaternion.Slerp(rushContact, rushLow, lower) :
                            Quaternion.Slerp(rushLow, after, SmoothRange(.70f, plan.End, time));
                        if (time > plan.End) use = original;
                    }
                    else if (rollingDive)
                    {
                        // 胸骨和骨盆的连线记录了身体的前滚。剑保留相对于身体的角度，随同一次翻转进入落刀。
                        Vector3 torso = model.InverseTransformDirection(chest.position - hips.position);
                        float torsoPitch = Mathf.Atan2(torso.z, torso.y) * Mathf.Rad2Deg;
                        if (diveStart)
                            use = Quaternion.Slerp(airReady, ForwardSword(torsoPitch + 2f, -.05f, swordFrame),
                                SmoothRange(.14f, .28f, time));
                        else if (diveLoop)
                            use = ForwardSword(torsoPitch + Mathf.Lerp(2f, -49f, SmoothRange(.115f, .192f, time)),
                                -.04f, swordFrame);
                        else if (time < .05f)
                            use = Quaternion.Slerp(ForwardSword(torsoPitch - 49f, -.04f, swordFrame),
                                correction, SmoothRange(.025f, .050f, time));
                        else
                            use = Quaternion.Slerp(correction, original, SmoothRange(.20f, plan.End, time));
                    }
                    else if (secondDive && diveStart)
                    {
                        // 举到最高点后开始转剑，让抬起、放平和身体蜷转连续衔接。
                        float turn = Mathf.InverseLerp(.10f, .385f, time);
                        const float ramp = .10f;
                        // 首尾分配短加速和减速段，中段保持匀速，避免大部分转角集中在几帧。
                        float easeIn = Mathf.Min(turn, ramp);
                        float easeOut = Mathf.Max(0f, turn - (1f - ramp));
                        float weight = (easeIn * easeIn / (2f * ramp) +
                            Mathf.Clamp(turn - ramp, 0f, 1f - 2f * ramp) +
                            easeOut - easeOut * easeOut / (2f * ramp)) / (1f - ramp);
                        use = time < .10f ? Quaternion.Slerp(airReady, diveRaised, SmoothRange(0f, .10f, time)) :
                            Quaternion.Slerp(diveRaised, diveEntry, weight);
                    }
                    else if (diveStart)
                    {
                        // 空中上挑收束到与空中等待一致的朝向，两种起跳流程共用同一举剑姿势。
                        use = Quaternion.Slerp(airReady, diveRaised, SmoothRange(0f, plan.End, time));
                    }
                    else if (diveLoop)
                    {
                        use = secondDive ? diveEntry : Quaternion.Slerp(diveRaised, diveEntry, SmoothRange(0f, plan.End, time));
                    }
                    else if (previewDive)
                    {
                        if (time <= .045f)
                            use = Quaternion.Slerp(diveEntry, correction, SmoothRange(0f, .045f, time));
                        else if (firstDive && time >= .29f && time <= plan.End)
                        {
                            // 落剑后先沿原挥砍平面抬离地面，再转向肩后。
                            use = time < .54f ? Quaternion.Slerp(ForwardSword(82f, -.22f, swordFrame), diveLifted,
                                SmoothRange(.29f, .54f, time)) : Quaternion.Slerp(diveLifted, after, SmoothRange(.54f, plan.End, time));
                        }
                        else if (firstDive)
                            use = time < .29f ? correction : original;
                        else
                            use = Quaternion.Slerp(correction, original, SmoothRange(.20f, plan.End, time));
                    }
                    else
                    {
                        (float into, float away) = plan.Id switch
                        {
                            "Combo_Attack_01_01" => (.236f, .423f),
                            "Run_Attack_01" => (.416f, .56f),
                            "Attack_Air_to_Floor_01_End" => (.145f, .265f),
                            _ => (.041f, .20f)
                        };
                        float weight = SmoothRange(plan.Start, into, time) * (1f - SmoothRange(away, plan.End, time));
                        use = Quaternion.Slerp(original, correction, weight);
                    }
                    if (firstSweep && time > plan.Start && time < plan.End)
                    {
                        // 开窗前后原握点会压低。将刃尖从地面抬离，保留横向方向和与第二刀的过渡。
                        Vector3 direction = use * Vector3.down;
                        float rise = Mathf.Clamp((model.InverseTransformVector(Vector3.up*.17f).y-pivot.y)/tipReach, -.98f, .98f);
                        if (direction.y < rise)
                        {
                            float weight = SmoothRange(plan.Start,.125f,time)*(1-SmoothRange(.53f,plan.End,time));
                            Vector3 level = Vector3.ProjectOnPlane(direction, Vector3.up).normalized * Mathf.Sqrt(1-rise*rise) + Vector3.up*rise;
                            use = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(direction,level), weight) * use;
                        }
                    }
                    Quaternion world = model.rotation * use * Quaternion.Inverse(visible.localRotation);
                    Quaternion local = Quaternion.Inverse(blade.parent.rotation) * world;
                    if (positionBindings.Length > 0)
                    {
                        float gripWeight = thirdStrike
                            ? SmoothRange(1.72f, 1.84f, time) * (1f - SmoothRange(3.32f, 3.46f, time))
                            : diveStart ? SmoothRange(0f, .14f, time)
                            : diveLoop ? 1f : 1f - SmoothRange(.15f, .37f, time);
                        // 预先计算运行时手腕协同后的围握中心，再把剑柄移到掌内。
                        Quaternion transfer = world * Quaternion.Inverse(blade.parent.rotation * combatGrip);
                        Vector3 palm = (middle.position + middleTip.position) * .5f;
                        Vector3 correctedPalm = rightHand.position + transfer * (palm - rightHand.position);
                        blade.rotation = world;
                        Vector3 shift = correctedPalm - visible.TransformPoint(localGrip);
                        Vector3 adjusted = blade.parent.InverseTransformPoint(blade.position + shift * gripWeight);
                        for (int axis = 0; axis < positionBindings.Length; axis++)
                            gripKeys[axis].Add(new Keyframe(time, adjusted[axis]));
                    }
                    if (frame > 0 && Quaternion.Dot(previous, local) < 0f) local = new Quaternion(-local.x, -local.y, -local.z, -local.w);
                    if (frame > 0 && time >= plan.Start && time <= plan.End)
                    {
                        maxTip = Mathf.Max(maxTip, Vector3.Angle(previousVisible * Vector3.down, use * Vector3.down));
                        maxFace = Mathf.Max(maxFace, Vector3.Angle(previousVisible * Vector3.forward, use * Vector3.forward));
                    }
                    previous = local;
                    previousVisible = use;
                    for (int component = 0; component < 4; component++)
                        patch[component].Add(new Keyframe(time, local[component]));
                }

                for (int component = 0; component < 4; component++)
                {
                    var baked = new AnimationCurve(patch[component].ToArray());
                    for (int k = 0; k < baked.length; k++) baked.SmoothTangents(k, 0f);
                    foreach (var key in baked.keys) keys[component].Add(key);
                    keys[component].Sort((left, right) => left.time.CompareTo(right.time));
                    AnimationUtility.SetEditorCurve(basePose, bindings[component], new AnimationCurve(keys[component].ToArray()));
                }
                for (int axis = 0; axis < positionBindings.Length; axis++)
                {
                    var positionKeys = gripKeys[axis];
                    if (thirdStrike)
                    {
                        positionKeys.Insert(0, new Keyframe(0f, combatPosition[axis]));
                        positionKeys.Add(new Keyframe(saved.length, combatPosition[axis]));
                    }
                    var curve = new AnimationCurve(positionKeys.ToArray());
                    AnimationUtility.SetEditorCurve(basePose, positionBindings[axis], curve);
                }
                if (flatDiveImpact)
                {
                    // WeaponManager 保留中央判定的尺寸。把相同长度的判定段移到钢刃靠护手的一端，
                    // 使贴身目标能被平着落下的实际刀刃击中。
                    float heelCenterY = combatCenterY + bladeCollider.size.y * (1f - .35f) * .5f;
                    AnimationUtility.SetEditorCurve(basePose, colliderCenter, new AnimationCurve(
                        new Keyframe(0f, combatCenterY), new Keyframe(.032f, heelCenterY),
                        new Keyframe(.217f, heelCenterY), new Keyframe(.31f, combatCenterY),
                        new Keyframe(saved.length, combatCenterY)));
                }
                basePose.EnsureQuaternionContinuity();
                if (!AnimationUtility.GetAnimationEvents(saved).Select(EventData).SequenceEqual(
                    AnimationUtility.GetAnimationEvents(basePose).Select(EventData)) || Mathf.Abs(saved.length - basePose.length) > .0001f ||
                    AnimationUtility.GetCurveBindings(saved).Except(bindings).Except(positionBindings).Except(poseBindings)
                    .Where(binding => !flatDiveImpact || !binding.Equals(colliderCenter)).Any(binding =>
                        !AnimationUtility.GetEditorCurve(saved, binding).keys.SequenceEqual(AnimationUtility.GetEditorCurve(basePose, binding).keys)))
                    throw new InvalidOperationException(path + " 改变了校准范围之外的曲线、事件或片长。");
                basePose.name = saved.name;
                EditorUtility.CopySerialized(basePose, saved);
                EditorUtility.SetDirty(saved);
                AssetDatabase.SaveAssetIfDirty(saved);
                report.AppendLine($"{path} [{plan.Start:F3}–{plan.End:F3}s]：刀尖/剑面每步最大 {maxTip:F2}°/{maxFace:F2}°，保留原事件、片长和范围外曲线。");
                if (retimeDiveStart)
                    report.AppendLine($"下劈 2 起手重排 {poseBindings.Length} 条姿势曲线，保留根位移与结束姿势。");
                if (originalStep > 0f)
                    report.AppendLine($"第四套第三刀源素材 2.100–2.120s：完整转角 {originalStep:F2}°，刀尖 {originalTipStep:F2}°，剑面 {originalFaceStep:F2}°；原角色上的素材可单独复现。");
            }
            finally { Object.DestroyImmediate(basePose); }
        }
    }

    /// <summary>将下劈二的蜷身动作分散到举剑后的起手间隔，并从工作原片取样，避免重复生成累积改动。</summary>
    private static EditorCurveBinding[] RetimeSecondDivePose(AnimationClip source, AnimationClip clip)
    {
        const float start = .11f;
        float end = source.length;
        // 提前经过变化较小的蓄势，把原片中连续的手腕转向和躯干前压留在较慢的区间。
        var poseTime = new AnimationCurve(new Keyframe(start, start, 1f, 1f),
            new Keyframe(.175f, .230f, 1f, 1f), new Keyframe(.26f, .326f, .62f, .62f),
            new Keyframe(.34f, .369f, .49f, .49f), new Keyframe(.38f, .389f, .52f, .52f), new Keyframe(end, end, .85f, .85f));
        var bindings = AnimationUtility.GetCurveBindings(source)
            .Where(binding => binding.type == typeof(Animator) && !binding.propertyName.StartsWith("RootT.")).ToArray();
        int steps = Mathf.CeilToInt((end - start) * 120f);
        foreach (var binding in bindings)
        {
            AnimationCurve original = AnimationUtility.GetEditorCurve(source, binding);
            float Value(float time) => original.Evaluate(time > start && time < end ? poseTime.Evaluate(time) : time);
            var keys = original.keys.Where(key => key.time < start).ToList();
            for (int i = 0; i <= steps; i++)
            {
                float time = Mathf.Lerp(start, end, i / (float)steps);
                float tangent = (Value(time + .0005f) - Value(time - .0005f)) / .001f;
                keys.Add(new Keyframe(time, Value(time), tangent, tangent));
            }
            AnimationUtility.SetEditorCurve(clip, binding, new AnimationCurve(keys.ToArray()));
        }
        return bindings;
    }

    /// <summary>在两个姿势时间之间计算连续进入和退出权重。</summary>
    private static float SmoothRange(float start, float end, float time) =>
        Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, time));

    /// <summary>第一刀按原横向挥动方向转过前方，略抬或压低刃尖，抵消出刀时握点下降。</summary>
    private static Quaternion LevelSweepRotation(float time, float gripHeight, float reach, float tipHeight, Quaternion swordFrame)
    {
        float yaw = Mathf.Lerp(72f, -86f, SmoothRange(.236f, .367f, time));
        float rise = Mathf.Clamp((tipHeight - gripHeight) / reach, -.27f, .27f);
        Vector3 sweep = Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, rise, Mathf.Sqrt(1f-rise*rise));
        return Quaternion.LookRotation(sweep, Vector3.up) * Quaternion.Inverse(swordFrame);
    }

    /// <summary>按招式时间定义刀尖的摆动平面与剑面，使显示的剑与伤害盒沿同一路径。</summary>
    private static Quaternion ReportedStrikeRotation(string id, float time, Vector3 pivot, float reach, Quaternion swordFrame,
        bool normalDive = false)
    {
        // 角度从竖直朝上计算，90 度朝前，180 度朝下。固定角色空间，不读取移动中的目标。
        float pitch;
        float cross = Mathf.Clamp(-pivot.x / reach, -.50f, .50f);
        if (id is "Attack_Up" or "Attack_Up_Air_To_Air")
        {
            pitch = Mathf.Lerp(171f, 10f, SmoothRange(.20f, .33f, time));
            cross *= 1f - .62f * SmoothRange(.265f, .325f, time);
        }
        else if (id == "Run_Attack_01")
        {
            pitch = Mathf.Lerp(-31f, 174f, SmoothRange(.363f, .441f, time)) -
                79f * SmoothRange(.442f, .486f, time);
            cross = Mathf.Clamp(-pivot.x / .88f, -.70f, .70f);
        }
        else if (id == "Combo_Attack_04_All")
        {
                        pitch = Mathf.Lerp(39f, 106f, SmoothRange(1.91f, 2.12f, time)) -
                12f * SmoothRange(2.35f, 2.83f, time);
            cross = Mathf.Clamp(-pivot.x / 1.2f, -.34f, .34f);
        }
        else if (id == "Attack_Air_to_Floor_01_End")
        {
            pitch = Mathf.Lerp(-40f, 82f, SmoothRange(.135f, .28f, time));
        }
        else if (id == "Attack_Air_to_Floor_02_End")
        {
            pitch = normalDive ? Mathf.Lerp(7f, 84f, SmoothRange(.035f, .22f, time)) :
                Mathf.Lerp(84f, 87f, SmoothRange(.025f, .165f, time));
        }
        else
        {
            pitch = Mathf.Lerp(14f, 78f, SmoothRange(.028f, .185f, time));
        }
        if (id == "Attack_Air_to_Floor_01_End" && time >= .265f)
            cross = Mathf.Lerp(cross, -.22f, SmoothRange(.265f, .29f, time));
        return ForwardSword(pitch, cross, swordFrame);
    }

    /// <summary>用前向挥砍平面内的倾角和少量横向分量构造刀尖与剑面朝向。</summary>
    private static Quaternion ForwardSword(float pitch, float cross, Quaternion swordFrame)
    {
        float radians = pitch * Mathf.Deg2Rad;
        float sagittal = Mathf.Sqrt(1f - cross * cross);
        var tip = new Vector3(cross, Mathf.Cos(radians) * sagittal, Mathf.Sin(radians) * sagittal);
        return Quaternion.LookRotation(tip, Vector3.left) * Quaternion.Inverse(swordFrame);
    }

    /// <summary>编辑器空闲后核对磁盘试验动画与本轮目标，不启动播放或保存场景。</summary>
    [InitializeOnLoadMethod]
    private static void RegisterSavedCheck() => EditorApplication.update += CheckSavedWhenReady;

    /// <summary>仅消费一次保存后检查请求；播放或编译期间保留请求。</summary>
    private static void CheckSavedWhenReady()
    {
        if (EditorApplication.isPlaying && !EditorApplication.isCompiling) { CheckLivePreview(); return; }
        // 只有本轮获得用户允许后才由外部写入这个请求；不在普通导入时自动开始播放。
        const string strikeRequest = "Library/GreatswordReportedStrikes.pending";
        if (File.Exists(strikeRequest) && !EditorApplication.isPlayingOrWillChangePlaymode &&
            !EditorApplication.isCompiling && !EditorApplication.isUpdating &&
            SceneManager.GetActiveScene().path == "Assets/Scenes/Tests/GreatswordB5.unity")
        {
            File.Delete(strikeRequest);
            try { BuildReportedStrikes(); }
            catch (Exception error) { File.WriteAllText("Logs/GreatswordAttackGripCheck.txt", "FAILED\n" + error); }
            return;
        }
        const string playRequest = "Library/GreatswordRecoveryPlay.pending";
        if (File.Exists(playRequest) && !EditorApplication.isPlayingOrWillChangePlaymode &&
            !EditorApplication.isCompiling && !EditorApplication.isUpdating)
        {
            File.Delete(playRequest);
            EnemyB5CombatPlayCheck.RunRecoveryAndLandingChecks();
            return;
        }
        const string heightRequest = "Library/GreatswordLaunchHeight.pending";
        if (File.Exists(heightRequest) && !EditorApplication.isPlayingOrWillChangePlaymode &&
            !EditorApplication.isCompiling && !EditorApplication.isUpdating)
        {
            File.Delete(heightRequest);
            try { CheckLaunchHeight(); }
            catch (Exception error) { File.WriteAllText("Logs/GreatswordLaunchHeight.txt", "FAILED\n" + error); }
            return;
        }
        const string followupRequest = "Library/GreatswordAttackGripFollowup.pending";
        if (File.Exists(followupRequest) && !EditorApplication.isPlayingOrWillChangePlaymode &&
            !EditorApplication.isCompiling && !EditorApplication.isUpdating)
        {
            File.Delete(followupRequest);
            try
            {
                CheckLaunchHeight();
                BuildAttackGrips(new[] { "Combo_Attack_01_01", "Combo_Attack_01_All", "Combo_Attack_04_All", "Attack_Up_Floor_To_Air" });
            }
            catch (Exception error) { File.WriteAllText("Logs/GreatswordAttackGripCheck.txt", "FAILED\n" + error); }
            return;
        }
        const string airRequest = "Library/GreatswordAirRecovery.pending";
        if (File.Exists(airRequest) && !EditorApplication.isPlayingOrWillChangePlaymode &&
            !EditorApplication.isCompiling && !EditorApplication.isUpdating)
        {
            File.Delete(airRequest);
            try { BuildAirRecoveries(); }
            catch (Exception error) { File.WriteAllText("Logs/GreatswordAirRecovery.txt", "FAILED\n" + error); }
            return;
        }
        const string exitRequest = "Library/GreatswordTornadoExit.pending";
        if (File.Exists(exitRequest) && !EditorApplication.isPlayingOrWillChangePlaymode &&
            !EditorApplication.isCompiling && !EditorApplication.isUpdating)
        {
            File.Delete(exitRequest);
            try { CheckTornadoExit(); }
            catch (Exception error) { File.WriteAllText("Logs/GreatswordTornadoExit.txt", "FAILED\n" + error); }
            return;
        }
        const string gripRequest = "Library/GreatswordAttackGrip.pending";
        if (File.Exists(gripRequest) && !EditorApplication.isPlayingOrWillChangePlaymode &&
            !EditorApplication.isCompiling && !EditorApplication.isUpdating)
        {
            File.Delete(gripRequest);
            try { BuildAttackGrips(); }
            catch (Exception error) { File.WriteAllText("Logs/GreatswordAttackGripCheck.txt", "FAILED\n" + error); }
            return;
        }
        const string comboRequest = "Library/GreatswordComboRecovery-v1.pending";
        if (File.Exists(comboRequest) && !EditorApplication.isPlayingOrWillChangePlaymode &&
            !EditorApplication.isCompiling && !EditorApplication.isUpdating)
        {
            File.Delete(comboRequest);
            try { BuildGroundCombos(); }
            catch (Exception error) { File.WriteAllText("Logs/GreatswordComboRecovery.txt", "FAILED\n" + error); }
            return;
        }
        const string groundRequest = "Library/GreatswordGroundRecovery-v2.pending";
        if (File.Exists(groundRequest) && !EditorApplication.isPlayingOrWillChangePlaymode &&
            !EditorApplication.isCompiling && !EditorApplication.isUpdating)
        {
            File.Delete(groundRequest);
            try { BuildGroundSingles(); }
            catch (Exception error) { File.WriteAllText("Logs/GreatswordGroundRecovery.txt", "FAILED\n" + error); }
            return;
        }
        const string request = "Library/GreatswordRecoverySavedCheck-palm-continuity.pending";
        if (!File.Exists(request) || EditorApplication.isPlayingOrWillChangePlaymode ||
            EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        File.Delete(request);
        try { CheckSavedClips(); }
        catch (Exception error) { File.WriteAllText("Logs/GreatswordRecoverySavedCheck.txt", "FAILED\n" + error); }
    }

    /// <summary>只读记录用户正在播放的单刀试验，确认覆盖器、动画权重和手腕曲线；不改变播放状态。</summary>
    private static void CheckLivePreview()
    {
        const string request = "Library/GreatswordRecoveryLiveCheck.pending";
        if (!File.Exists(request)) return;
        var panel = Object.FindAnyObjectByType<EnemyCombatB4Panel>();
        if (panel == null || panel.Sword == null || !panel.Sword.IsReadyForMove) return;
        var model = panel.Sword.PlayerModel;
        var animator = model.GetComponent<Animator>();
        if (animator.IsInTransition(0) || animator.runtimeAnimatorController is not AnimatorOverrideController controller) return;
        File.Delete(request);
        var report = new StringBuilder();
        report.AppendLine("实际播放检查：" + DateTime.Now.ToString("O"));
        report.AppendLine("控制器：" + controller.name);
        report.AppendLine("Animator 更新模式：" + animator.updateMode);
        var pairs = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<AnimationClip, AnimationClip>>();
        controller.GetOverrides(pairs);
        foreach (var pair in pairs.Where(pair => pair.Key.name == "Idle_Combat" || pair.Key.name == "Combo_Attack_01_01"))
        {
            report.AppendLine(pair.Key.name + " → " + (pair.Value == null ? "未覆盖" : AssetDatabase.GetAssetPath(pair.Value)));
            if (pair.Value != null)
            {
                var binding = EditorCurveBinding.FloatCurve("", typeof(Animator), "Right Hand In-Out");
                report.AppendLine("手腕曲线首值：" + AnimationUtility.GetEditorCurve(pair.Value, binding)?.Evaluate(0f));
            }
        }
        for (int layer = 0; layer < animator.layerCount; layer++)
        {
            var state = animator.GetCurrentAnimatorStateInfo(layer);
            report.AppendLine($"层 {animator.GetLayerName(layer)}：权重 {animator.GetLayerWeight(layer)}，时间 {state.normalizedTime}");
            foreach (var clip in animator.GetCurrentAnimatorClipInfo(layer))
                report.AppendLine($"  动画 {clip.clip.name}，权重 {clip.weight}，路径 {AssetDatabase.GetAssetPath(clip.clip)}");
        }
        var carry = model.GetComponentInChildren<GreatswordShoulderCarry>();
        report.AppendLine("旧转剑组件启用：" + carry.enabled);
        Vector3 swordDirection = -carry.transform.up;
        report.AppendLine($"刀尖方向：向上 {Vector3.Dot(swordDirection, model.transform.up):F4}，朝后 {Vector3.Dot(swordDirection, -model.transform.forward):F4}。");
        GreatswordBossAppearance.CaptureShoulderPreview(model.transform, "Logs/GreatswordGrip-live-whole.png",
            model.transform.right * 3f + model.transform.forward * 5f);
        using (var handler = new HumanPoseHandler(animator.avatar, model.transform))
        {
            var pose = new HumanPose();
            handler.GetHumanPose(ref pose);
            report.AppendLine("实际手腕肌肉值：" + pose.muscles[Array.IndexOf(HumanTrait.MuscleName, "Right Hand In-Out")]);
        }
        GreatswordBossAppearance.CaptureShoulderPreview(model.transform, "Logs/GreatswordGrip-live-front.png",
            model.transform.right * 3f + model.transform.forward * 5f, .34f,
            animator.GetBoneTransform(HumanBodyBones.RightHand).position + model.transform.up * .12f);
        GreatswordBossAppearance.CaptureShoulderPreview(model.transform, "Logs/GreatswordGrip-live-side.png",
            -model.transform.right * 5f + model.transform.forward * 2f, .27f,
            animator.GetBoneTransform(HumanBodyBones.RightHand).position + model.transform.up * .10f);
        GreatswordBossAppearance.CaptureShoulderPreview(model.transform, "Logs/GreatswordGrip-live-top.png",
            model.transform.up * 4f + model.transform.forward * 3f, .27f,
            animator.GetBoneTransform(HumanBodyBones.RightHand).position + model.transform.up * .10f);
        File.WriteAllText("Logs/GreatswordRecoveryLiveCheck.txt", report.ToString());
    }

    /// <summary>直接读取已保存动画采样，核对手腕旋转和实际剪辑，排查只更新了临时动画的情况。</summary>
    [MenuItem("Tools/Enemy/检查已保存的单刀收剑动画")]
    public static void CheckSavedClips()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var model = Object.FindAnyObjectByType<EnemyCombatB4Panel>().Sword.PlayerModel;
        var animator = model.GetComponent<Animator>();
        var transforms = model.GetComponentsInChildren<Transform>();
        var poses = transforms.Select(t => (t.localPosition, t.localRotation, t.localScale)).ToArray();
        bool events = animator.fireEvents;
        bool motion = animator.applyRootMotion;
        var report = new StringBuilder();
        AnimationClip expected = null;
        try
        {
            animator.fireEvents = false;
            animator.applyRootMotion = false;
            void Restore()
            {
                for (int i = 0; i < transforms.Length; i++)
                {
                    transforms[i].SetLocalPositionAndRotation(poses[i].localPosition, poses[i].localRotation);
                    transforms[i].localScale = poses[i].localScale;
                }
            }
            var idle = AssetDatabase.LoadAssetAtPath<AnimationClip>(Source + "Idle_Combat.anim");
            var saved = AssetDatabase.LoadAssetAtPath<AnimationClip>(GreatswordRecoveryPreview.Folder + "/Idle.anim");
            var indices = Enumerable.Range(0, HumanTrait.MuscleCount).Where(i => IsRightArm(HumanTrait.MuscleName[i]) || IsGripDetail(HumanTrait.MuscleName[i])).ToArray();
            var target = ReadAuthoredRestPose(idle, indices, report);
            target[Array.IndexOf(HumanTrait.MuscleName, "Right Hand In-Out")] += .45f;
            expected = MakeClip(idle, "ExpectedHand", target, indices, true);
            var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            Restore();
            SampleClip(animator, expected, 0f);
            Quaternion intended = hand.localRotation;
            Restore();
            SampleClip(animator, saved, 0f);
            // 使用游玩时同一个手腕修正函数检查出刀、收势和待机，不另写一套截图专用姿势。
            var bladeVisual = model.GetComponentInChildren<GreatswordShoulderCarry>().transform;
            var middle = animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
            var upper = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var forearm = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            var savedAttack = AssetDatabase.LoadAssetAtPath<AnimationClip>(GreatswordRecoveryPreview.Folder + "/SingleAttack.anim");
            float swordPositionError = 0f, swordRotationError = 0f, armError = 0f;
            foreach (float time in new[] { 0f, .10f, .22f, .26666668f, .36666667f, .85f, 1.4f, 1.98f, savedAttack.length * .98f })
            {
                Restore();
                SampleClip(animator, savedAttack, time);
                Vector3 bladePosition = bladeVisual.position;
                Quaternion bladeRotation = bladeVisual.rotation;
                Quaternion upperRotation = upper.rotation, forearmRotation = forearm.rotation, wristRotation = hand.rotation;
                Vector3 wristPosition = hand.position;
                float weight = GreatswordRecoveryPreview.WristWeight(savedAttack.name, time);
                GreatswordRecoveryPreview.TurnWrist(hand, middle, bladeVisual, weight);
                swordPositionError = Mathf.Max(swordPositionError, Vector3.Distance(bladePosition, bladeVisual.position));
                swordRotationError = Mathf.Max(swordRotationError, Quaternion.Angle(bladeRotation, bladeVisual.rotation));
                armError = Mathf.Max(armError, Quaternion.Angle(upperRotation, upper.rotation), Quaternion.Angle(forearmRotation, forearm.rotation));
                if (Vector3.Distance(wristPosition, hand.position) > .00001f ||
                    (time >= .20f && time <= .85f && Quaternion.Angle(wristRotation, hand.rotation) > .01f))
                    throw new InvalidOperationException("手腕修正改变了握点位置或有效挥砍。");
                report.AppendLine($"单刀 {time:F3} 秒：手腕修正权重 {weight:F3}，旋转 {Quaternion.Angle(wristRotation, hand.rotation):F2} 度。");
            }
            float maxHandStep = 0f;
            Quaternion previousHand = Quaternion.identity;
            for (int frame = 0; frame <= 80; frame++)
            {
                float time = Mathf.Lerp(.85f, savedAttack.length, frame / 80f);
                Restore();
                SampleClip(animator, savedAttack, time);
                GreatswordRecoveryPreview.TurnWrist(hand, middle, bladeVisual, GreatswordRecoveryPreview.WristWeight(savedAttack.name, time));
                if (frame > 0) maxHandStep = Mathf.Max(maxHandStep, Quaternion.Angle(previousHand, hand.rotation));
                previousHand = hand.rotation;
            }
            report.AppendLine($"连续收势相邻手掌旋转最大差：{maxHandStep:F3} 度。");
            if (maxHandStep > 25f) throw new InvalidOperationException("手掌对齐在收势中发生方向跳变。");
            Restore();
            SampleClip(animator, savedAttack, savedAttack.length * .98f);
            GreatswordRecoveryPreview.TurnWrist(hand, middle, bladeVisual, 1f);
            Vector3 gripCenter = (middle.position + animator.GetBoneTransform(HumanBodyBones.RightMiddleDistal).position) * .5f;
            var bladeBounds = bladeVisual.GetComponent<MeshFilter>().sharedMesh.bounds;
            Vector3 gripAxisPoint = bladeVisual.TransformPoint(new Vector3(bladeBounds.center.x,
                Mathf.Lerp(bladeBounds.min.y, bladeBounds.max.y, .895f), bladeBounds.center.z));
            float gripGap = Vector3.ProjectOnPlane(gripCenter - gripAxisPoint, bladeVisual.up).magnitude;
            report.AppendLine($"收势末端围握中心到剑柄轴线：{gripGap:F6} 米（骨骼估算，不代表所有手指表面接触）。");
            if (swordPositionError > .00001f || swordRotationError > .05f || armError > .01f)
                throw new InvalidOperationException("只转手腕的修正改变了剑或手臂。");
            report.AppendLine($"同一修正函数验证：剑位置差 {swordPositionError:F6} 米，剑方向差 {swordRotationError:F4} 度，手臂方向差 {armError:F4} 度。");
            GreatswordBossAppearance.CaptureShoulderPreview(model.transform, "Logs/GreatswordWristFinal-attack-end-front.png",
                model.transform.right * 3f + model.transform.forward * 5f, .27f, hand.position + model.transform.up * .10f);
            GreatswordBossAppearance.CaptureShoulderPreview(model.transform, "Logs/GreatswordWristFinal-attack-end-side.png",
                -model.transform.right * 5f + model.transform.forward * 2f, .27f, hand.position + model.transform.up * .10f);
            GreatswordBossAppearance.CaptureShoulderPreview(model.transform, "Logs/GreatswordWristFinal-attack-end-top.png",
                model.transform.up * 4f + model.transform.forward * 3f, .27f, hand.position + model.transform.up * .10f);
            Restore();
            SampleClip(animator, saved, 0f);
            GreatswordRecoveryPreview.TurnWrist(hand, middle, bladeVisual, GreatswordRecoveryPreview.WristWeight(saved.name, 0f));
            GreatswordBossAppearance.CaptureShoulderPreview(model.transform, "Logs/GreatswordWristFinal-idle-front.png",
                model.transform.right * 3f + model.transform.forward * 5f, .27f, hand.position + model.transform.up * .10f);
            Restore();
            SampleClip(animator, saved, 0f);
            report.AppendLine("以下数据为动画资产本身，尚未叠加运行时的手腕翻转；最终效果见 GreatswordWristFinal 图片。");
            report.AppendLine("磁盘资产：" + AssetDatabase.GetAssetPath(saved));
            report.AppendLine("磁盘动画名：" + saved.name);
            report.AppendLine("磁盘动画对比目标手腕角度差：" + Quaternion.Angle(intended, hand.localRotation).ToString("F4"));
            var binding = EditorCurveBinding.FloatCurve("", typeof(Animator), "Right Hand In-Out");
            report.AppendLine("磁盘手腕曲线首值：" + AnimationUtility.GetEditorCurve(saved, binding).Evaluate(0f).ToString("F6"));
            report.AppendLine("当前场景控制器：" + AssetDatabase.GetAssetPath(animator.runtimeAnimatorController));
            GreatswordBossAppearance.CaptureShoulderPreview(model.transform, "Logs/GreatswordGrip-saved-front.png",
                model.transform.right * 3f + model.transform.forward * 5f, .34f, hand.position + model.transform.up * .12f);
            File.WriteAllText("Logs/GreatswordRecoverySavedCheck.txt", report.ToString());
        }
        finally
        {
            animator.fireEvents = events;
            animator.applyRootMotion = motion;
            for (int i = 0; i < transforms.Length; i++)
            {
                transforms[i].SetLocalPositionAndRotation(poses[i].localPosition, poses[i].localRotation);
                transforms[i].localScale = poses[i].localScale;
            }
            if (expected != null) Object.DestroyImmediate(expected);
        }
    }

    /// <summary>按 W16 实测剑路写入伤害事件，保留追踪和音效事件。帧号按素材每秒六十帧计算。</summary>
    private static void SetBladeWindows(AnimationClip clip)
    {
        int[] frames = clip.name switch
        {
            "SingleAttack_ShoulderRecovery" => new[] { 15, 24 },
            "Combo_Attack_01_01_AttackGrip" => new[] { 14, 23 },
            "Combo_Attack_01_All_ShoulderRecovery" => new[] { 15, 24, 50, 61, 95, 105, 132, 143, 164, 171 },
            "Combo_Attack_02_All_ShoulderRecovery" => new[] { 6, 34, 69, 80, 102, 117, 172, 182 },
            "Combo_Attack_03_All_ShoulderRecovery" => new[] { 13, 23, 48, 60, 87, 96, 124, 140 },
            "Combo_Attack_04_All_ShoulderRecovery" => new[] { 5, 23, 62, 88, 119, 140, 221, 235 },
            "Run_Attack_01_ShoulderRecovery" => new[] { 23, 30 },
            "Attack_Up_ShoulderRecovery" => new[] { 9, 20 },
            "Attack_Up_Air_To_Air_AttackGrip" => new[] { 9, 20 },
            "Attack_Up_Floor_To_Air_AttackGrip" => new[] { 10, 20 },
            "Combo_Attack_Air_All_AttackGrip" => new[] { 12, 22, 48, 60, 98, 113, 148, 173 },
            "Dash_Air_Attack_AttackGrip" => new[] { 11, 21 },
            "Attack_Air_to_Floor_02_Start_AttackGrip" => new[] { 23 },
            "Attack_Air_to_Floor_03_Start_AttackGrip" => new[] { 20 },
            "Attack_Air_to_Floor_03_Loop_AttackGrip" => new[] { 5, 9 },
            "Tornado_Attack_Start_AttackGrip" => new[] { 6 },
            "Tornado_Attack_Air_Start_AttackGrip" => new[] { 6 },
            "Tornado_Attack_Loop_AttackGrip" => new[] { 2, 20 },
            "Tornado_Attack_Air_Loop_AttackGrip" => new[] { 2, 20 },
            "Tornado_Attack_End_ShoulderRecovery" => new[] { 3, 19 },
            "Tornado_Attack_Air_End_AttackGrip" => new[] { 2, 19 },
            _ => null
        };
        if (frames == null) return;
        var events = AnimationUtility.GetAnimationEvents(clip).Where(e =>
            e.functionName != "OpenGreatswordWindow" && e.functionName != "WeaponDisable").ToList();
        if (clip.name == "Combo_Attack_04_All_ShoulderRecovery")
            foreach (var instruction in events)
                if (instruction.functionName == "AimGreatswordComboStrike" && instruction.time > .9f && instruction.time < 1.2f)
                    instruction.time = 57f / 60f;
        // 两招在起手末尾向下挥剑时开窗，落地片段保留原有爆火时机。下劈三翻转回举时短暂关窗。
        bool closesFirst = clip.name == "Attack_Air_to_Floor_03_Loop_AttackGrip";
        for (int i = 0; i < frames.Length; i++)
        {
            // 旋风起手接循环、第四刀接砸地时，同一个目标只结算一次。
            bool resume = clip.name is "Attack_Air_to_Floor_02_Start_AttackGrip" or "Attack_Air_to_Floor_03_Start_AttackGrip" ||
                (i == 1 && closesFirst) ||
                (i == 0 && clip.name.Contains("Tornado") && clip.name.Contains("Loop")) ||
                (i == 8 && clip.name == "Combo_Attack_01_All_ShoulderRecovery");
            events.Add(new AnimationEvent
            {
                time = frames[i] / 60f,
                functionName = (i % 2 == 0) != closesFirst ? "OpenGreatswordWindow" : "WeaponDisable",
                intParameter = resume ? 3 : 0
            });
        }
        AnimationUtility.SetAnimationEvents(clip, events.OrderBy(e => e.time).ToArray());
    }

    /// <summary>保存试验剪辑，重新生成时保留已有资产 GUID。</summary>
    private static void SaveClip(AnimationClip clip, string path)
    {
        SetBladeWindows(clip);
        var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (existing == null)
        {
            // CreateAsset 会把名称改成文件名；保留运行时识别收势所需的片段名称。
            string clipName = clip.name;
            AssetDatabase.CreateAsset(clip, path);
            clip.name = clipName;
            EditorUtility.SetDirty(clip);
        }
        else { EditorUtility.CopySerialized(clip, existing); EditorUtility.SetDirty(existing); }
    }
}
