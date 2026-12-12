using System;
using System.Collections;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>在 Unity Play 模式依次运行两套 B5 验收场景，检查实际动作和行为切换。</summary>
[InitializeOnLoad]
public static class EnemyB5CombatPlayCheck
{
    /// <summary>在进入和退出播放时记录本次检查是否成功。</summary>
    private const string SessionKey = "EnemyB5CombatPlayCheck";

    /// <summary>每次编辑器更新推进一次的实战步骤。</summary>
    private static IEnumerator steps;

    /// <summary>记录播放期间的第一个异常，供检查结束时报告。</summary>
    private static string error;

    /// <summary>在脚本重载后继续接收本次播放验证的状态变化。</summary>
    static EnemyB5CombatPlayCheck() => EditorApplication.playModeStateChanged += OnMode;

    /// <summary>从用户当前打开的 B5 启动同一收剑入口的实际播放检查，不保存或重新加载场景。</summary>
    [MenuItem("Tools/Enemy/运行 B5 收剑覆盖与下劈落地检查")]
    public static void RunRecoveryAndLandingChecks()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode ||
            SceneManager.GetActiveScene().path != "Assets/Scenes/Tests/GreatswordB5.unity")
        {
            Debug.LogWarning("请在编辑模式打开 GreatswordB5；检查不会保存当前场景。");
            return;
        }
        System.IO.File.WriteAllText("Logs/GreatswordRecoveryCheckSession.txt",
            $"{DateTime.Now:O} 菜单启动 {GreatswordRecoveryPreview.Revision}\n项目={Application.dataPath}\n");
        StartGreatswordPlay(12);
    }

    /// <summary>逐个调用收剑面板的实际按钮，保存完整播放的姿势、伤害和刚体轨迹。</summary>
    private static IEnumerator CheckRecoveryAndLanding()
    {
        string evidence = "Logs/Greatsword-" + DateTime.Now.ToString("HHmmss");
        System.IO.Directory.CreateDirectory(evidence);
        var report = new System.Text.StringBuilder($"实际 Play 检查 {DateTime.Now:O} {GreatswordRecoveryPreview.Revision}\n画面与逐帧数据={evidence}\n");
        void SaveReport() => System.IO.File.WriteAllText("Logs/GreatswordRecoveryLandingPlay.txt", report.ToString());
        SaveReport();
        bool previousBackground = Application.runInBackground;
        float previousCaptureDelta = Time.captureDeltaTime;
        Application.runInBackground = true;
        Time.captureDeltaTime = Time.fixedDeltaTime;
        try
        {
            var panel = Object.FindAnyObjectByType<EnemyCombatB4Panel>();
            var sword = panel.Sword;
            var animator = sword.animator;
            var model = sword.PlayerModel.transform;
            var body = sword.GetComponent<Rigidbody>();
            var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            var middle = animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
            var middleTip = animator.GetBoneTransform(HumanBodyBones.RightMiddleDistal);
            var chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            var blade = sword.Actor.weaponManager.WeaponHandleRight.GetComponentInChildren<BoxCollider>();
            var visible = blade.GetComponentInChildren<GreatswordShoulderCarry>().transform;
            var swordBounds = visible.GetComponent<MeshFilter>().sharedMesh.bounds;
            var localTip = new Vector3(swordBounds.center.x, swordBounds.min.y, swordBounds.center.z);
            var localGrip = new Vector3(swordBounds.center.x, Mathf.Lerp(swordBounds.min.y, swordBounds.max.y, .895f), swordBounds.center.z);
            var target = panel.player.battleManager.GetComponent<CapsuleCollider>();
            Vector3 originalBladeCenter = blade.center;
            var player = panel.player.transform;
            sword.GetComponent<GreatswordCombatBrain>().SetAutomatic(false);
            foreach (object step in Until(() => sword.IsReadyForMove && panel.player.actorController.IsInGroundState(),
                "双方完成开场")) yield return step;

            var cases = new System.Collections.Generic.List<(string Id, float Distance, string Mode)>
            {
                ("Combo_Attack_01_01", 1.1f, "站定"),
                ("Combo_Attack_01_Two", 1.1f, "站定"),
                ("Attack_Up", 1.1f, "站定"),
                (GreatswordDecisionTree.AirUppercut, 1.1f, "站定"),
                ("Combo_Attack_04_All", 2.2f, "站定"),
                ("Combo_Attack_01_All", .82f, "站定"),
                ("Run_Attack_01", 2.6f, "站定")
            };
            foreach (string id in new[] { "Attack_Air_to_Floor_01", "Attack_Air_to_Floor_02", GreatswordDecisionTree.LeapingDiveThree })
                cases.AddRange(new[] { (id, .82f, "站定"), (id, 1.1f, "站定"), (id, 2.2f, "站定"),
                    (id, 2.2f, "侧移"), (id, 2.2f, "隔墙"), (id, 4f, "站定") });

            foreach (string id in new[] { "Attack_Air_to_Floor_01", "Attack_Air_to_Floor_02", GreatswordDecisionTree.LeapingDiveThree })
                cases.Add((id, 1.1f, "原控制器"));

            bool failed = false;
            foreach (var (id, distance, mode) in cases)
            {
                // 相邻用例站位相同时，等面板实际应用摆位，避免原按钮拒绝尚在排队的请求。
                float afterPlacement = Time.fixedTime + Time.fixedDeltaTime;
                foreach (object step in PlaceForLongAirCheck(panel, sword, new Vector3(0f, 0f, distance))) yield return step;
                foreach (object step in Until(() => Time.fixedTime >= afterPlacement, "面板完成本次摆位")) yield return step;
                panel.wall.SetActive(mode == "隔墙");
                float hp = panel.player.stateManager.HP;
                bool original = mode == "原控制器";
                if (original && panel.RecoveryPreview.Active)
                {
                    panel.RecoveryPreview.Dispose();
                    // 恢复原控制器后先让原 Ground 状态执行入场回调，否则同帧提交的起跳计划会被清除。
                    float resumed = Time.fixedTime + 2f * Time.fixedDeltaTime;
                    foreach (object step in Until(() => Time.fixedTime >= resumed && sword.IsReadyForMove &&
                        !animator.IsInTransition(0), "原控制器恢复地面待机")) yield return step;
                }
                string request = original ? panel.RequestAirPreview(id).ToString() : panel.RecoveryPreview.Play(id);
                report.AppendLine($"{id} {mode} {distance:F2}m 实际起点={body.position:F3}，玩家={player.position:F3}，请求={request}");

                string prefix = $"{evidence}/{id}-{distance:F2}-{mode}";
                var rows = new System.Text.StringBuilder("t,clip,clipTime,next,nextTime,mix,ground,window,hp,bodyX,bodyY,bodyZ,playerX,playerY,playerZ,hipsX,hipsY,hipsZ,yaw,facing,tipX,tipY,tipZ,faceX,faceY,faceZ,tipToPlayer,faceToPlayer,rawHandStep,bladeParentStep,finalHandStep,tipStep,faceStep,worldStep,boxX,boxY,boxZ,boxWidth,boxLength,boxThickness,boxToPlayer,clearPath,tipWorldX,tipWorldY,tipWorldZ,palmGripGap,centerY,torsoUpX,torsoUpY,torsoUpZ,torsoQX,torsoQY,torsoQZ,torsoQW\n");
                var played = new System.Collections.Generic.HashSet<string>();
                bool dive = GreatswordDecisionTree.IsLeapingDive(id);
                bool leftGround = false, steppedAside = false;
                int capture = 0, lastFrame = -1;
                string previousClip = null;
                Vector3 start = body.position, apex = start, last = start, hipsAtApex = Vector3.zero;
                Vector3? landed = null;
                float descentPath = 0f, modelDrift = 0f, slide = 0f, closestBox = float.PositiveInfinity;
                float maxGripPositionError = 0f, maxGripRotationError = 0f;
                Quaternion previousHand = hand.localRotation, previousBlade = blade.transform.localRotation;
                Quaternion previousFinalHand = hand.localRotation, previousSword = Quaternion.Inverse(model.rotation) * visible.rotation;
                float started = Time.time;
                float uppercutAtPeak = -1f, thirdMaximumStep = 0f, clipHp = hp;
                float recoveryStep = 0f, finalCutAngle = 0f;
                float previousTorsoPitch = 0f, previousBladePitch = 0f, torsoRoll = 0f, bladeRoll = 0f;
                float closestStrikeAngle = 90f, maxThirdGap = 0f, thirdDamage = 0f;
                float openBladeAngle = -1f, hitBladeAngle = -1f, diveBladeLength = 0f;
                float foldedMaxAngle = -1f, raisedMinAngle = 90f;
                float flattenTipStep = 0f, flattenTorsoStep = 0f, flattenWristStep = 0f;
                Vector3? firstFollowThroughTip = null, lastFollowThroughTip = null;
                float minTipX = float.PositiveInfinity, maxTipX = float.NegativeInfinity;
                foreach (object step in Until(() => sword.IsReadyForMove && !animator.IsInTransition(0), id + " 完整播放"))
                {
                    if (lastFrame == Time.frameCount) { yield return step; continue; }
                    lastFrame = Time.frameCount;
                    var current = animator.GetCurrentAnimatorClipInfo(0).FirstOrDefault().clip;
                    var next = animator.IsInTransition(0) ? animator.GetNextAnimatorClipInfo(0).FirstOrDefault().clip : null;
                    string clip = current != null ? current.name : "";
                    string nextName = next != null ? next.name : "";
                    foreach (var active in new[] { current, next })
                        if (active != null && played.Add(active.name))
                            report.AppendLine("实际片段=" + AssetDatabase.GetAssetPath(active));
                    float time = current != null ? animator.GetCurrentAnimatorStateInfo(0).normalizedTime * current.length : 0f;
                    float nextTime = next != null ? animator.GetNextAnimatorStateInfo(0).normalizedTime * next.length : 0f;
                    float blend = next != null ? animator.GetAnimatorTransitionInfo(0).normalizedTime : 0f;
                    bool ground = animator.GetBool("IsGround");
                    Vector3 position = body.position;
                    Vector3 hipLocal = model.InverseTransformPoint(hips.position);
                    if (!ground)
                    {
                        if (!leftGround || position.y >= apex.y - .0001f)
                        {
                            apex = position;
                            hipsAtApex = hipLocal;
                            descentPath = 0f;
                            modelDrift = 0f;
                        }
                        else
                        {
                            descentPath += Vector3.ProjectOnPlane(position - last, Vector3.up).magnitude;
                            modelDrift = Mathf.Max(modelDrift, Vector3.ProjectOnPlane(hipLocal - hipsAtApex, Vector3.up).magnitude);
                        }
                        leftGround = true;
                    }
                    else if (leftGround)
                    {
                        if (!landed.HasValue)
                            descentPath += Vector3.ProjectOnPlane(position - last, Vector3.up).magnitude;
                        landed ??= position;
                        slide = Mathf.Max(slide, Vector3.ProjectOnPlane(position - landed.Value, Vector3.up).magnitude);
                    }
                    last = position;
                    if (mode == "侧移" && leftGround && !steppedAside)
                    {
                        panel.PositionPlayer(new Vector3(2.5f, 0f, distance));
                        steppedAside = true;
                    }

                    Quaternion swordLocal = Quaternion.Inverse(model.rotation) * visible.rotation;
                    Quaternion finalHand = hand.localRotation;
                    Quaternion animatedBlade = panel.RecoveryPreview.AnimatedBladeRotation;
                    maxGripPositionError = Mathf.Max(maxGripPositionError, panel.RecoveryPreview.AttackGripPositionError);
                    maxGripRotationError = Mathf.Max(maxGripRotationError, panel.RecoveryPreview.AttackGripRotationError);
                    panel.RecoveryPreview.RestoreWrist();
                    Quaternion animatedHand = hand.localRotation;
                    panel.RecoveryPreview.ApplyWrist();
                    Vector3 tip = swordLocal * Vector3.down;
                    Vector3 face = swordLocal * Vector3.forward;
                    Vector3 tipWorld = visible.TransformPoint(localTip);
                    float gripGap = Vector3.Distance((middle.position + middleTip.position) * .5f, visible.TransformPoint(localGrip));
                    Vector3 torsoUp = model.InverseTransformDirection((chest.position - hips.position).normalized);
                    Quaternion torso = Quaternion.Inverse(model.rotation) * chest.rotation;
                    Vector3 toward = (target.bounds.center - visible.position).normalized;
                    Vector3 center = blade.transform.TransformPoint(blade.center);
                    Vector3 targetAxis = target.ClosestPoint(center);
                    float gap = blade.enabled ? Vector3.Distance(targetAxis, blade.ClosestPoint(targetAxis)) : -1f;
                    if (blade.enabled && Physics.ComputePenetration(blade, blade.transform.position, blade.transform.rotation,
                        target, target.transform.position, target.transform.rotation, out _, out _)) gap = 0f;
                    if (blade.enabled) closestBox = Mathf.Min(closestBox, gap);
                    float facing = Vector3.Angle(model.forward, Vector3.ProjectOnPlane(player.position - position, Vector3.up));
                    var dimensions = blade.size;
                    rows.AppendLine(FormattableString.Invariant($"{Time.time - started:F4},{clip},{time:F4},{nextName},{nextTime:F4},{blend:F3},{ground},{blade.enabled},{panel.player.stateManager.HP:F0},{position.x:F4},{position.y:F4},{position.z:F4},{player.position.x:F4},{player.position.y:F4},{player.position.z:F4},{hipLocal.x:F4},{hipLocal.y:F4},{hipLocal.z:F4},{model.eulerAngles.y:F2},{facing:F2},{tip.x:F4},{tip.y:F4},{tip.z:F4},{face.x:F4},{face.y:F4},{face.z:F4},{Vector3.Angle(-visible.up, toward):F2},{Vector3.Angle(visible.forward, toward):F2},{Quaternion.Angle(previousHand, animatedHand):F2},{Quaternion.Angle(previousBlade, animatedBlade):F2},{Quaternion.Angle(previousFinalHand, finalHand):F2},{Vector3.Angle(previousSword * Vector3.down, tip):F2},{Vector3.Angle(previousSword * Vector3.forward, face):F2},{Quaternion.Angle(previousSword, swordLocal):F2},{center.x:F4},{center.y:F4},{center.z:F4},{dimensions.x:F4},{dimensions.y:F4},{dimensions.z:F4},{gap:F4},{sword.Actor.battleManager.HasClearAttackPath(player)},{tipWorld.x:F4},{tipWorld.y:F4},{tipWorld.z:F4},{gripGap:F4},{blade.center.y:F4},{torsoUp.x:F4},{torsoUp.y:F4},{torsoUp.z:F4},{torso.x:F5},{torso.y:F5},{torso.z:F5},{torso.w:F5}"));
                    previousHand = animatedHand;
                    previousBlade = animatedBlade;

                    float torsoPitch = Mathf.Atan2(torsoUp.z, torsoUp.y) * Mathf.Rad2Deg;
                    float bladePitch = Mathf.Atan2(tip.z, tip.y) * Mathf.Rad2Deg;
                    bool diveThreeRoll = !original && clip.StartsWith(GreatswordDecisionTree.LeapingDiveThree) &&
                        (clip.Contains("_Start") && time >= .34f || clip.Contains("_Loop"));
                    if (diveThreeRoll)
                    {
                        torsoRoll += Mathf.DeltaAngle(previousTorsoPitch, torsoPitch);
                        bladeRoll += Mathf.DeltaAngle(previousBladePitch, bladePitch);
                    }
                    if (!original && id == "Attack_Air_to_Floor_02" && clip.StartsWith(id) &&
                        clip.Contains("_Start") && time >= .119f && time <= .401f)
                    {
                        flattenTipStep = Mathf.Max(flattenTipStep, Vector3.Angle(previousSword * Vector3.down, tip));
                        flattenTorsoStep = Mathf.Max(flattenTorsoStep, Mathf.Abs(Mathf.DeltaAngle(previousTorsoPitch, torsoPitch)));
                        flattenWristStep = Mathf.Max(flattenWristStep, Quaternion.Angle(previousFinalHand, finalHand));
                    }
                    previousFinalHand = finalHand;
                    previousTorsoPitch = torsoPitch;
                    previousBladePitch = bladePitch;
                    if (id == "Combo_Attack_04_All" && clip.StartsWith(id) && time >= 1.84f && time <= 3.32f)
                        maxThirdGap = Mathf.Max(maxThirdGap, gripGap);
                    if (!original && id == "Attack_Air_to_Floor_02" && clip.StartsWith(id))
                    {
                        float angle = Mathf.Asin(Mathf.Abs(tip.y)) * Mathf.Rad2Deg;
                        bool diveStartClip = clip.Contains("_Start");
                        if (diveStartClip && time >= .099f && time <= .121f)
                            raisedMinAngle = Mathf.Min(raisedMinAngle, angle);
                        if ((diveStartClip && time >= .359f) || clip.Contains("_Loop"))
                            foldedMaxAngle = Mathf.Max(foldedMaxAngle, angle);
                        if (clip.Contains("_End") && blade.enabled)
                        {
                            closestStrikeAngle = Mathf.Min(closestStrikeAngle, angle);
                            openBladeAngle = Mathf.Max(openBladeAngle, angle);
                            diveBladeLength = Mathf.Max(diveBladeLength, blade.size.y);
                            if (panel.player.stateManager.HP < clipHp) hitBladeAngle = angle;
                        }
                    }
                    if (panel.player.stateManager.HP < clipHp)
                    {
                        report.AppendLine($"实际扣血片段={clip} t={time:F3}s 扣除 {clipHp - panel.player.stateManager.HP:F0} HP");
                        if (id == "Combo_Attack_04_All" && clip.StartsWith(id) && time >= 1.95f && time <= 2.15f)
                            thirdDamage += clipHp - panel.player.stateManager.HP;
                        clipHp = panel.player.stateManager.HP;
                    }
                    if (blade.enabled && clip.StartsWith(id) && time >= .318f && time <= .3334f &&
                        (id is "Attack_Up" or GreatswordDecisionTree.AirUppercut))
                        uppercutAtPeak = Mathf.Max(uppercutAtPeak, tip.y);
                    if (id == "Combo_Attack_04_All" && clip.StartsWith(id) && time >= 2.06f && time <= 3.46f)
                        thirdMaximumStep = Mathf.Max(thirdMaximumStep, Vector3.Angle(previousSword * Vector3.down, tip));

                    if (!original)
                    {
                        bool changesRecovery = id switch
                        {
                            "Run_Attack_01" => clip.StartsWith(id) && time >= .56f && time <= 1.62f,
                            "Attack_Up" => clip.StartsWith(id) && time >= .36f && time <= 1.52f,
                            GreatswordDecisionTree.AirUppercut => nextName.StartsWith(GreatswordDecisionTree.LeapingDiveThree) ||
                                clip.StartsWith(GreatswordDecisionTree.LeapingDiveThree) && (!clip.Contains("_End") || time <= .06f),
                            "Attack_Air_to_Floor_02" => clip.StartsWith(id) &&
                                (clip.Contains("_Loop") && time >= .15f || clip.Contains("_End") && time <= .0651f),
                            _ => false
                        };
                        if (changesRecovery)
                            recoveryStep = Mathf.Max(recoveryStep, Quaternion.Angle(previousSword, swordLocal));
                        if (id == "Combo_Attack_01_All" && clip.StartsWith(id) && blade.enabled && time >= 2.799f && time <= 2.841f)
                            finalCutAngle = Mathf.Max(finalCutAngle, Mathf.Asin(Mathf.Abs(tip.y)) * Mathf.Rad2Deg);
                        if (id == "Attack_Air_to_Floor_01" && mode == "站定" && distance < .9f &&
                            clip.StartsWith(id) && clip.Contains("_End") && time >= .2849f && time <= .5651f)
                        {
                            firstFollowThroughTip ??= tipWorld;
                            lastFollowThroughTip = tipWorld;
                            minTipX = Mathf.Min(minTipX, tipWorld.x);
                            maxTipX = Mathf.Max(maxTipX, tipWorld.x);
                        }
                    }
                    previousSword = swordLocal;

                    if (clip != previousClip) { previousClip = clip; capture = 0; }
                    var times = RecoveryCaptureTimes(id, clip, mode, distance);
                    if (capture < times.Length && time >= times[capture])
                    {
                        GreatswordBossAppearance.CaptureShoulderPreview(model,
                            $"{prefix}-{clip}-{capture:D2}-t{time:F3}.png", new Vector3(4f, 1.3f, 5f),
                            dive ? 2.55f : 1.8f, dive ? new Vector3(0f, 1.35f, distance * .35f) : null);
                        capture++;
                    }
                    yield return step;
                }
                System.IO.File.WriteAllText(prefix + ".csv", rows.ToString());
                float damage = hp - panel.player.stateManager.HP;
                if (landed is Vector3 landing)
                    slide = Mathf.Max(slide, Vector3.ProjectOnPlane(body.position - landing, Vector3.up).magnitude);
                Vector3 descent = (landed ?? body.position) - apex;
                report.AppendLine($"伤害={damage:F0} HP，实际开窗攻击盒最近距离={closestBox:F4}m，协同误差={maxGripPositionError:F6}m/{maxGripRotationError:F3}°");
                if (leftGround)
                    report.AppendLine($"最高点={apex:F3}，首次接地={landed}，下降刚体 ΔXYZ={descent:F4}m，下降水平路程={descentPath:F4}m，骨盆相对模型水平变化峰值={modelDrift:F4}m，接地后水平变化={slide:F4}m");
                bool sawRequested = played.Any(name => name.StartsWith(id == "Combo_Attack_01_Two" ? "Combo_Attack_01_01" :
                    id == "Combo_Attack_01_01" ? "SingleAttack" : id, StringComparison.Ordinal));
                bool continued = id != "Combo_Attack_01_Two" || played.Contains("Combo_Attack_01_02_ShoulderRecovery");
                continued &= id != GreatswordDecisionTree.AirUppercut || played.Any(name => name.StartsWith(GreatswordDecisionTree.LeapingDiveThree));
                bool success = sawRequested && continued && maxGripRotationError <= .15f && maxGripPositionError <= .001f;
                if (dive)
                    success &= landed.HasValue && slide <= .04f && ((damage > 0f) == (mode is "站定" or "原控制器"));
                if (id == "Run_Attack_01") success &= damage == 20f;
                if (id == "Combo_Attack_01_Two") success &= damage == 40f;
                if (id == "Combo_Attack_01_All") success &= damage > 0f;
                if (dive) success &= Mathf.Abs(descent.x) < .03f;
                if (dive && mode == "站定" && distance == 4f) success &= landed?.z >= 2f;
                if (dive && distance <= 1.1f && mode == "站定") success &= descentPath <= .15f;
                if (id is "Attack_Up" or GreatswordDecisionTree.AirUppercut)
                {
                    report.AppendLine($"有效上挑末段刀尖距竖直向上 {Mathf.Acos(Mathf.Clamp(uppercutAtPeak, -1f, 1f)) * Mathf.Rad2Deg:F2}°");
                    success &= uppercutAtPeak >= .94f && damage >= 20f;
                }
                if (id == "Combo_Attack_04_All")
                {
                    report.AppendLine($"第三刀挥砍末段至下一刀前摇，20ms 采样刀尖最大转角={thirdMaximumStep:F2}°");
                    report.AppendLine($"第三刀扣血={thirdDamage:F0} HP；1.84–3.32 秒握柄距右手围握中心最大={maxThirdGap:F3}m");
                    success &= thirdMaximumStep is > 0f and < 15f && thirdDamage == 20f && maxThirdGap < .055f;
                }
                if (!original)
                {
                    float stepLimit = id switch
                    {
                        "Run_Attack_01" => 40f,
                        "Attack_Up" => 8f,
                        "Attack_Air_to_Floor_02" => 22f,
                        _ => float.PositiveInfinity
                    };
                    if (float.IsFinite(stepLimit))
                    {
                        report.AppendLine($"指定衔接段每 20 毫秒最大转角={recoveryStep:F2}°");
                        success &= recoveryStep is > 0f && recoveryStep <= stepLimit;
                    }
                    if (id == "Combo_Attack_01_All")
                    {
                        report.AppendLine($"末刀后段有效窗口刀身与地面最大夹角={finalCutAngle:F2}°");
                        success &= finalCutAngle is > 0f and <= 15f;
                    }
                    if (id is GreatswordDecisionTree.AirUppercut or GreatswordDecisionTree.LeapingDiveThree)
                    {
                        report.AppendLine($"下劈三翻身累计俯仰：胸部={torsoRoll:F1}°，刀尖={bladeRoll:F1}°");
                        success &= torsoRoll > 300f && bladeRoll > 260f && Mathf.Abs(torsoRoll - bladeRoll) < 85f;
                    }
                    if (id == "Attack_Air_to_Floor_02")
                    {
                        report.AppendLine($"开窗夹角={closestStrikeAngle:F2}°–{openBladeAngle:F2}°；扣血采样夹角={hitBladeAngle:F2}°；判定段长度={diveBladeLength:F3}m");
                        report.AppendLine($"举剑夹角最小={raisedMinAngle:F2}°；蜷身至下落结束夹角最大={foldedMaxAngle:F2}°");
                        report.AppendLine($"起手 0.12–0.40 秒每 20 毫秒最大转角：刀尖={flattenTipStep:F2}°，胸至骨盆轴={flattenTorsoStep:F2}°，右手相对前臂={flattenWristStep:F2}°");
                        success &= flattenTipStep is > 0f and <= 9f && flattenTorsoStep is > 0f and <= 14f && flattenWristStep is > 0f and <= 55f &&
                            raisedMinAngle >= 80f && foldedMaxAngle is >= 0f and <= 12f &&
                            openBladeAngle is >= 0f and <= 18f &&
                            Mathf.Abs(diveBladeLength - blade.size.y * .35f) < .002f &&
                            (blade.center - originalBladeCenter).sqrMagnitude < .000001f;
                        if (mode == "站定") success &= hitBladeAngle is >= 0f and <= 18f;
                    }
                    if (firstFollowThroughTip is Vector3 firstTip && lastFollowThroughTip is Vector3 lastTip)
                    {
                        float sideTravel = maxTipX - minTipX;
                        float lift = lastTip.y - firstTip.y;
                        report.AppendLine($"下劈一关窗后刀尖左右跨度={sideTravel:F3}m，抬高={lift:F3}m");
                        success &= sideTravel < .15f && lift > .40f;
                    }
                }
                if (!success) { report.AppendLine("FAIL：本次实际播放、衔接、落地、方向或命中与预期不符。"); failed = true; }
                SaveReport();
            }
            if (failed) throw new InvalidOperationException("实际播放检查有失败项，详见 GreatswordRecoveryLandingPlay.txt。");
            report.AppendLine("PASS：实际副本、连续出招、奔袭命中以及三种下劈的落地和命中验证完成。");
        }
        finally
        {
            Time.captureDeltaTime = previousCaptureDelta;
            Application.runInBackground = previousBackground;
            SaveReport();
        }
    }

    /// <summary>为反馈涉及的连续动作记录离屏画面；下劈使用固定世界视角观察身体位移。</summary>
    private static float[] RecoveryCaptureTimes(string id, string clip, string mode, float distance)
    {
        if (mode != "站定") return Array.Empty<float>();
        if (id == "Combo_Attack_01_Two")
            return clip.StartsWith("Combo_Attack_01_01") ? new[] { .12f, .22f, .27f, .31f, .35f, .42f, .46f, .48f, .50f, .52f, .54f } :
                clip.StartsWith("Combo_Attack_01_02") ? new[] { .08f, .20f, .31f, .46f } : Array.Empty<float>();
        if (id == GreatswordDecisionTree.AirUppercut && clip.StartsWith(GreatswordDecisionTree.LeapingDiveThree))
            return clip.Contains("_End") ? new[] { .03f, .07f, .11f, .18f, .28f } :
                clip.Contains("_Loop") ? new[] { .08f, .11f, .13f, .15f, .17f, .19f } : new[] { .20f, .30f, .34f, .36f, .38f, .40f };
        if (!clip.StartsWith(id)) return Array.Empty<float>();
        if (id == "Combo_Attack_04_All") return new[] { 1.72f, 1.79f, 1.85f, 1.91f, 1.96f, 1.99f, 2.02f, 2.06f, 2.11f, 2.16f, 2.23f, 2.31f, 2.42f, 2.56f, 2.80f, 3.06f, 3.30f, 3.46f };
        if (id == "Combo_Attack_01_All") return new[] { 2.06f, 2.16f, 2.23f, 2.28f, 2.32f, 2.34f, 2.36f, 2.38f, 2.44f, 2.50f, 2.72f, 3.22f, 3.9f };
        if (id == "Run_Attack_01") return new[] { .12f, .30f, .41f, .44f, .46f, .48f, .50f, .54f, .60f, .70f, .90f, 1.15f, 1.60f };
        if (id == "Attack_Up")
            return new[] { .12f, .22f, .32f, .38f, .46f, .54f, .66f, .78f, .90f, 1.10f, 1.50f };
        if (id == GreatswordDecisionTree.AirUppercut)
            return new[] { .22f, .32f, .50f, .68f, .80f, .84f, .86f, .88f, .90f, .92f };
        if (id == "Attack_Air_to_Floor_02" && distance < .9f && clip.Contains("_Start"))
            return new[] { .10f, .14f, .20f, .24f, .28f, .32f, .36f, .38f, .40f, .42f, .46f };
        if (GreatswordDecisionTree.IsLeapingDive(id) && (distance < .9f || Mathf.Abs(distance - 2.2f) < .01f))
            return clip.Contains("_End") ? new[] { .02f, .08f, .15f, .22f, .27f, .31f, .37f, .45f, .55f } : new[] { .05f, .12f, .18f, .24f, .30f, .33f };
        return Array.Empty<float>();
    }


    /// <summary>后台批处理入口。打开大剑兵 B5 场景并开始播放。</summary>
    public static void Run()
    {
        GreatswordB5Check.Run();
        GolemB5Check.Run();
        StartGreatswordPlay(1);
    }

    /// <summary>后台只运行三种跃劈的位移、刀身中点和命中检查。</summary>
    public static void RunLeapingDiveChecks()
    {
        GreatswordB5Check.Run();
        StartGreatswordPlay(3);
    }

    /// <summary>在当前编辑器验证远距离跳攻。交互模式从已保存的 B5 场景发起。</summary>
    [MenuItem("Tools/Enemy/运行 B5 远距离空中攻击测试")]
    public static void RunLongAirApproachChecks()
    {
        if (!Application.isBatchMode &&
            (EditorApplication.isPlayingOrWillChangePlaymode ||
                SceneManager.GetActiveScene().path != "Assets/Scenes/Tests/GreatswordB5.unity" ||
                SceneManager.GetActiveScene().isDirty))
        {
            Debug.LogWarning("请在编辑模式打开并保存 GreatswordB5 场景，再运行远距离空中攻击测试。");
            return;
        }

        GreatswordB5Check.Run();
        StartGreatswordPlay(4);
    }

    /// <summary>在当前 B5 场景检查玩家身体碰撞。测试结束后返回编辑模式。</summary>
    [MenuItem("Tools/Enemy/运行 B5 身体碰撞测试")]
    public static void RunBodyContactChecks()
    {
        var scene = SceneManager.GetActiveScene();
        if (!Application.isBatchMode && (EditorApplication.isPlayingOrWillChangePlaymode || scene.isDirty ||
            (scene.path != "Assets/Scenes/Tests/GreatswordB5.unity" && scene.path != "Assets/Scenes/Tests/GolemB5.unity")))
        {
            Debug.LogWarning("请在编辑模式打开并保存 GreatswordB5 或 GolemB5 场景，再运行身体碰撞测试。");
            return;
        }

        StartGreatswordPlay(5);
    }

    /// <summary>在当前大剑兵 B5 场景中检查半血强化，测试结束后返回编辑模式。</summary>
    [MenuItem("Tools/Enemy/运行 B5 半血强化测试")]
    public static void RunEnrageChecks()
    {
        if (!Application.isBatchMode &&
            (EditorApplication.isPlayingOrWillChangePlaymode ||
                SceneManager.GetActiveScene().path != "Assets/Scenes/Tests/GreatswordB5.unity" ||
                SceneManager.GetActiveScene().isDirty))
        {
            Debug.LogWarning("请在编辑模式打开并保存 GreatswordB5 场景，再运行半血强化测试。");
            return;
        }

        GreatswordB5Check.Run();
        StartGreatswordPlay(6);
    }

    /// <summary>在当前 B5 场景检查两段连斩重新瞄准和短侧闪。</summary>
    [MenuItem("Tools/Enemy/运行 B5 连斩和侧闪测试")]
    public static void RunComboAndSidestepChecks()
    {
        var scene = SceneManager.GetActiveScene();
        if (!Application.isBatchMode && (EditorApplication.isPlayingOrWillChangePlaymode || scene.isDirty ||
            scene.path != "Assets/Scenes/Tests/GreatswordB5.unity"))
        {
            Debug.LogWarning("请在编辑模式打开并保存 GreatswordB5，再运行连斩和侧闪测试。");
            return;
        }

        StartGreatswordPlay(7);
    }

    /// <summary>在大剑兵 B5 中逐个验证空中上挑接三种下劈。</summary>
    [MenuItem("Tools/Enemy/运行 B5 上挑接下劈测试")]
    public static void RunUppercutDiveChecks()
    {
        var scene = SceneManager.GetActiveScene();
        if (!Application.isBatchMode && (EditorApplication.isPlayingOrWillChangePlaymode || scene.isDirty ||
            scene.path != "Assets/Scenes/Tests/GreatswordB5.unity"))
        {
            Debug.LogWarning("请在编辑模式打开并保存 GreatswordB5，再运行上挑接下劈测试。");
            return;
        }

        StartGreatswordPlay(8);
    }

    /// <summary>运行整套连招的站定、左右、斜向和绕行测试。</summary>
    [MenuItem("Tools/Enemy/运行 B5 完整连招追踪测试")]
    public static void RunCompleteComboTrackingChecks() => BeginComboTracking(false);

    /// <summary>确认场景已保存后启动完整检查或慢走演示。</summary>
    private static void BeginComboTracking(bool slowWalk)
    {
        var scene = SceneManager.GetActiveScene();
        if (!Application.isBatchMode && (EditorApplication.isPlayingOrWillChangePlaymode || scene.isDirty ||
            scene.path != "Assets/Scenes/Tests/GreatswordB5.unity"))
        {
            Debug.LogWarning("请在编辑模式打开并保存 GreatswordB5，再运行完整连招追踪测试。");
            return;
        }
        StartGreatswordPlay(slowWalk ? 10 : 9);
    }

    /// <summary>从菜单播放带屏幕说明的连招追踪演示。</summary>
    [MenuItem("Tools/Enemy/演示 B5 连段追踪（玩家慢走）")]
    public static void ShowComboTrackingDemo() => BeginComboTracking(true);

    /// <summary>在批处理模式打开大剑兵 B5 场景，并记录进入播放后要执行的检查。</summary>
    private static void StartGreatswordPlay(int mode)
    {
        if (Application.isBatchMode)
            EditorSceneManager.OpenScene("Assets/Scenes/Tests/GreatswordB5.unity");

        SessionState.SetInt(SessionKey, mode);
        EditorApplication.EnterPlaymode();
    }

    /// <summary>播放开始时运行检查，退出播放后将结果返回给后台进程。</summary>
    private static void OnMode(PlayModeStateChange change)
    {
        int status = SessionState.GetInt(SessionKey, 0);
        if (status == 12)
            System.IO.File.AppendAllText("Logs/GreatswordRecoveryCheckSession.txt", $"{DateTime.Now:O} {change}\n");
        if (status == 0) return;
        if (change == PlayModeStateChange.ExitingPlayMode && status == 12)
        {
            // 未走到成功出口就退出时，也保存迭代器的进度，并明确标为中断。
            (steps as IDisposable)?.Dispose();
            System.IO.File.AppendAllText("Logs/GreatswordRecoveryLandingPlay.txt", "\n检查未成功完成，需查看上面的异常或重跑。\n");
        }
        if (change == PlayModeStateChange.EnteredPlayMode)
        {
            error = null;
            steps = status switch
            {
                3 => CheckOnlyLeapingDives(),
                4 => CheckLongAirApproach(),
                5 => CheckPlayerBodyContact(),
                6 => CheckHalfHealthEnrage(),
                7 => CheckComboAndSidestep(),
                8 => CheckUppercutDives(),
                9 => CheckCompleteComboTracking(),
                10 => CheckCompleteComboTracking(true),
                11 => CheckHitDash(),
                12 => CheckRecoveryAndLanding(),
                13 => CheckPoiseRiposte(),
                _ => CheckCombat()
            };
            Application.logMessageReceived += ObserveError;
            EditorApplication.update += Tick;
        }
        else if (change == PlayModeStateChange.EnteredEditMode)
        {
            SessionState.EraseInt(SessionKey);
            if (SessionState.GetBool(SessionKey + ".ChangedTiming", false))
            {
                Application.targetFrameRate = SessionState.GetInt(SessionKey + ".FrameRate", -1);
                QualitySettings.vSyncCount = SessionState.GetInt(SessionKey + ".VSync", 0);
                SessionState.EraseInt(SessionKey + ".FrameRate");
                SessionState.EraseInt(SessionKey + ".VSync");
                SessionState.EraseBool(SessionKey + ".ChangedTiming");
            }
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= ObserveError;
            if (Application.isBatchMode) EditorApplication.Exit(status == 2 ? 0 : 1);
        }
    }

    /// <summary>捕获战斗运行时错误。Unity 编辑器自身的搜索索引错误独立于战斗。</summary>
    private static void ObserveError(string condition, string stack, LogType type)
    {
        if ((type is LogType.Error or LogType.Exception or LogType.Assert) &&
            !stack.Contains("UnityEditor.Search.SearchDatabase"))
            error ??= condition;
    }

    /// <summary>推进待验收的步骤，成功或失败后结束本次播放。</summary>
    private static void Tick()
    {
        try
        {
            if (error != null) throw new InvalidOperationException(error);
            if (steps.MoveNext()) return;
            SessionState.SetInt(SessionKey, 2);
            Debug.Log("B5 COMBAT PLAY PASS");
        }
        catch (Exception exception)
        {
            if (SessionState.GetInt(SessionKey, 0) == 12)
                System.IO.File.AppendAllText("Logs/GreatswordRecoveryLandingPlay.txt", "\nFAIL: " + exception);
            Debug.LogException(exception);
        }
        EditorApplication.update -= Tick;
        Application.logMessageReceived -= ObserveError;
        EditorApplication.ExitPlaymode();
    }

    /// <summary>批处理打开正式 SampleScene，在进入播放前关闭场景里的存档对象，退出时不保存场景。</summary>
    public static void RunPoiseRiposteChecks()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("主场景韧性检查需要独立的 Unity 批处理进程。");
        EditorSceneManager.OpenScene("Assets/UnityDefaults/Scenes/SampleScene.unity");
        var save = Object.FindAnyObjectByType<SaveGameManager>();
        save.gameObject.SetActive(false);
        SessionState.SetInt(SessionKey, 13);
        EditorApplication.EnterPlaymode();
    }

    /// <summary>让正式场景的玩家攻击大剑兵，验证破韧前的连斩、错过处决后的恢复和交互输入触发的正面处决。</summary>
    private static IEnumerator CheckPoiseRiposte()
    {
        var sword = Object.FindAnyObjectByType<GreatswordEnemyController>();
        var player = GameObject.FindGameObjectWithTag("Player").GetComponent<ActorManager>();
        sword.GetComponent<GreatswordCombatBrain>().SetAutomatic(false);
        foreach (object step in Until(() => sword.IsReadyForMove && player.actorController.IsInGroundState() &&
            player.weaponManager.weaponControllerRight != null, "玩家装备或大剑兵地面动作未就绪")) yield return step;
        var origin = sword.transform.position;
        PositionPlayer(player, origin + sword.PlayerModel.transform.forward * 1.1f, origin);
        var weapon = player.weaponManager.weaponControllerRight;
        float damage = weapon.GetAtk();
        if (damage <= 0f || damage >= sword.PoiseLimit) throw new InvalidOperationException("测试需要低于破韧门槛的玩家武器。");
        int hits = Mathf.CeilToInt(sword.PoiseLimit / damage);
        if (hits != 3) throw new InvalidOperationException($"正式场景初始轻击应在第三刀破韧，实际伤害 {damage}，门槛 {sword.PoiseLimit}。");
        for (int round = 0; round < 2; round++)
        {
            float hp = sword.Actor.stateManager.HP;
            if (round == 0)
            {
                if (!sword.TryStartMove(GreatswordDecisionTree.TwoHitCombo)) throw new InvalidOperationException("未能提交连斩。");
                foreach (object step in Until(sword.IsInAttackState, "连斩未开始")) yield return step;
            }
            for (int i = 1; i <= hits; i++)
            {
                sword.Actor.TryDamage(weapon, true, sword.transform.position + Vector3.up, Vector3.back);
                yield return null;
                if (!Mathf.Approximately(sword.Actor.stateManager.HP, hp - i * damage))
                    throw new InvalidOperationException($"第 {i} 刀实际扣血错误。");
                if (i < hits && (sword.PoiseDamage != i * damage || sword.Actor.CanBeRipostedBy(player) ||
                    (round == 0 && !sword.IsInAttackState())))
                    throw new InvalidOperationException($"第 {i} 刀提前打断攻击或开放了处决。");
            }
            foreach (object step in Until(() => player.directorManager.CanExecute(sword.Actor, out bool back) && !back,
                "破韧后未开放正面处决")) yield return step;
            if (sword.PoiseDamage != 0f || sword.IsInAttackState()) throw new InvalidOperationException("破韧后招式或削韧值未清除。");
            if (round == 0)
            {
                sword.Actor.TryDamage(weapon, true, sword.transform.position + Vector3.up, Vector3.back);
                if (sword.PoiseDamage != 0f) throw new InvalidOperationException("失衡期间重复削韧。");
                foreach (object step in Until(() => sword.IsReadyForMove && !sword.animator.IsInTransition(0), "硬直未自然结束")) yield return step;
                if (player.directorManager.CanExecute(sword.Actor, out _)) throw new InvalidOperationException("恢复后仍能正面处决。");
                // 第二组单独测处决伤害，避免两组累计扣血触发半血强化的伤害截断。
                sword.Actor.stateManager.HP = hp;
            }
        }
        float before = sword.Actor.stateManager.HP;
        ((InputManager)player.actorController.PI).InteractRequest = true;
        foreach (object step in Until(() => sword.IsExecuting && player.actorController.IsExecuting, "交互键未启动处决")) yield return step;
        foreach (object step in Until(() => !sword.IsExecuting && !player.actorController.IsExecuting && sword.IsReadyForMove,
            "处决后双方未恢复")) yield return step;
        float dealt = before - sword.Actor.stateManager.HP;
        if (!Mathf.Approximately(dealt, damage * player.directorManager.executionDamageMultiplier) || sword.PoiseDamage != 0f)
            throw new InvalidOperationException("处决伤害或处决后的削韧值错误。");
        Debug.Log($"大剑兵韧性检查通过：每刀 {damage}，第 {hits} 刀破韧，错过窗口恢复，第二次按交互键处决扣 {dealt} HP，双方恢复。");
    }

    /// <summary>在已保存的 B5 场景运行受击后自动闪身检查，不修改场景保存的参数。</summary>
    [MenuItem("Tools/Enemy/运行 B5 受击后自动闪身测试")]
    public static void RunHitDashChecks()
    {
        if (!Application.isBatchMode && (EditorApplication.isPlayingOrWillChangePlaymode ||
            SceneManager.GetActiveScene().isDirty ||
            SceneManager.GetActiveScene().path != "Assets/Scenes/Tests/GreatswordB5.unity"))
        {
            Debug.LogWarning("请停止播放并保存 GreatswordB5 场景，再运行受击后自动闪身测试。");
            return;
        }
        StartGreatswordPlay(11);
    }

    /// <summary>检查攻击中首次受击和已有削韧时再次受击，两种情况抽中后都必须在伤害回调内开始 Dash。</summary>
    private static IEnumerator CheckHitDash()
    {
        var panel = Object.FindAnyObjectByType<EnemyCombatB4Panel>();
        var sword = panel.Sword;
        var brain = sword.GetComponent<GreatswordCombatBrain>();
        var settings = new SerializedObject(brain);
        // 本检查单独验证未破韧时的侧闪概率和冷却，默认破韧门槛另由 CheckPoiseRiposte 验证。
        var poiseSettings = new SerializedObject(sword);
        poiseSettings.FindProperty("poiseLimit").floatValue = 10000f;
        poiseSettings.ApplyModifiedPropertiesWithoutUndo();
        foreach (bool alreadyHurt in new[] { false, true })
        {
            brain.SetAutomatic(false);
            foreach (object step in PlaceForLongAirCheck(panel, sword, new Vector3(0f, 0f, 1.1f))) yield return step;
            settings.Update();
            settings.FindProperty("strafeChance").floatValue = alreadyHurt ? 0f : 1f;
            settings.FindProperty("recoverySeconds").floatValue = .9f;
            settings.ApplyModifiedPropertiesWithoutUndo();
            brain.SetAutomatic(true);
            brain.ReadCombatFacts();
            brain.ApplyIntent(GreatswordDecisionTree.Action.Attack, "检查受击中断", GreatswordDecisionTree.TwoHitCombo);
            foreach (object step in Until(() => sword.IsInAttackState(), "测试攻击未开始")) yield return step;

            var weapon = panel.player.weaponManager.weaponControllerRight;
            if (alreadyHurt)
            {
                // 第一刀只扣血和削韧，第二刀再设为必定抽中。
                sword.Actor.TryDamage(weapon, true, sword.transform.position + Vector3.up, Vector3.back);
                if (sword.IsSidestepping) throw new InvalidOperationException("概率为零时不应闪身。");
                if (!sword.IsInAttackState() || sword.PoiseDamage <= 0f) throw new InvalidOperationException("未破韧的命中应让攻击继续。");
                settings.Update();
                settings.FindProperty("strafeChance").floatValue = 1f;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }
            float hp = sword.Actor.stateManager.HP;
            sword.Actor.TryDamage(weapon, true, sword.transform.position + Vector3.up, Vector3.back);
            if (sword.Actor.stateManager.HP >= hp || !sword.IsSidestepping)
                throw new InvalidOperationException($"受击未立即闪身或首刀没有扣血，之前已有命中={alreadyHurt}。");

            float startedAt = Time.time;
            hp = sword.Actor.stateManager.HP;
            // 连续命中覆盖启动、位移和混回待机，不能再次进入硬直，也不能被 Ground 回调取消。
            foreach (float hitAt in new[] { 0f, .12f, .72f })
            {
                foreach (object step in Until(() => Time.time - startedAt >= hitAt, "等待连续命中采样")) yield return step;
                sword.Actor.TryDamage(weapon, true, sword.transform.position + Vector3.up, Vector3.back);
                if (sword.Actor.stateManager.HP != hp || !sword.IsSidestepping)
                    throw new InvalidOperationException($"自动 Dash 在 {hitAt:F2} 秒被连续攻击或状态回调打断。");
            }
            foreach (object step in Until(() => !sword.IsSidestepping, "自动 Dash 没有结束")) yield return step;
            // 当前冷却是 5 秒，约 0.83 秒结束 Dash 时应能扣血，但不能立即再闪。
            if (Time.time - startedAt >= 5f)
                throw new InvalidOperationException("采样延迟超出冷却，本次不能验证冷却限制，请重新运行。");
            sword.Actor.TryDamage(weapon, true, sword.transform.position + Vector3.up, Vector3.back);
            if (sword.Actor.stateManager.HP >= hp || sword.IsSidestepping)
                throw new InvalidOperationException("Dash 结束后应恢复扣血，冷却内不能再次闪身。");
            Debug.Log($"受击立即闪身通过：之前已有命中={alreadyHurt}，首刀扣血，后续三次命中免伤，结束后恢复受击且冷却有效。");
            brain.SetAutomatic(false);
            float waitUntil = Time.time + 5.1f;
            foreach (object step in Until(() => Time.time >= waitUntil, "等待闪身冷却")) yield return step;
        }
    }

    /// <summary>让玩家在连招间跑动，检查大剑兵后续挥刀的朝向以及侧闪时长和距离。</summary>
    private static IEnumerator CheckComboAndSidestep()
    {
        var panel = Object.FindAnyObjectByType<EnemyCombatB4Panel>();
        var sword = panel.Sword;
        sword.GetComponent<GreatswordCombatBrain>().SetAutomatic(false);
        var tracking = CheckCompleteComboTracking();
        while (tracking.MoveNext()) yield return tracking.Current;

        var near = new Vector3(0f, 0f, 1.10f);
        foreach (object step in PlaceForLongAirCheck(panel, sword, near)) yield return step;
        Vector3 firstFacing = sword.PlayerModel.transform.forward;
        Vector3 start = sword.transform.position;
        float startedAt = Time.time;
        if (!sword.TryStartDash(1))
            throw new InvalidOperationException("侧闪未开始。");
        if (panel.RequestMove(GreatswordDecisionTree.SingleSlash))
            throw new InvalidOperationException("侧闪中不应启动新攻击。");
        var weapon = panel.player.weaponManager.weaponControllerRight;
        float hp = sword.Actor.stateManager.HP;
        // 在起步、横移和混回待机的阶段分别提交一次普通命中。
        foreach (float hitAt in new[] { 0f, .12f, .72f })
        {
            foreach (object step in Until(() => Time.time - startedAt >= hitAt, "等待 Dash 命中采样")) yield return step;
            sword.Actor.TryDamage(weapon, true, sword.transform.position + Vector3.up, Vector3.back);
            if (sword.Actor.stateManager.HP != hp || !sword.IsSidestepping)
                throw new InvalidOperationException($"Dash 在第 {hitAt:F2} 秒被普通命中打断或扣血。");
        }

        foreach (object step in Until(() => !sword.IsSidestepping, "短侧闪结束")) yield return step;
        float travel = sword.transform.position.x - start.x;
        float duration = Time.time - startedAt;
        if (Mathf.Abs(travel - 1.5f) > 0.08f || Mathf.Abs(duration - 25f / 30f) > 0.08f ||
            Vector3.Angle(firstFacing, sword.PlayerModel.transform.forward) > 3f)
            throw new InvalidOperationException($"侧闪方向或时长错误。平移 {travel:F2} 米，用时 {duration:F2} 秒。");

        sword.Actor.TryDamage(weapon, true, sword.transform.position + Vector3.up, Vector3.back);
        if (sword.Actor.stateManager.HP >= hp)
            throw new InvalidOperationException("Dash 结束后的普通命中应恢复扣血。");

        Debug.Log($"B5 连斩和侧闪检查通过。侧闪 {travel:F2} 米，用时 {duration:F2} 秒。Dash 全程免伤，结束后恢复扣血。");
    }

    /// <summary>逐招运行完整连段，玩家按固定路线移动，逐刀记录转向和伤害。</summary>
    private static IEnumerator CheckCompleteComboTracking(bool slowWalk = false)
    {
        SessionState.SetInt(SessionKey + ".FrameRate", Application.targetFrameRate);
        SessionState.SetInt(SessionKey + ".VSync", QualitySettings.vSyncCount);
        SessionState.SetBool(SessionKey + ".ChangedTiming", true);
        Application.targetFrameRate = 60;
        QualitySettings.vSyncCount = 0;
        var panel = Object.FindAnyObjectByType<EnemyCombatB4Panel>();
        var sword = panel.Sword;
        sword.GetComponent<GreatswordCombatBrain>().SetAutomatic(false);
        var blade = sword.Actor.weaponManager.WeaponHandleRight.GetComponentInChildren<BoxCollider>();
        var aimField = typeof(GreatswordEnemyController).GetField("comboWindupTarget",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        var moves = new[] { GreatswordDecisionTree.TwoHitCombo, "Combo_Attack_01_All", "Combo_Attack_02_All",
            "Combo_Attack_03_All", "Combo_Attack_04_All", "Combo_Attack_Air_All", "Tornado_Attack", "Tornado_Attack_Air" };
        int failures = 0;
        foreach (string move in moves)
        foreach (int route in Enumerable.Range(0, 6))
        {
            foreach (object step in PlaceForLongAirCheck(panel, sword, new Vector3(0f, 0f, 1.65f))) yield return step;
            var driver = panel.player.gameObject.AddComponent<GreatswordComboRunProbe>();
            driver.Input = (InputManager)panel.player.actorController.PI;
            driver.Enemy = sword.transform;
            driver.Route = route;
            driver.SlowWalk = slowWalk;
            driver.MoveLabel = move == GreatswordDecisionTree.TwoHitCombo ? "两段连斩" :
                Array.Find(sword.moveCatalog.moves, item => item.id == move)?.label ?? move;
            bool air = move.Contains("_Air");
            bool started = air ? panel.RequestAirPreview(move) : panel.RequestMove(move);
            if (!started) throw new InvalidOperationException($"连段未启动 {move}。");
            int windows = 0;
            int aims = 0;
            bool wasOpen = false;
            Vector3? lastAim = null;
            Vector3? strikeAim = null;
            float hpAtOpen = 0f;
            float facingAtOpen = 0f;
            float maxTurnSpeed;
            float maxWindowTurn = 0f;
            float startHp = panel.player.stateManager.HP;
            float lastAimTravel = 0f;
            bool movingAtEveryAim = true;
            try
            {
                foreach (object step in Until(() => sword.IsReadyForMove, $"{move} 完整连段结束"))
                {
                    Vector3? aim = (Vector3?)aimField.GetValue(sword);
                    if (aim.HasValue && !lastAim.HasValue)
                    {
                        aims++;
                        if (route != 0)
                            movingAtEveryAim &= driver.Travel - lastAimTravel >= 0.15f && driver.Input.inputEnabled;
                        lastAimTravel = driver.Travel;
                        driver.Phase = $"第 {windows + 1} 刀前摇 · 已记录玩家位置";
                        strikeAim = aim;
                        Debug.Log($"COMBO AIM {move} route={route} next={windows + 1} player={panel.player.transform.position:F3} locked={aim.Value:F3}");
                    }
                    lastAim = aim;
                    float yaw = sword.PlayerModel.transform.eulerAngles.y;
                    if (blade.enabled && !wasOpen)
                    {
                        windows++;
                        driver.Phase = $"第 {windows} 刀挥砍 · 朝向已固定";
                        if (windows == 1) hpAtOpen = startHp;
                        facingAtOpen = yaw;
                        Vector3 toward = (strikeAim ?? panel.player.transform.position) - sword.transform.position;
                        toward.y = 0f;
                        float error = Vector3.Angle(sword.PlayerModel.transform.forward, toward);
                        Debug.Log($"COMBO OPEN {move} route={route} strike={windows} yaw={yaw:F1} aimError={error:F1} distance={toward.magnitude:F2}");
                    }
                    if (blade.enabled && wasOpen)
                        maxWindowTurn = Mathf.Max(maxWindowTurn, Mathf.Abs(Mathf.DeltaAngle(facingAtOpen, yaw)));
                    if (!blade.enabled && wasOpen)
                    {
                        float damage = hpAtOpen - panel.player.stateManager.HP;
                        driver.HitResults += $"第 {windows} 刀   {(damage > 0f ? $"命中 {damage:F0} HP" : "未命中")}\n";
                        driver.Phase = $"第 {windows} 刀收势";
                        Debug.Log($"COMBO HIT {move} route={route} strike={windows} damage={damage:F1}");
                        hpAtOpen = panel.player.stateManager.HP;
                    }
                    wasOpen = blade.enabled;
                    yield return step;
                }
                int expected = move.Contains("_All") ? 4 : 2;
                maxTurnSpeed = driver.MaxTurnSpeed;
                bool pass = windows == expected && aims == expected - 1 && maxWindowTurn < 1f && maxTurnSpeed < 280f &&
                    (route == 0 || (driver.Travel > 0.4f && movingAtEveryAim && !driver.Blocked));
                // 慢走演示以观看单套连招为主，不要求短招期间走完快速跑动测试的折返或 90 度绕行。
                if (!slowWalk && route is 1 or 2) pass &= driver.XTravel > 0.4f && driver.Reversals > 0;
                if (!slowWalk && route is 4 or 5) pass &= Mathf.Abs(driver.OrbitDegrees) >= 90f;
                if (!pass) failures++;
                Debug.Log($"COMBO RESULT {move} route={route} pass={pass} windows={windows}/{expected} aims={aims} " +
                    $"travel={driver.Travel:F2} xTravel={driver.XTravel:F2} zTravel={driver.ZTravel:F2} " +
                    $"maxTurn={maxTurnSpeed:F1} activeTurn={maxWindowTurn:F2} damage={startHp - panel.player.stateManager.HP:F1} " +
                    $"movingAtEveryAim={movingAtEveryAim} blocked={driver.Blocked} reversals={driver.Reversals} orbit={driver.OrbitDegrees:F1}");
            }
            finally
            {
                Object.DestroyImmediate(driver);
            }
        }
        if (failures > 0) throw new InvalidOperationException($"完整连招测试有 {failures} 组未通过，请查看 COMBO RESULT。");
    }

    /// <summary>检查首次破半血后的减伤、动画完成、地面等待长度、持续增伤和强化只触发一次。</summary>
    private static IEnumerator CheckHalfHealthEnrage()
    {
        var panel = Object.FindAnyObjectByType<EnemyCombatB4Panel>();
        var sword = panel.Sword;
        var brain = sword.GetComponent<GreatswordCombatBrain>();
        brain.SetAutomatic(false);
        var position = new Vector3(0.12f, 0f, 1.25f);
        foreach (object step in PlaceForLongAirCheck(panel, sword, position)) yield return step;

        var state = sword.Actor.stateManager;
        var weapon = panel.player.weaponManager.weaponControllerRight;
        const float damage = 10f;
        float damageMultiplier = damage / weapon.GetAtk();
        float half = state.MaxHP * 0.5f;
        Vector3 hitPoint = sword.transform.position + Vector3.up;
        state.HP = half + damage * 2f;
        sword.Actor.HitOrDie(weapon, false, hitPoint, Vector3.back, damageMultiplier);
        if (!Mathf.Approximately(state.HP, half + damage) || sword.TryStartMove(GreatswordDecisionTree.GroundBuff) ||
            panel.RequestAirPreview("Buff_Air"))
            throw new InvalidOperationException("半血之上应照常扣血，并拒绝强化入口。");

        // 本次原始伤害足以杀死敌人。第一次跨过半血线仍应保留一半生命值。
        sword.Actor.HitOrDie(weapon, true, hitPoint, Vector3.back, damageMultiplier * 20f);
        if (!Mathf.Approximately(state.HP, half))
            throw new InvalidOperationException("首次触及半血的重击必须把生命值停在 50%。");

        sword.Actor.HitOrDie(weapon, true, hitPoint, Vector3.back, damageMultiplier);
        if (!Mathf.Approximately(state.HP, half - damage * 0.10f))
            throw new InvalidOperationException("达到半血后的下一击应立即减伤 90%。");

        foreach (object step in Until(() => sword.CheckState("Pack_Buff"), "地面强化动画开始")) yield return step;
        float castStarted = Time.time;
        foreach (object step in Until(() => sword.animator.GetCurrentAnimatorStateInfo(0).normalizedTime > 0.65f,
            "半血强化通过施力帧")) yield return step;
        if (sword.IsBuffed || !Mathf.Approximately(sword.animator.GetCurrentAnimatorStateInfo(0).speed, 0.33f))
            throw new InvalidOperationException("强化应以 0.33 倍速播放，增伤应在整段强化结束后启用。");
        // 保留足够血量，测试强化收势中受击仍能继续，以及强化完毕解除减伤。
        state.HP = half - 1f;
        sword.Actor.HitOrDie(weapon, true, hitPoint, Vector3.back, damageMultiplier);
        if (!Mathf.Approximately(state.HP, half - 1f - damage * 0.10f))
            throw new InvalidOperationException("强化收势期间应保留 90% 减伤。");

        foreach (object step in Until(() => sword.IsBuffed, "地面强化完成")) yield return step;
        float completed = Time.time;
        if (Mathf.Abs(completed - castStarted - 4f) > 0.25f)
            throw new InvalidOperationException($"地面强化应持续约 4 秒，实际 {completed - castStarted:F2} 秒。");
        brain.ReadCombatFacts();
        if (!brain.Facts.CanChooseAction)
            throw new InvalidOperationException("强化完成后应立即允许选招。");

        state.HP = half - 1f;
        sword.Actor.HitOrDie(weapon, false, hitPoint, Vector3.back, damageMultiplier);
        if (!Mathf.Approximately(state.HP, half - 1f - damage) || sword.TryStartMove(GreatswordDecisionTree.GroundBuff))
            throw new InvalidOperationException("强化完成后应解除减伤，并拒绝重复强化。");

        foreach (object step in Until(() => Time.time >= completed + 8.1f, "确认旧的 8 秒时限已移除")) yield return step;
        if (!sword.IsBuffed || !panel.RequestMove(GreatswordDecisionTree.SingleSlash))
            throw new InvalidOperationException("强化应一直持续，且大剑兵能正常出招。");

        float playerHp = panel.player.stateManager.HP;
        foreach (object step in Until(() => panel.player.stateManager.HP < playerHp, "强化后的单刀实际命中")) yield return step;
        float expected = sword.Actor.weaponManager.weaponControllerRight.GetAtk() * 1.25f;
        if (!Mathf.Approximately(playerHp - panel.player.stateManager.HP, expected))
            throw new InvalidOperationException("强化后实际命中应增加 25% 伤害。");

        Debug.Log("B5 半血强化检查通过。");
    }

    /// <summary>通过真实玩家方向输入持续顶住当前敌人，并验证敌人随后可以自行移动。</summary>
    private static IEnumerator CheckPlayerBodyContact()
    {
        var sword = Object.FindAnyObjectByType<GreatswordEnemyController>();
        ActorController enemy;
        Func<bool> enemyReady;
        if (sword != null)
        {
            sword.GetComponent<GreatswordCombatBrain>().SetAutomatic(false);
            enemy = sword;
            enemyReady = () => sword.IsReadyForMove;
        }
        else
        {
            var golem = Object.FindAnyObjectByType<GolemEnemyController>();
            golem.GetComponent<GolemCombatBrain>().SetAutomatic(false);
            enemy = golem;
            enemyReady = () => golem.IsReady;
        }

        var player = GameObject.FindGameObjectWithTag("Player").GetComponent<ActorManager>();
        foreach (object step in Until(() => enemyReady() && player.actorController.IsInGroundState(),
            "等待敌人和玩家完成开场动作")) yield return step;

        var playerBody = player.GetComponent<Rigidbody>();
        var enemyBody = enemy.GetComponent<Rigidbody>();
        var input = (InputManager)player.actorController.PI;
        Vector3 origin = enemyBody.position;
        Vector3 toward = Vector3.forward;
        float contactDistance = enemy.GetComponent<CapsuleCollider>().bounds.extents.z +
            player.GetComponent<CapsuleCollider>().bounds.extents.z;
        PositionPlayer(player, origin - toward * (contactDistance + 0.55f), origin);

        float largestShift = 0f;
        for (float stop = Time.time + 1.1f; Time.time < stop;)
        {
            input.DirectionVector = toward;
            input.DirectionMagnitude = 1f;
            largestShift = Mathf.Max(largestShift, Vector3.ProjectOnPlane(enemyBody.position - origin, Vector3.up).magnitude);
            yield return null;
        }

        float separation = Vector3.Dot(enemyBody.position - playerBody.position, toward);
        if (largestShift > 0.03f || Mathf.Abs(separation - contactDistance) > 0.10f)
            throw new InvalidOperationException($"玩家挤压测试未通过。敌人移动 {largestShift:F3} 米，双方距离 {separation:F3} 米。");

        PositionPlayer(player, origin - toward * 2f, origin);
        var movement = enemy.GetComponent<EnemyInput>();
        movement.SetMoveDirection(Vector3.right);
        foreach (object step in Until(() => enemyBody.position.x - origin.x > 0.20f, "敌人仍能主动移动")) yield return step;
        movement.StopMovement();
        Debug.Log($"B5 身体碰撞通过。{enemy.GetType().Name} 水平移动 {largestShift:F3} 米，玩家被挡住，敌人仍能主动移动。");
    }

    /// <summary>用有真实碰撞和动画的玩家检查大剑兵转向、命中、收招，以及石像在不同位置的选招。</summary>
    private static IEnumerator CheckCombat()
    {
        var panel = Object.FindAnyObjectByType<EnemyCombatB4Panel>();
        var sword = panel.Sword;
        var swordBrain = sword.GetComponent<GreatswordCombatBrain>();
        swordBrain.SetAutomatic(false);
        var swordSettings = new SerializedObject(swordBrain);
        swordSettings.FindProperty("airAttackChance").floatValue = 0f;
        swordSettings.ApplyModifiedPropertiesWithoutUndo();
        foreach (object step in Until(() => sword.IsReadyForMove, "大剑兵开场能行动")) yield return step;
        panel.PositionPlayer(new Vector3(0f, 0f, -1.45f));
        swordBrain.SetAutomatic(true);
        foreach (object step in Until(() => swordBrain.LastIntent == "转向目标", "绕背触发转向")) yield return step;
        foreach (object step in Until(() =>
            Vector3.Angle(sword.PlayerModel.transform.forward, Vector3.back) is > 15f and < 165f,
            "转向经过中间角度")) yield return step;
        swordBrain.SetAutomatic(false);
        panel.PositionPlayer(sword.transform.position + sword.PlayerModel.transform.forward * 1.25f);
        float hp = panel.player.stateManager.HP;
        swordBrain.SetAutomatic(true);
        foreach (object step in Until(() => panel.player.stateManager.HP < hp, "大剑兵近身命中玩家")) yield return step;
        foreach (object step in Until(() => swordBrain.LastIntent == "收招停顿" && sword.IsReadyForMove,
            "大剑兵回到地面后留出反打时间")) yield return step;
        float until = Time.time + 0.23f;
        while (Time.time < until)
        {
            if (!sword.IsReadyForMove) throw new InvalidOperationException("大剑兵在反打时间内开始了新动作。");
            yield return null;
        }
        swordBrain.SetAutomatic(false);
        panel.PositionPlayer(new Vector3(0f, 0f, 8f));
        swordBrain.SetAutomatic(true);
        foreach (object step in Until(() => swordBrain.LastIntent == "继续接近目标", "超过旧活动范围后仍接近玩家")) yield return step;
        swordBrain.SetAutomatic(false);
        foreach (object step in Until(() => sword.IsReadyForMove && !sword.animator.IsInTransition(0), "大剑兵可以开始组合攻击")) yield return step;
        panel.PositionPlayer(sword.transform.position + sword.PlayerModel.transform.forward * 1.85f);
        swordSettings.Update();
        swordSettings.FindProperty("airAttackChance").floatValue = 1f;
        swordSettings.FindProperty("strafeChance").floatValue = 0f;
        swordSettings.ApplyModifiedPropertiesWithoutUndo();
        swordBrain.SetAutomatic(true);
        foreach (object step in Until(() => sword.PlannedAirMove != null, "普通起跳前登记下劈")) yield return step;
        if (!GreatswordDecisionTree.IsLeapingDive(sword.PlannedAirMove))
            throw new InvalidOperationException("自动起跳应预选已经实测命中的下劈。");
        Vector3 takeoffFacing = sword.PlayerModel.transform.forward;
        panel.PositionPlayer(sword.transform.position - takeoffFacing * 2.5f);
        hp = panel.player.stateManager.HP;
        float airReadyAt = -1f;
        foreach (object step in Until(() => swordBrain.LastIntent.Contains("起跳前预选的下劈") && sword.IsInAttackState(),
            "玩家绕背后仍进入下劈攻击"))
        {
            if (airReadyAt < 0f && sword.CheckState("GreatswordAirReady")) airReadyAt = Time.time;
            yield return step;
        }
        float airFollowupDelay = Time.time - airReadyAt;
        if (airReadyAt < 0f || airFollowupDelay >= 0.19f)
            throw new InvalidOperationException($"空中等待接下劈耗时 {airFollowupDelay:F3} 秒。");
        Debug.Log($"大剑兵空中等待接下劈耗时 {airFollowupDelay:F3} 秒。");
        if (Vector3.Angle(takeoffFacing, sword.PlayerModel.transform.forward) > 5f)
            throw new InvalidOperationException("预选下劈应沿原朝向挥出。");
        swordBrain.SetAutomatic(false);
        foreach (object step in Until(() => sword.IsReadyForMove, "下劈后恢复地面动作")) yield return step;
        if (panel.player.stateManager.HP != hp)
            throw new InvalidOperationException("绕背玩家应能躲开下劈。");
        Debug.Log("大剑兵 Play 通过：绕背转向、近身命中和收招、超过旧距离仍追踪、玩家绕背时下劈按原朝向出手并可躲避。");

        foreach (object step in CheckAirPreviewButtons(panel, sword)) yield return step;
        foreach (object step in CheckLeapingDive(panel, sword)) yield return step;
        foreach (object step in CheckGroundedAirFollowups(panel, sword, swordBrain)) yield return step;

        panel.Place(new Vector3(0f, 0f, 1.15f));
        foreach (object step in Until(() => sword.transform.position.sqrMagnitude < 0.01f &&
            (panel.player.transform.position - new Vector3(0f, 0f, 1.15f)).sqrMagnitude < 0.01f &&
            sword.IsReadyForMove && !sword.animator.IsInTransition(0), "建立挑斩起跳试验站位")) yield return step;
        if (!sword.TryStartPlannedJump("Attack_Air_to_Floor_02", true, panel.player.transform.position))
            throw new InvalidOperationException("挑斩起跳无法提交预选下劈。");
        foreach (object step in Until(() => sword.CheckState("GreatswordAirReady"), "挑斩后进入空中等待")) yield return step;
        hp = panel.player.stateManager.HP;
        foreach (object step in Until(() => sword.CheckState("Pack_Attack_Air_to_Floor_02_Start"),
            "控制器在行为树停用时执行挑斩后的预选下劈")) yield return step;
        foreach (object step in Until(() => sword.IsReadyForMove, "挑斩接下劈后落地")) yield return step;
        Debug.Log($"挑斩起跳在 1.15 米接下劈二，后续伤害 {hp - panel.player.stateManager.HP:F0} HP。");

        foreach (object step in MeasureGreatswordAirMoves(panel, sword)) yield return step;
        foreach (object step in MeasureGreatswordDives(panel, sword)) yield return step;

        EditorSceneManager.LoadSceneInPlayMode("Assets/Scenes/Tests/GolemB5.unity",
            new LoadSceneParameters(LoadSceneMode.Single));
        foreach (object step in Until(() => Object.FindAnyObjectByType<GolemB5Panel>() != null, "石像场景加载")) yield return step;
        var golem = Object.FindAnyObjectByType<GolemEnemyController>();
        var golemBrain = golem.GetComponent<GolemCombatBrain>();
        var golemPanel = Object.FindAnyObjectByType<GolemB5Panel>();
        var player = (ActorManager)new SerializedObject(golemPanel).FindProperty("player").objectReferenceValue;
        golemBrain.SetAutomatic(false);
        foreach (object step in Until(() => golem.IsReady, "石像开场能行动")) yield return step;
        PositionPlayer(player, new Vector3(0.25f, 0f, 1.35f), golem.transform.position);
        golemBrain.ResetDecisionsForPlacement();
        golemBrain.SetAutomatic(true);
        foreach (object step in Until(() => !string.IsNullOrEmpty(golemBrain.LastAttack), "石像正面近战出招")) yield return step;
        if (golemBrain.LastAttack != "正面挥拳")
            throw new InvalidOperationException("正面拳击站位的首招应是正面挥拳。实际为 " + golemBrain.LastAttack);
        golemBrain.SetAutomatic(false);
        foreach (object step in Until(() => golem.IsReady && !golem.animator.IsInTransition(0), "石像收招")) yield return step;
        PositionPlayer(player, golem.transform.position + golem.transform.forward * 4f, golem.transform.position);
        golemBrain.ResetDecisionsForPlacement();
        hp = player.stateManager.HP;
        golemBrain.SetAutomatic(true);
        foreach (object step in Until(() => golemBrain.LastAttack == "投石", "远处玩家触发投石")) yield return step;
        foreach (object step in Until(() => player.stateManager.HP < hp, "投石实际命中玩家")) yield return step;
        Debug.Log("石像 Play 通过：正面优先挥拳，远处触发投石并命中。");

        golemBrain.SetAutomatic(false);
        foreach (object step in Until(() => golem.IsReady && !golem.animator.IsInTransition(0), "投石收招")) yield return step;
        foreach (object step in CheckGolemTurn(golem, golemBrain, player)) yield return step;
    }

    /// <summary>按手动面板的实际入口逐个触发空中按钮，检查出招编号和自动落地。</summary>
    private static IEnumerable CheckAirPreviewButtons(EnemyCombatB4Panel panel, GreatswordEnemyController sword)
    {
        int checkedMoves = 0;
        foreach (var move in sword.moveCatalog.moves)
        {
            if (move.kind != GreatswordMoveKind.Air && move.id != GreatswordDecisionTree.LaunchSlash) continue;

            bool isUppercut = move.id == GreatswordDecisionTree.AirUppercut;
            var position = new Vector3(0f, 0f, isUppercut || checkedMoves % 2 == 0 ? 1.15f : 2.20f);
            panel.Place(position);
            foreach (object step in Until(() => sword.transform.position.sqrMagnitude < 0.01f &&
                (panel.player.transform.position - position).sqrMagnitude < 0.01f &&
                sword.IsReadyForMove && !sword.animator.IsInTransition(0) &&
                panel.player.actorController.IsInGroundState(), "建立空中按钮试玩站位")) yield return step;
            panel.player.stateManager.HP = panel.player.stateManager.MaxHP;
            if (!panel.RequestAirPreview(move.id))
                throw new InvalidOperationException($"空中按钮未接受 {move.label}。");
            if (panel.RequestAirPreview(move.id))
                throw new InvalidOperationException($"同一次起跳接受了重复请求 {move.label}。");

            foreach (object step in Until(() => sword.IsInAttackState() &&
                sword.animator.GetInteger("GreatswordMoveSlot") == move.slot, $"单按钮开始 {move.label}"))
                yield return step;
            if (isUppercut)
                foreach (object step in WaitForUppercutDive(sword)) yield return step;
            foreach (object step in Until(() => sword.IsReadyForMove && Mathf.Abs(sword.transform.position.y) < 0.12f,
                $"单按钮完成并落地 {move.label}")) yield return step;
            checkedMoves++;
        }

        Debug.Log($"大剑兵单按钮试玩通过，逐个验证了 {checkedMoves} 个空中动作和挑斩起跳按钮。");
    }

    /// <summary>检查上挑直接混入已登记的下劈，模型不会切回空中等待或在一帧里大幅下降。</summary>
    private static IEnumerable WaitForUppercutDive(GreatswordEnemyController sword)
    {
        string diveId = sword.PlannedAirMove;
        if (!GreatswordDecisionTree.IsLeapingDive(diveId))
            throw new InvalidOperationException("空中上挑出手后没有备好下劈。");

        var dive = Array.Find(sword.moveCatalog.moves, move => move.id == diveId);
        foreach (object step in Until(() => sword.CheckState("Pack_Attack_Up_Air_To_Air"), "空中上挑动画开始"))
            yield return step;

        var hips = sword.animator.GetBoneTransform(HumanBodyBones.Hips);
        float lastHeight = hips.position.y;
        float lastSampleAt = Time.time;
        foreach (object step in Until(() => sword.IsInAttackState() &&
            sword.animator.GetInteger("GreatswordMoveSlot") == dive.slot &&
            sword.CheckState($"Pack_{diveId}_Start"), "空中上挑接下劈"))
        {
            if (sword.CheckState("GreatswordAirReady") ||
                sword.animator.GetNextAnimatorStateInfo(0).IsName("GreatswordAirReady"))
                throw new InvalidOperationException("空中上挑在接下劈前切回了空中等待。");

            float elapsed = Time.time - lastSampleAt;
            if (elapsed > 0f && lastHeight - hips.position.y > 0.10f + 7f * elapsed)
                throw new InvalidOperationException("空中上挑和下劈之间的模型高度下降过快。");
            lastHeight = hips.position.y;
            lastSampleAt = Time.time;
            yield return step;
        }
    }

    /// <summary>从同一个近身站位触发每种上挑后续，分别记录模型位移、下劈的扣血和落地。</summary>
    private static IEnumerator CheckUppercutDives()
    {
        var panel = Object.FindAnyObjectByType<EnemyCombatB4Panel>();
        var sword = panel.Sword;
        sword.GetComponent<GreatswordCombatBrain>().SetAutomatic(false);
        var health = panel.player.stateManager;
        var hips = sword.animator.GetBoneTransform(HumanBodyBones.Hips);
        var blade = sword.Actor.weaponManager.WeaponHandleRight.GetComponentInChildren<BoxCollider>();
        Vector3 mark = new Vector3(0f, 0f, 1.15f);
        bool allHitAndLanded = true;

        foreach (var move in sword.moveCatalog.moves)
        {
            if (!GreatswordDecisionTree.IsLeapingDive(move.id)) continue;
            string dive = move.id;
            foreach (object step in PlaceForLongAirCheck(panel, sword, mark)) yield return step;
            if (!sword.TryStartPlannedJump(dive, false, mark, panel.player))
                throw new InvalidOperationException($"无法预选上挑后续 {dive}。");
            foreach (object step in Until(() => sword.CanChooseAirAction, "起跳后可提交空中上挑")) yield return step;
            if (!panel.RequestMove(GreatswordDecisionTree.AirUppercut))
                throw new InvalidOperationException($"无法在预选 {dive} 后提交空中上挑。");

            Vector3 previousHips = hips.position;
            Vector3 previousRoot = sword.transform.position;
            float maxHipsStep = 0f;
            float maxRootStep = 0f;
            bool sawBlend = false;
            string diveStart = $"Pack_{dive}_Start";
            foreach (object step in WaitForUppercutDive(sword))
            {
                // 只统计 Animator 正在混入下劈的帧，排除上挑挥刀本身的位移。
                if (sword.animator.GetNextAnimatorStateInfo(0).IsName(diveStart))
                {
                    sawBlend = true;
                    maxHipsStep = Mathf.Max(maxHipsStep, Vector3.Distance(previousHips, hips.position));
                    maxRootStep = Mathf.Max(maxRootStep, Vector3.Distance(previousRoot, sword.transform.position));
                }
                previousHips = hips.position;
                previousRoot = sword.transform.position;
                yield return step;
            }
            maxHipsStep = Mathf.Max(maxHipsStep, Vector3.Distance(previousHips, hips.position));
            maxRootStep = Mathf.Max(maxRootStep, Vector3.Distance(previousRoot, sword.transform.position));

            // 下劈起手尚未打开伤害窗口。此处取剩余血量，之后的变化只计为下劈伤害。
            float hpBeforeDive = health.HP;
            float enteredAt = Time.time;
            float landedAt = -1f;
            foreach (object step in Until(() => sword.IsReadyForMove, $"{dive} 下劈完成"))
            {
                if (landedAt < 0f && sword.animator.GetBool("IsGround") && sword.transform.position.y <= 0.12f)
                    landedAt = Time.time;
                yield return step;
            }

            float damage = hpBeforeDive - health.HP;
            bool landed = Mathf.Abs(sword.transform.position.y) <= 0.12f && sword.animator.GetBool("IsGround") && !blade.enabled;
            if (landed && landedAt < 0f) landedAt = Time.time;
            allHitAndLanded &= sawBlend && damage > 0f && landed;
            Debug.Log($"B5 上挑接下劈 {dive}，观察到混合 {sawBlend}，混合期间最大单次模型位移 {maxHipsStep:F3} 米，" +
                $"最大根位移 {maxRootStep:F3} 米，下劈伤害 {damage:F1} HP，" +
                $"落地 {landed}，下劈进入后至接地 {landedAt - enteredAt:F2} 秒。");
        }

        if (!allHitAndLanded)
            throw new InvalidOperationException("至少一种上挑后续缺少混合、没有命中固定站位或未完整落地。请查看逐招记录。");
    }

    /// <summary>检查近身上挑接下劈、长距离逐招命中、8 米追赶和侧移躲避。</summary>
    private static IEnumerator CheckLongAirApproach()
    {
        var panel = Object.FindAnyObjectByType<EnemyCombatB4Panel>();
        var sword = panel.Sword;
        var brain = sword.GetComponent<GreatswordCombatBrain>();
        brain.SetAutomatic(false);

        // 关闭自动空中攻击，单独检查 6 米内的正常追击是否使用奔跑速度和剪辑。
        var settings = new SerializedObject(brain);
        settings.FindProperty("airAttackChance").floatValue = 0f;
        settings.ApplyModifiedPropertiesWithoutUndo();
        foreach (object step in PlaceForLongAirCheck(panel, sword, new Vector3(0f, 0f, 4f))) yield return step;
        var pursuitBody = sword.GetComponent<Rigidbody>();
        brain.SetAutomatic(true);
        foreach (object step in Until(() => pursuitBody.linearVelocity.z >= sword.MoveSpeed * sword.RunSpeedMultiplier * 0.9f &&
            sword.animator.GetCurrentAnimatorClipInfo(0).Any(info => info.clip.name == "Run_Fast_Combat_Loop" && info.weight > 0.5f),
            "4 米站位使用奔跑速度和跑步剪辑")) yield return step;
        brain.SetAutomatic(false);

        var start = new Vector3(0f, 0f, 5.8f);
        foreach (object step in PlaceForLongAirCheck(panel, sword, start)) yield return step;
        if (panel.RequestAirPreview(GreatswordDecisionTree.AirUppercut))
            throw new InvalidOperationException("远距离站位允许了空中上挑。");

        var near = new Vector3(0f, 0f, 1.15f);
        foreach (object step in PlaceForLongAirCheck(panel, sword, near)) yield return step;
        if (!panel.RequestAirPreview(GreatswordDecisionTree.AirUppercut))
            throw new InvalidOperationException("近身站位没有接受空中上挑。");
        foreach (object step in Until(() => sword.UsedAirUppercut, "近身空中上挑出手")) yield return step;
        foreach (object step in WaitForUppercutDive(sword)) yield return step;
        foreach (object step in Until(() => sword.IsReadyForMove, "近身上挑接下劈后落地")) yield return step;

        foreach (var move in sword.moveCatalog.moves)
        {
            if (move.kind != GreatswordMoveKind.Air || move.id == GreatswordDecisionTree.AirUppercut) continue;
            foreach (object step in PlaceForLongAirCheck(panel, sword, start)) yield return step;
            if (!panel.RequestAirPreview(move.id))
                throw new InvalidOperationException($"远距离试玩未接受 {move.label}。");

            foreach (object step in CheckLongAirStrike(panel, sword, move, true)) yield return step;
        }

        var pursuitStart = new Vector3(0f, 0f, 8f);
        foreach (object step in PlaceForLongAirCheck(panel, sword, pursuitStart, resetJumpCooldown: true)) yield return step;
        settings.Update();
        settings.FindProperty("airAttackChance").floatValue = 0.3f;
        settings.ApplyModifiedPropertiesWithoutUndo();
        brain.SetAutomatic(true);
        bool ranBeforeJump = false;
        foreach (object step in Until(() => sword.PlannedAirMove != null, "从 8 米奔跑追入射程后起跳"))
        {
            ranBeforeJump |= pursuitBody.linearVelocity.z > sword.MoveSpeed + 0.2f;
            yield return step;
        }

        float takeoffDistance = pursuitStart.z - sword.transform.position.z;
        if (!ranBeforeJump || takeoffDistance < 5.2f ||
            takeoffDistance > GreatswordDecisionTree.MaxJumpAttackDistance + 0.05f)
            throw new InvalidOperationException($"应先奔跑，再在约 6 米处起跳。实际起跳距离 {takeoffDistance:F2} 米。");

        Debug.Log($"B5 大剑兵从 8 米开始奔跑，在距玩家 {takeoffDistance:F2} 米时起跳。");
        string plannedId = sword.PlannedAirMove;
        if (plannedId == GreatswordDecisionTree.AirUppercut)
            throw new InvalidOperationException("远距离追击预选了近身空中上挑。");
        var planned = Array.Find(sword.moveCatalog.moves, move => move.id == plannedId);
        foreach (object step in CheckLongAirStrike(panel, sword, planned, true)) yield return step;
        brain.SetAutomatic(false);

        foreach (object step in PlaceForLongAirCheck(panel, sword, start)) yield return step;
        var dive = Array.Find(sword.moveCatalog.moves, move => move.id == GreatswordDecisionTree.LeapingDiveThree);
        if (!panel.RequestAirPreview(dive.id))
            throw new InvalidOperationException("无法提交远距离侧闪试验的下劈。");
        panel.PositionPlayer(start + Vector3.right * 2.1f);
        foreach (object step in CheckLongAirStrike(panel, sword, dive, false)) yield return step;
        Debug.Log("B5 远距离空中攻击检查通过。");
    }

    /// <summary>等待手动摆位完成并给玩家恢复满血，供本轮记录实际伤害。</summary>
    private static IEnumerable PlaceForLongAirCheck(EnemyCombatB4Panel panel, GreatswordEnemyController sword,
        Vector3 position, bool resetJumpCooldown = false)
    {
        panel.Place(position, resetJumpCooldown: resetJumpCooldown);
        foreach (object step in Until(() => sword.transform.position.sqrMagnitude < 0.01f &&
            (panel.player.transform.position - position).sqrMagnitude < 0.01f &&
            sword.IsReadyForMove && !sword.animator.IsInTransition(0) &&
            panel.player.actorController.IsInGroundState(), "建立远距离跳攻站位")) yield return step;

        panel.player.stateManager.HP = panel.player.stateManager.MaxHP;
    }

    /// <summary>确认指定攻击前已经跃进，再检查玩家是否掉血以及大剑兵能否落地。</summary>
    private static IEnumerable CheckLongAirStrike(EnemyCombatB4Panel panel, GreatswordEnemyController sword,
        GreatswordMove move, bool shouldHit)
    {
        float initialHp = panel.player.stateManager.HP;
        float startZ = sword.transform.position.z;
        foreach (object step in Until(() => sword.IsInAttackState() &&
            sword.animator.GetInteger("GreatswordMoveSlot") == move.slot, $"远距离出招 {move.label}")) yield return step;

        float advance = sword.transform.position.z - startZ;
        if (advance < 1.5f || sword.transform.position.y < 0.4f)
            throw new InvalidOperationException($"{move.label} 没有在空中前移到出刀距离。");

        foreach (object step in Until(() => sword.IsReadyForMove && Mathf.Abs(sword.transform.position.y) < 0.12f,
            $"远距离攻击后落地 {move.label}")) yield return step;

        float damage = initialHp - panel.player.stateManager.HP;
        Debug.Log($"B5 远距离空中攻击 {move.label}，出招前移 {advance:F2} 米，伤害 {damage:F0} HP。");
        if ((damage > 0f) != shouldHit)
            throw new InvalidOperationException($"{move.label} 的远距离命中结果与站位不符。");
    }

    /// <summary>在手动模式逐招运行跃劈检查，并加载实际大剑碰撞体。</summary>
    private static IEnumerator CheckOnlyLeapingDives()
    {
        var panel = Object.FindAnyObjectByType<EnemyCombatB4Panel>();
        var sword = panel.Sword;
        sword.GetComponent<GreatswordCombatBrain>().SetAutomatic(false);
        foreach (object step in Until(() => sword.IsReadyForMove && panel.player.actorController.IsInGroundState(),
            "双方完成开场")) yield return step;
        foreach (object step in CheckLeapingDive(panel, sword)) yield return step;
    }

    /// <summary>检查跃劈向锁定位置前冲、玩家绕开后仍落在原方向，以及墙体阻挡。</summary>
    private static IEnumerable CheckLeapingDive(EnemyCombatB4Panel panel, GreatswordEnemyController sword)
    {
        var trials = new[] { (1.05f, false, false), (2.20f, false, false), (2.20f, true, false), (2.20f, false, true) };
        foreach (var move in sword.moveCatalog.moves)
        {
            if (!GreatswordDecisionTree.IsLeapingDive(move.id)) continue;
            foreach (object step in CheckSingleLeapingDive(panel, sword, move.id, trials)) yield return step;
        }
    }

    /// <summary>对同一个下劈招式检查近身和中距离、侧移以及隔墙结果。</summary>
    private static IEnumerable CheckSingleLeapingDive(EnemyCombatB4Panel panel, GreatswordEnemyController sword,
        string moveId, (float Distance, bool Dodge, bool Wall)[] trials)
    {
        var blade = sword.Actor.weaponManager.WeaponHandleRight.GetComponentInChildren<BoxCollider>();
        var targetCollider = panel.player.battleManager.GetComponent<CapsuleCollider>();
        Vector3 originalBladeSize = blade.size;
        // 中央 35% 刀身参与判定，中点不必精确落入玩家碰撞体；实际扣血仍必须由真实接触产生。
        float centralRadius = originalBladeSize.y * Mathf.Abs(blade.transform.lossyScale.y) * .35f * .5f + .03f;
        Vector2 facingFlight = Vector2.zero;
        foreach (var (distance, dodge, wall) in trials)
        {
            var mark = new Vector3(distance < 1.2f ? 0.12f : 0f, 0f, distance);
            panel.Place(mark, wall);
            foreach (object step in Until(() => sword.transform.position.sqrMagnitude < 0.01f &&
                (panel.player.transform.position - mark).sqrMagnitude < 0.01f &&
                panel.wall.activeSelf == wall && sword.IsReadyForMove && !sword.animator.IsInTransition(0),
                "建立跃劈站位")) yield return step;
            panel.player.stateManager.HP = panel.player.stateManager.MaxHP;
            float hp = panel.player.stateManager.HP;
            if (!panel.RequestAirPreview(moveId))
                throw new InvalidOperationException("跃劈按钮没有接受本次请求。");
            if (dodge) panel.PositionPlayer(mark + Vector3.right * 2.1f);

            float peak = 0f;
            float forward = 0f;
            Vector2 airborneAdvance = Vector2.zero;
            float closestBladeGap = float.PositiveInfinity;
            Vector3 bladeErrorAtClosest = Vector3.zero;
            bool bladeMidpointReachedPlayer = false;
            bool sawMidpointWindow = false;
            float firstDamageGap = float.PositiveInfinity;
            foreach (object step in Until(() => sword.IsReadyForMove, "跃劈完成并回到地面"))
            {
                Vector3 position = sword.transform.position;
                peak = Mathf.Max(peak, position.y);
                forward = Mathf.Max(forward, position.z);
                if (position.y >= 0.45f && position.z > airborneAdvance.y)
                    airborneAdvance = new Vector2(position.x, position.z);

                if (blade.enabled)
                {
                    Vector3 expectedSize = new Vector3(originalBladeSize.x, originalBladeSize.y * .35f, originalBladeSize.z);
                    if ((blade.size - expectedSize).sqrMagnitude > .000001f)
                        throw new InvalidOperationException($"{moveId} 未使用规定的中央刀身范围。");
                    sawMidpointWindow = true;
                }

                if (panel.player.stateManager.HP < hp && float.IsPositiveInfinity(firstDamageGap))
                {
                    Vector3 strikingCenter = blade.transform.TransformPoint(blade.center);
                    firstDamageGap = Vector3.Distance(strikingCenter, targetCollider.ClosestPoint(strikingCenter));
                }

                if (!dodge && !wall && blade.enabled)
                {
                    Vector3 bladeCenter = blade.transform.TransformPoint(blade.center);
                    bladeMidpointReachedPlayer |= (bladeCenter - targetCollider.ClosestPoint(bladeCenter)).sqrMagnitude <= centralRadius * centralRadius;
                    Vector3 gap = bladeCenter - mark;
                    float horizontalGap = new Vector2(gap.x, gap.z).magnitude;
                    if (bladeCenter.y >= 0.05f && bladeCenter.y <= 1.8f && horizontalGap < closestBladeGap)
                    {
                        closestBladeGap = horizontalGap;
                        bladeErrorAtClosest = gap;
                    }
                }
                yield return step;
            }

            if (!sawMidpointWindow || blade.enabled || blade.size != originalBladeSize)
                throw new InvalidOperationException($"{moveId} 没有正确开启或恢复刀身碰撞范围。");
            if (!dodge && !wall)
            {
                Debug.Log($"跃劈扣血帧 {moveId}，站位 {distance:F2} 米，刀身中点到玩家受击体 {firstDamageGap:F3} 米。");
                if (firstDamageGap > centralRadius + .10f)
                    throw new InvalidOperationException($"{moveId} 未在刀身中点附近产生伤害。");
                Debug.Log($"跃劈刀身中点 {moveId}，距离 {distance:F2} 米，最近水平偏差 {closestBladeGap:F2} 米，偏移 {bladeErrorAtClosest.ToString("F2")}，进入玩家碰撞体 {bladeMidpointReachedPlayer}。");
                if (closestBladeGap > centralRadius + targetCollider.radius * Mathf.Abs(targetCollider.transform.lossyScale.x) ||
                    !bladeMidpointReachedPlayer)
                    throw new InvalidOperationException($"{moveId} 的刀身中点没有对准 {distance:F2} 米处的玩家。");
                if (distance > 2f) facingFlight = airborneAdvance;
            }
            float damage = hp - panel.player.stateManager.HP;
            if (peak < 0.90f || peak > 1.15f || Mathf.Abs(sword.transform.position.y) > 0.12f ||
                (wall ? forward >= 0.80f : distance > 2f && airborneAdvance.y < 0.55f) ||
                (dodge && Vector2.Distance(airborneAdvance, facingFlight) > 0.10f) || (damage > 0f) != (!dodge && !wall))
                throw new InvalidOperationException($"跃劈检查未通过，招式 {moveId}，距离 {distance:F2}，躲避 {dodge}，隔墙 {wall}，高度 {peak:F2}，空中位移 {airborneAdvance.ToString("F2")}，前移 {forward:F2}，伤害 {damage:F0}。");
            Debug.Log($"跃劈检查通过，招式 {moveId}，距离 {distance:F2} 米，躲避 {dodge}，隔墙 {wall}，高度 {peak:F2} 米，空中位移 {airborneAdvance.ToString("F2")}，总前移 {forward:F2} 米，伤害 {damage:F0} HP。");
            foreach (object step in Until(() => panel.player.actorController.IsInGroundState(), "玩家结束受击")) yield return step;
        }
    }

    /// <summary>让行为树对站地玩家选择突进、预选下劈和近身空中招式，检查轮换、伤害和实际腾空时间。</summary>
    private static IEnumerable CheckGroundedAirFollowups(EnemyCombatB4Panel panel,
        GreatswordEnemyController sword, GreatswordCombatBrain brain)
    {
        var trials = new[] { (1.90f, "出招：空中突进斩"), (1.90f, "起跳前预选的下劈"), (1.15f, "空中四连斩或旋风斩") };
        foreach (var (distance, action) in trials)
        {
            var position = new Vector3(0f, 0f, distance);
            panel.Place(position);
            foreach (object step in Until(() => sword.transform.position.sqrMagnitude < 0.01f &&
                (panel.player.transform.position - position).sqrMagnitude < 0.01f &&
                sword.IsReadyForMove && !sword.animator.IsInTransition(0), "建立站地玩家的空中选招试验站位")) yield return step;
            panel.player.stateManager.HP = panel.player.stateManager.MaxHP;
            float hp = panel.player.stateManager.HP;
            brain.SetAutomatic(true);
            if (!sword.TryStartPlannedJump("Attack_Air_to_Floor_02", false, position))
                throw new InvalidOperationException("低起跳自动选招无法启动。");

            float liftAt = -1f;
            float landingAt = -1f;
            float peak = 0f;
            foreach (object step in Until(() => sword.IsReadyForMove, "低起跳自动选招后恢复地面"))
            {
                float height = sword.transform.position.y;
                peak = Mathf.Max(peak, height);
                if (height > 0.10f && liftAt < 0f) liftAt = Time.time;
                if (height <= 0.10f && liftAt >= 0f && landingAt < 0f) landingAt = Time.time;
                if (sword.PlannedAirMove == null && sword.IsInAttackState() && brain.IsAutomatic)
                {
                    if (!brain.LastIntent.Contains(action))
                        throw new InvalidOperationException($"低起跳应选择 {action}，实际为 {brain.LastIntent}。");
                    brain.SetAutomatic(false);
                }
                yield return step;
            }

            if (brain.IsAutomatic || panel.player.stateManager.HP >= hp || liftAt < 0f || landingAt < 0f || peak > 1f)
                throw new InvalidOperationException($"低起跳 {action} 未通过选招、命中或落地检查。");
            if (landingAt - liftAt > 2.5f)
                throw new InvalidOperationException($"低起跳 {action} 腾空过久，耗时 {landingAt - liftAt:F2} 秒。");
            Debug.Log($"低起跳自动选招 {action} 正面 {distance:F2} 米，最高离地 {peak:F2} 米，腾空 {landingAt - liftAt:F2} 秒，伤害 {hp - panel.player.stateManager.HP:F0} HP");
            foreach (object step in Until(() => panel.player.actorController.IsInGroundState(), "玩家结束受击")) yield return step;
        }
    }

    /// <summary>在相同的低起跳下检查复杂空中招式，记录地面目标和跳跃高度目标的伤害。</summary>
    private static IEnumerable MeasureGreatswordAirMoves(EnemyCombatB4Panel panel, GreatswordEnemyController sword)
    {
        var trials = new[]
        {
            ("Attack_Up_Air_To_Air", 1.15f), ("Combo_Attack_Air_All", 1.15f),
            ("Tornado_Attack_Air", 1.15f), ("Dash_Air_Attack", 1.90f),
            ("Dash_Air_Attack", 2.20f)
        };
        var target = panel.player;
        var targetBody = target.GetComponent<Rigidbody>();
        foreach (var (move, distance) in trials)
        foreach (float targetHeight in new[] { 0f, 0.30f })
        {
            var position = new Vector3(0f, 0f, distance);
            panel.Place(position);
            foreach (object step in Until(() => sword.transform.position.sqrMagnitude < 0.01f &&
                (target.transform.position - position).sqrMagnitude < 0.01f &&
                sword.IsReadyForMove && !sword.animator.IsInTransition(0), "固定空中招式试验站位")) yield return step;
            target.stateManager.HP = target.stateManager.MaxHP;
            float hp = target.stateManager.HP;
            if (!sword.TryStartJump()) throw new InvalidOperationException($"空中试验无法起跳 {move}");
            float liftAt = -1f;
            foreach (object step in Until(() => sword.CheckState("GreatswordAirReady") && !sword.animator.IsInTransition(0),
                "低起跳进入空中等待"))
            {
                if (liftAt < 0f && sword.transform.position.y > 0.10f) liftAt = Time.time;
                yield return step;
            }

            var constraints = targetBody.constraints;
            if (targetHeight > 0f)
            {
                targetBody.constraints = RigidbodyConstraints.FreezeAll;
                panel.PositionPlayer(position + Vector3.up * targetHeight);
            }
            float height = sword.transform.position.y;
            if (!sword.TryStartMove(move, airTargetPosition: target.transform.position))
                throw new InvalidOperationException($"无法提交空中试验 {move}");
            if (move == GreatswordDecisionTree.AirUppercut)
                foreach (object step in WaitForUppercutDive(sword)) yield return step;
            float landingAt = -1f;
            foreach (object step in Until(() => sword.IsReadyForMove, "复杂空中招式试验落地"))
            {
                if (landingAt < 0f && sword.transform.position.y <= 0.10f) landingAt = Time.time;
                yield return step;
            }
            targetBody.constraints = constraints;
            if (target.stateManager.HP >= hp)
                throw new InvalidOperationException($"低起跳 {move} 未命中正面 {distance:F2} 米的目标，目标高度 {targetHeight:F2} 米。");
            float airTime = landingAt - liftAt;
            if (move == "Combo_Attack_Air_All" && targetHeight == 0f && (liftAt < 0f || landingAt < 0f || airTime > 2.5f))
                throw new InvalidOperationException($"站地玩家面前的空中四连斩腾空过久，耗时 {airTime:F2} 秒。");
            Debug.Log($"低起跳招式试验 {move} 正面 {distance:F2} 米，Boss 离地 {height:F2} 米，目标高度 {targetHeight:F2} 米，腾空 {airTime:F2} 秒，伤害 {hp - target.stateManager.HP:F0} HP");
            foreach (object step in Until(() => target.actorController.IsInGroundState(), "玩家恢复地面")) yield return step;
        }
    }

    /// <summary>让三种下劈分别攻击固定的地面站位，记录伤害、实际离地高度和前冲距离。</summary>
    private static IEnumerable MeasureGreatswordDives(EnemyCombatB4Panel panel, GreatswordEnemyController sword)
    {
        string[] moves = { "Attack_Air_to_Floor_01", "Attack_Air_to_Floor_02", "Attack_Air_to_Floor_03" };
        var body = sword.GetComponent<Rigidbody>();
        foreach (string move in moves)
        foreach (float distance in new[] { 1.4f, 1.85f, 2.2f })
        {
            var playerPosition = new Vector3(0f, 0f, distance);
            panel.Place(playerPosition);
            foreach (object step in Until(() => sword.transform.position.sqrMagnitude < 0.01f &&
                (panel.player.transform.position - playerPosition).sqrMagnitude < 0.01f &&
                sword.IsReadyForMove && !sword.animator.IsInTransition(0), "固定下劈试验站位")) yield return step;
            panel.player.stateManager.HP = panel.player.stateManager.MaxHP;
            float hp = panel.player.stateManager.HP;
            Vector3 origin = sword.transform.position;
            float peakHeight = 0f;
            float advance = 0f;
            bool sawAttack = false;
            if (!sword.TryStartPlannedJump(move, false, playerPosition))
                throw new InvalidOperationException($"下劈试验无法起跳 {move}");
            foreach (object step in Until(() => sword.IsReadyForMove, "测量下劈完成并落地"))
            {
                Vector3 offset = sword.transform.position - origin;
                peakHeight = Mathf.Max(peakHeight, offset.y);
                advance = Mathf.Max(advance, offset.z);
                sawAttack |= sword.IsInAttackState();
                if (sword.CheckState($"Pack_{move}_End") && offset.y > 0.20f && body.linearVelocity.y > -0.25f)
                    throw new InvalidOperationException($"下劈 {move} 收势时在离地 {offset.y:F2} 米处停止下落。");
                yield return step;
            }

            if (!sawAttack) throw new InvalidOperationException($"控制器没有执行预选下劈 {move}");
            if (Mathf.Abs(sword.transform.position.y - origin.y) > 0.12f)
                throw new InvalidOperationException($"下劈 {move} 恢复地面行动时仍未贴近地面。");
            if (hp == panel.player.stateManager.HP)
                throw new InvalidOperationException($"下劈试验 {move} 未命中正面 {distance:F2} 米的地面玩家。");
            Debug.Log($"下劈测量 {move} 距离 {distance:F2} 米，最高离地 {peakHeight:F2} 米，前冲 {advance:F2} 米，伤害 {hp - panel.player.stateManager.HP:F0} HP");
            foreach (object step in Until(() => panel.player.actorController.IsInGroundState(), "玩家结束受击"))
                yield return step;
        }
    }

    /// <summary>让旋转连扫进入真实冷却，确认石像从左前方盲区转向并接上可用的近战招式。</summary>
    private static IEnumerable CheckGolemTurn(GolemEnemyController golem, GolemCombatBrain brain, ActorManager player)
    {
        PlacePlayerAtGolemFlank(golem, player);
        brain.ResetDecisionsForPlacement();
        brain.SetAutomatic(true);
        foreach (object step in Until(() => brain.LastAttack == "旋转连扫", "左前方先触发旋转连扫")) yield return step;
        brain.SetAutomatic(false);
        foreach (object step in Until(() => golem.IsReady && !brain.IsRecovering, "旋转连扫收招与反打时间结束")) yield return step;

        PlacePlayerAtGolemFlank(golem, player);
        Vector3 originalFacing = golem.PlayerModel.transform.forward;
        brain.SetAutomatic(true);
        foreach (object step in Until(() => brain.LastAction == "转向玩家", "旋转连扫冷却时主动转向")) yield return step;
        foreach (object step in Until(() => brain.LastAttack != "旋转连扫", "转到能覆盖玩家的方向后换用近战招式")) yield return step;
        foreach (object step in Until(golem.IsInAttackState, "转向后进入攻击动画")) yield return step;
        if (Vector3.Angle(originalFacing, golem.PlayerModel.transform.forward) < 2f)
            throw new InvalidOperationException("左前方站位需要经过实际转向。");
        Debug.Log($"石像 Play 通过：旋转连扫冷却时从左前方约 37° 转向，换用{brain.LastAttack}。");
    }

    /// <summary>以石像当前朝向为准，将玩家放在左前方 37 度、约 1.35 米处。</summary>
    private static void PlacePlayerAtGolemFlank(GolemEnemyController golem, ActorManager player)
    {
        Vector3 direction = Quaternion.AngleAxis(-37f, Vector3.up) * golem.PlayerModel.transform.forward;
        PositionPlayer(player, golem.transform.position + direction * 1.35f, golem.transform.position);
    }

    /// <summary>等待真实播放条件，超时后报告具体没有满足的条件。</summary>
    private static IEnumerable Until(Func<bool> condition, string detail)
    {
        float stop = Time.realtimeSinceStartup + 15f;
        while (!condition())
        {
            if (Time.realtimeSinceStartup >= stop) throw new InvalidOperationException(detail);
            yield return null;
        }
    }

    /// <summary>把玩家放在指定位置以重复建立实战站位，保留玩家战斗组件和碰撞。</summary>
    private static void PositionPlayer(ActorManager player, Vector3 position, Vector3 opponent)
    {
        var body = player.GetComponent<Rigidbody>();
        Quaternion facing = Quaternion.LookRotation(Vector3.ProjectOnPlane(opponent - position, Vector3.up));
        player.actorController.ResetGameplayForInventory();
        body.position = position;
        body.rotation = facing;
        body.linearVelocity = Vector3.zero;
        player.transform.SetPositionAndRotation(position, facing);
        player.actorController.PlayerModel.transform.localRotation = Quaternion.identity;
        Physics.SyncTransforms();
    }
}


/// <summary>测试期间在玩家控制器之前写入移动输入，玩家控制器负责动画、速度和碰撞。</summary>
[DefaultExecutionOrder(-10000)]
public sealed class GreatswordComboRunProbe : MonoBehaviour
{
    /// <summary>接收方向和奔跑请求的原玩家输入代理。</summary>
    public InputManager Input;
    /// <summary>绕行时使用的大剑兵位置。</summary>
    public Transform Enemy;
    /// <summary>0 站定，1 左右往返，2 右左往返，3 斜向往返，4 顺时针绕行，5 逆时针绕行。</summary>
    public int Route;
    /// <summary>演示时使用半幅方向输入慢走，便于观察每刀转向。</summary>
    public bool SlowWalk;
    /// <summary>画面上显示的当前招式名称。</summary>
    public string MoveLabel;
    /// <summary>画面上显示的当前挥刀阶段。</summary>
    public string Phase = "准备出招";
    /// <summary>当前连段已完成的各刀伤害记录。</summary>
    public string HitResults = "";

    /// <summary>在游戏画面右侧显示路线、刀数和命中结果，支持随时停止演示。</summary>
    private void OnGUI()
    {
        string route = Route switch
        {
            0 => "玩家站定",
            1 => "正面左侧弧线跑 → 折返",
            2 => "正面右侧弧线跑 → 折返",
            3 => "斜向拉开 → 弧线折返",
            4 => "顺时针绕敌跑动",
            _ => "逆时针绕敌跑动"
        };
        float width = Mathf.Min(320f, Screen.width * 0.43f);
        GUILayout.BeginArea(new Rect(Screen.width - width - 12f, 12f, width, 280f), GUI.skin.box);
        GUILayout.Label("连段追踪演示");
        GUILayout.Label(MoveLabel);
        GUILayout.Label(SlowWalk ? route.Replace("跑", "走") : route);
        if (SlowWalk) GUILayout.Label("慢走约 1.5 米/秒");
        GUILayout.Space(8f);
        GUILayout.Label(Phase);
        if (Blocked) GUILayout.Label("本组无效 · 玩家被阻挡或未能跑动");
        else if (Input != null && !Input.inputEnabled) GUILayout.Label("玩家受击或动作受限 · 暂停移动验证");
        GUILayout.Label($"左右路程 {XTravel:F2} 米   前后路程 {ZTravel:F2} 米");
        GUILayout.Label(HitResults);
        GUILayout.FlexibleSpace();
        GUILayout.Label("观察后几刀的转向。每组结束会重置站位。");
        if (GUILayout.Button("停止演示")) EditorApplication.ExitPlaymode();
        GUILayout.EndArea();
    }

    /// <summary>本组持续受到身体阻挡或无法执行移动输入。</summary>
    public bool Blocked;
    /// <summary>玩家在正面弧线实际到达边界后折返的次数。</summary>
    public int Reversals;
    /// <summary>玩家实际移动产生的累计绕行角度，排除敌人自身位移。</summary>
    public float OrbitDegrees;
    /// <summary>最近连续无法移动的时间。</summary>
    private float blockedSeconds;
    /// <summary>上一帧记录的玩家相对敌人的水平向量。</summary>
    private Vector3 previousRadial;
    /// <summary>双方身体半径之和，用于预留横移空间。</summary>
    private float bodySeparation;

    /// <summary>实际在有效跑动输入下走过的水平路径长度。</summary>
    public float Travel;
    /// <summary>实际沿世界左右方向走过的距离。</summary>
    public float XTravel;
    /// <summary>实际沿世界前后方向走过的距离。</summary>
    public float ZTravel;
    /// <summary>在每个实际游戏帧结束后测得的大剑兵最大转速。</summary>
    public float MaxTurnSpeed;
    /// <summary>上一游戏帧结束时的大剑兵模型朝向。</summary>
    private Quaternion? lastEnemyFacing;

    /// <summary>每个游戏帧只测量一次朝向，避免编辑器更新与游戏帧时间不同步。</summary>
    private void LateUpdate()
    {
        if (Enemy == null) return;
        Quaternion facing = Enemy.GetComponent<GreatswordEnemyController>().PlayerModel.transform.rotation;
        if (lastEnemyFacing.HasValue && Time.deltaTime > 0f)
        {
            float speed = Mathf.Abs(Mathf.DeltaAngle(lastEnemyFacing.Value.eulerAngles.y, facing.eulerAngles.y)) / Time.deltaTime;
            MaxTurnSpeed = Mathf.Max(MaxTurnSpeed, speed);
            if (speed > 280f) Debug.Log($"COMBO TURN SPIKE route={Route} before={lastEnemyFacing.Value.eulerAngles.y:F3} after={facing.eulerAngles.y:F3} dt={Time.deltaTime:F6} state={Enemy.GetComponent<GreatswordEnemyController>().animator.GetCurrentAnimatorStateInfo(0).shortNameHash}");
        }
        lastEnemyFacing = facing;
    }

    /// <summary>上一帧玩家位置，仅用于测量。</summary>
    private Vector3 previous;
    /// <summary>测试开始时的敌人正前方，用于固定弧线左右边界。</summary>
    private Vector3 front = Vector3.forward;
    /// <summary>当前往返方向，到边界后反向。</summary>
    private float side;
    /// <summary>经过平滑的方向输入。</summary>
    private Vector3 movement;

    /// <summary>保存起始站位，玩家后续位移由正常控制器执行。</summary>
    private void Awake()
    {
        previous = transform.position;
    }

    /// <summary>按指定路线持续跑动，记录实际位移。</summary>
    private void Update()
    {
        Vector3 delta = Vector3.ProjectOnPlane(transform.position - previous, Vector3.up);
        previous = transform.position;
        if (Input == null || Enemy == null) return;
        Vector3 radial = Vector3.ProjectOnPlane(transform.position - Enemy.position, Vector3.up);
        if (bodySeparation <= 0f)
        {
            front = Enemy.forward;
            var playerBody = GetComponent<CapsuleCollider>();
            var enemyBody = Enemy.GetComponent<CapsuleCollider>();
            bodySeparation = Mathf.Max(playerBody.bounds.extents.x, playerBody.bounds.extents.z) +
                Mathf.Max(enemyBody.bounds.extents.x, enemyBody.bounds.extents.z);
        }
        if (Input.inputEnabled && movement.sqrMagnitude > 0.1f && Vector3.Dot(delta, movement) > 0f)
        {
            Travel += delta.magnitude;
            XTravel += Mathf.Abs(delta.x);
            ZTravel += Mathf.Abs(delta.z);
            if (previousRadial.sqrMagnitude > 0.01f)
                OrbitDegrees += Vector3.SignedAngle(previousRadial, previousRadial + delta, Vector3.up);
        }
        previousRadial = radial;
        bool stopped = radial.magnitude < bodySeparation + 0.08f ||
            (Input.inputEnabled && movement.sqrMagnitude > 0.05f && delta.magnitude < 0.3f * Time.deltaTime);
        blockedSeconds = Route != 0 && stopped ? blockedSeconds + Time.deltaTime : 0f;
        Blocked |= blockedSeconds > 0.25f;
        if (side == 0f) side = Route == 1 ? -1f : 1f;

        Vector3 direction = Vector3.zero;
        if (Route != 0 && radial.sqrMagnitude > 0.001f)
        {
            float angle = Vector3.SignedAngle(front, radial, Vector3.up);
            if (Route <= 3 && angle * side >= 35f)
            {
                side = -side;
                Reversals++;
            }
            float orbitSide = Route >= 4 ? (Route == 4 ? 1f : -1f) : side;
            Vector3 outward = radial.normalized;
            Vector3 tangent = Vector3.Cross(Vector3.up, outward) * orbitSide;
            // 用连续弧线绕过敌人的身体。敌人前冲时，提高向外的移动分量以留出通道。
            float radius = Mathf.Max(1.9f, bodySeparation + 0.65f);
            if (Route == 3) radius += 0.35f * Mathf.Sin(angle * Mathf.Deg2Rad);
            direction = tangent + outward * Mathf.Clamp((radius - radial.magnitude) * 4f, -1f, 3f);
            direction.Normalize();
        }
        float inputScale = SlowWalk ? 0.5f : 1f;
        movement = Vector3.MoveTowards(movement, direction * inputScale, (SlowWalk ? 3f : 12f) * Time.deltaTime);
        Input.DirectionVector = Input.inputEnabled ? movement : Vector3.zero;
        Input.DirectionMagnitude = Input.DirectionVector.magnitude;
        Input.run = !SlowWalk && Input.DirectionMagnitude > 0f;
    }

    /// <summary>测试完成或停止时释放移动请求。</summary>
    private void OnDestroy()
    {
        if (Input == null) return;
        Input.DirectionVector = Vector3.zero;
        Input.DirectionMagnitude = 0f;
        Input.run = false;
    }
}
