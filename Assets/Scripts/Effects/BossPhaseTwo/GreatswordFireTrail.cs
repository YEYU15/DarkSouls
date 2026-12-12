using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>在攻击窗口记录刃面内外两点，把上一小段刀路画成逐渐熄灭的火弧。</summary>
[DefaultExecutionOrder(200)]
public sealed class GreatswordFireTrail : MonoBehaviour
{
    /// <summary>横扫经过后，单段火带在空中消退的时间，单位为秒。</summary>
    private const float SweepLifetime = .89f;
    /// <summary>下劈经过后，单段余焰可见的最长时间，单位为秒。</summary>
    private const float DiveLifetime = .715f;
    /// <summary>限制高帧率下的采样数量，每秒最多记录 120 组位置。</summary>
    private const float Interval = 1f / 120f;
    /// <summary>一帧内刃段在世界中的位置，以及它属于哪一次挥刀。</summary>
    private struct Sample
    {
        /// <summary>刃段内侧的世界位置。</summary>
        public Vector3 inner;
        /// <summary>刃段外侧的世界位置。</summary>
        public Vector3 outer;
        /// <summary>记录两点的游戏时间。</summary>
        public float time;
        /// <summary>本次攻击开始采样的时间，用于淡化火弧末端。</summary>
        public float start;
        /// <summary>从本刀起点到当前采样的剑尖路程，用来把卷焰纹理固定在挥过的位置。</summary>
        public float distance;
        /// <summary>攻击窗口编号，避免两次挥刀之间出现连线。</summary>
        public int stroke;
        /// <summary>这一刀的余焰收紧程度，零是宽横扫，一是短促上挑。</summary>
        public float compactness;
        /// <summary>记录这段旧刀路是否来自向前的奔袭刺击。</summary>
        public bool thrust;
        /// <summary>实际开窗时剑弧最亮，纯视觉的起手和连段保留较暗的弧线。</summary>
        public float arcLight;
    }
    /// <summary>剑火组件提供的刃段内侧局部坐标。</summary>
    private Vector3 inner;
    /// <summary>实际刃根的局部位置，触地查询覆盖的刃段比火弧稍长。</summary>
    private Vector3 contactInner;
    /// <summary>剑火组件提供的剑尖局部坐标。</summary>
    private Vector3 outer;
    /// <summary>取自同一把武器的碰撞体，仅用于读取实际攻击窗。</summary>
    private Collider attackWindow;
    /// <summary>上次采样时窗口是否开启。</summary>
    private bool wasOpen;
    /// <summary>本次挥刀的编号。</summary>
    private int stroke;
    /// <summary>当前攻击开始采样的时间，单位为秒。</summary>
    private float strokeStart;
    /// <summary>存活的采样，顺序从最旧到最新。</summary>
    private readonly List<Sample> samples = new(24);
    /// <summary>同一网格里存放贴刃亮弧与沿路错开放置的余焰。</summary>
    private readonly List<Vector3> vertices = new(160);
    /// <summary>亮弧记录经过的秒数，余焰记录点火后的寿命比例；其余分量记录截面位置、末端淡化和刀路距离。</summary>
    private readonly List<Vector4> uvs = new(160);
    /// <summary>记录火瓣边缘、纹理偏移、爆发进度和内外层。</summary>
    private readonly List<Vector4> flameCorners = new(320);
    /// <summary>每个火团的横向半轴，单位为世界空间的米。亮弧不使用该值。</summary>
    private readonly List<Vector3> flameWidths = new(320);
    /// <summary>从火团中心指向火冠的半轴，确定上翻方向和高度。</summary>
    private readonly List<Vector3> flameHeights = new(320);
    /// <summary>每段刀弧用五个点撑出弯曲截面。</summary>
    private const int ArcColumns = 5;
    /// <summary>本刀弧光在刃段上的位置。下劈取实际攻击盒中心，横扫取刃段外侧。</summary>
    private float arcCenter = .65f;
    /// <summary>上一段亮弧的起始顶点，插入余焰时仍能接到正确的弧段。</summary>
    private int previousArc;
    /// <summary>沿剑尖路程每隔这么多米留一束余焰，和渲染帧率无关。</summary>
    private const float FlameSpacing = .42f;
    /// <summary>只在同一次挥刀的相邻采样之间绘制面片。</summary>
    private readonly List<int> indices = new(480);
    /// <summary>整场战斗重复使用的动态网格。</summary>
    private Mesh mesh;
    /// <summary>只在有可见面片时启用的渲染器。</summary>
    private MeshRenderer ribbon;
    /// <summary>下劈动作进入后等待一次刀刃近地，打断和收招时撤销。</summary>
    private bool diving;
    /// <summary>二阶段下劈二已开始出刀，火弧正在等待实际攻击窗接手采样。</summary>
    private bool leadingDiveTrail;
    /// <summary>最近一次开窗设置的余焰收紧程度，随实际刀位存入采样。</summary>
    private float compactness;
    /// <summary>当前末段允许的爆发强度，零表示无需检测接触。</summary>
    private float impactStrength;
    /// <summary>本次末段允许剑刃与地面之间保留的距离，单位为米。</summary>
    private float impactClearance;
    /// <summary>当前开窗的动作编号，用于区分剑刃、脚掌和刺击的方向。</summary>
    private int swingSlot;
    /// <summary>持剑者的 Animator 提供旋转攻击、配对处决的动画时间和脚骨。</summary>
    private Animator fighter;
    /// <summary>持剑者提供当前攻击是否仍然有效。</summary>
    private GreatswordEnemyController owner;
    /// <summary>开始检测落点的游戏时间，空中四连斩的最后一窗含两次下摆。</summary>
    private float impactFrom;
    /// <summary>允许继续找落点的截止时间，避免收剑时误触发。</summary>
    private float impactUntil;
    /// <summary>上一帧刃段内侧的世界位置，接触时用于回算落点。</summary>
    private Vector3 previousInner;
    /// <summary>上一帧剑尖的世界位置，接触时用于回算落点。</summary>
    private Vector3 previousOuter;
    /// <summary>本刀保留的时长，横扫允许余焰上翻，下劈只保留短弧。</summary>
    private float strokeLife = SweepLifetime;
    /// <summary>用真实地面的平面方程控制火弧靠地一侧的渐隐。</summary>
    private MaterialPropertyBlock settings;
    /// <summary>当前刀路下方的地面平面。低扫时用它将火根留在地表。</summary>
    private Vector4 floorPlane;
    /// <summary>只查询可支撑角色的地面。</summary>
    private int groundMask;
    /// <summary>复用的触地火和暖光，第一次触地时创建。</summary>
    private GreatswordGroundFlame groundFlame;
    /// <summary>触地时复用剑上的世界空间火星。</summary>
    private ParticleSystem sparks;

    /// <summary>控制器开始下劈或退出动作时更新状态，起跳和普通横扫不会触发落点火。</summary>
    public void SetDiving(bool value)
    {
        diving = value;
        leadingDiveTrail = false;
        impactStrength = 0f;
    }
    /// <summary>下劈二的出刀事件到达时开始视觉采样，只在控制器仍处于下劈动作时生效。</summary>
    public void BeginDiveTrail()
    {
        leadingDiveTrail = diving;
        compactness = .32f;
    }

    /// <summary>开窗时读取招式和剪辑时间。只有跃劈和经过核对的连斩末段会检查地面接触。</summary>
    public void BeginSwing(int slot, float clipTime)
    {
        swingSlot = slot;
        compactness = slot switch
        {
            -1 or 14 => .60f,
            5 => .38f,
            6 => .42f,
            7 or 8 or 13 => .86f,
            9 => .53f,
            11 or 12 => .48f,
            16 or 17 or 18 => .32f,
            _ => 0f
        };

        // 同一段连招剪辑有多次开窗，末段时间在正式剪辑和验收剪辑中一致。
        impactStrength = slot switch
        {
            -1 => 1.18f,
            1 when clipTime >= 2.18f => 1.04f,
            2 when clipTime >= 172f / 60f - .001f => .64f,
            3 when clipTime >= 2.03f => .84f,
            4 when clipTime >= 3.65f => .93f,
            11 when clipTime >= 148f / 60f - .001f => .91f,
            16 => .81f,
            17 => 1f,
            18 => .90f,
            _ => 0f
        };
        if (impactStrength > 0f && !diving) compactness = .58f;
        impactClearance = slot == 17 ? .22f : slot is 16 or 18 ? .27f : .31f;
        impactFrom = Time.time + (slot == 1 ? .32f : slot == 11 ? .20f : 0f);
        impactUntil = Time.time + (slot == 1 ? .76f : slot is 16 or 17 or 18 ? .43f : .37f);
    }
    /// <summary>上挑期间剑刃首次掠地的位置，剑离地后与最后一个交点确定铺火方向。</summary>
    private Vector3 liftStart;
    /// <summary>本次上挑最后一个剑刃与地表的交点。</summary>
    private Vector3 liftEnd;
    /// <summary>当前挥剑已有连续的地表交点，等待剑尖挑起。</summary>
    private bool tracingLift;

    /// <summary>记录上挑时实际刃段与地面的交点。剑离地后从这段旧路向上翻火。</summary>
    private void TraceLift(Vector3 heel, Vector3 tip)
    {
        Vector3 normal = floorPlane;
        float a = Vector3.Dot(normal, heel) + floorPlane.w;
        float b = Vector3.Dot(normal, tip) + floorPlane.w;
        if (Mathf.Min(a, b) <= .10f && Mathf.Max(a, b) >= -.12f)
        {
            Vector3 edge = Vector3.Lerp(heel, tip, Mathf.Abs(a-b) > .001f ? Mathf.Clamp01(a / (a-b)) : .5f);
            edge -= normal * (Vector3.Dot(normal, edge) + floorPlane.w);
            if (!tracingLift) liftStart = edge;
            liftEnd = edge;
            tracingLift = true;
        }
        else if (tracingLift && b > .10f)
        {
            tracingLift = false;
            if (Physics.Raycast(liftStart + normal * .45f, -normal, out var hit, .90f, groundMask, QueryTriggerInteraction.Ignore))
            {
                Vector3 path = Vector3.ProjectOnPlane(liftEnd - hit.point, hit.normal);
                impactStrength = 1f;
                PlayContact(hit, path.normalized, path, true);
            }
        }
    }

    /// <summary>首次点火时设置采样位置、实际攻击窗口和火弧材质。</summary>
    public void Configure(Vector3 root, Vector3 tip, Collider window, Material material, ParticleSystem sparkSource)
    {
        contactInner = root;
        inner = Vector3.Lerp(root, tip, .29f);
        outer = Vector3.Lerp(root, tip, .995f);
        attackWindow = window;
        owner = GetComponentInParent<GreatswordEnemyController>();
        fighter = owner.animator;
        groundMask = LayerMask.GetMask("Ground");
        settings = new MaterialPropertyBlock();
        mesh = new Mesh { name = "W16 挥剑火弧" };
        mesh.MarkDynamic();
        gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        ribbon = gameObject.AddComponent<MeshRenderer>();
        ribbon.sharedMaterial = material;
        ribbon.shadowCastingMode = ShadowCastingMode.Off;
        ribbon.receiveShadows = false;
        ribbon.enabled = false;
        sparks = sparkSource;
    }

    /// <summary>按动画状态记录每次主动挥剑的起止秒数。状态哈希只在初始化时计算一次。</summary>
    private static readonly Dictionary<int, float[]> strokesByState = new()
    {
        [Animator.StringToHash("GreatswordAttack")] = new[] { 0.12f, 0.46f },
        [Animator.StringToHash("GreatswordComboSecond")] = new[] { 0.09f, 0.50f },
        [Animator.StringToHash("GreatswordRush")] = new[] { 0.12f, 0.56f },
        [Animator.StringToHash("Pack_Run_Attack_02")] = new[] { 0.04f, 0.30f },
        [Animator.StringToHash("Pack_Combo_Attack_01_All")] = new[] { 0.11f, 0.46f, 0.67f, 1.18f, 1.36f, 1.82f, 2.06f, 2.43f, 2.66f, 2.86f },
        [Animator.StringToHash("Pack_Combo_Attack_02_All")] = new[] { 0.04f, 0.66f, 0.84f, 1.48f, 1.65f, 2.07f, 2.62f, 3.08f },
        [Animator.StringToHash("Pack_Combo_Attack_03_All")] = new[] { 0.10f, 0.46f, 0.65f, 1.05f, 1.25f, 1.65f, 1.85f, 2.38f },
        [Animator.StringToHash("Pack_Combo_Attack_04_All")] = new[] { 0.04f, 0.44f, 0.90f, 1.50f, 3.48f, 3.96f },
        [Animator.StringToHash("Pack_Attack_Up")] = new[] { 0.08f, 0.40f },
        [Animator.StringToHash("Pack_Attack_Up_Floor_To_Air")] = new[] { 0.08f, 0.40f },
        [Animator.StringToHash("Pack_Attack_Up_Air_To_Air")] = new[] { 0.08f, 0.40f },
        [Animator.StringToHash("Pack_Dash_Air_Attack")] = new[] { 0.09f, 0.44f },
        [Animator.StringToHash("Pack_Parry_Counter_Attack")] = new[] { 0.19f, 0.66f, 0.80f, 1.23f, 2.34f, 2.75f },
        [Animator.StringToHash("Pack_Combo_Attack_Air_All")] = new[] { 0.07f, 0.37f, 0.52f, 0.87f, 1.12f, 1.60f, 1.82f, 2.49f },
        [Animator.StringToHash("Pack_Attack_Air_to_Floor_01_End")] = new[] { 0.00f, 0.34f },
        [Animator.StringToHash("Pack_Attack_Air_to_Floor_02_End")] = new[] { 0.00f, 0.24f },
        [Animator.StringToHash("Pack_Attack_Air_to_Floor_03_End")] = new[] { 0.00f, 0.24f },
        [Animator.StringToHash("Execution_01")] = new[] { 0.06f, 0.25f, 0.63f, 1.25f },
        [Animator.StringToHash("Execution_02")] = new[] { 0.55f, 0.80f },
        [Animator.StringToHash("Execution_03")] = new[] { 0.12f, 0.95f },
    };

    /// <summary>在剑开始主动挥动时就采样刀路。收势、停剑和踏地不会延长前一刀。</summary>
    private bool HasVisualStroke()
    {
        if (!owner.ShowsAttackFlame) return false;
        var state = fighter.GetCurrentAnimatorStateInfo(0);
        float t = owner.AttackAnimationSeconds(state);
        if (strokesByState.TryGetValue(state.shortNameHash, out float[] strokes))
        {
            for (int i = 0; i < strokes.Length; i += 2)
                if (t >= strokes[i] && t <= strokes[i + 1]) return true;
            return false;
        }
        if (state.IsName("Pack_Attack_Air_to_Floor_02_Start")) return t >= .14f;
        if (state.IsName("Pack_Attack_Air_to_Floor_03_Start")) return t >= .23f;
        if (state.IsName("Pack_Attack_Air_to_Floor_02_Loop") || state.IsName("Pack_Attack_Air_to_Floor_03_Loop")) return true;
        if (state.IsName("Pack_Tornado_Attack_Start") || state.IsName("Pack_Tornado_Attack_Air_Start")) return t >= .04f;
        if (state.IsName("Pack_Tornado_Attack_Loop") || state.IsName("Pack_Tornado_Attack_Air_Loop")) return true;
        return (state.IsName("Pack_Tornado_Attack_End") || state.IsName("Pack_Tornado_Attack_Air_End")) && t <= .35f;
    }

    /// <summary>在扛剑和握腕修正结束后记录刀路，关闭攻击窗后只让旧火弧淡出。</summary>
    private void LateUpdate()
    {
        float now = Time.time;
        while (samples.Count > 0 && now - samples[0].time >= strokeLife) samples.RemoveAt(0);
        bool damaging = attackWindow.enabled && attackWindow.gameObject.activeInHierarchy;
        if (damaging) leadingDiveTrail = false;
        Vector3 currentInner = transform.TransformPoint(inner);
        Vector3 currentOuter = transform.TransformPoint(outer);
        Vector3 currentContactInner = transform.TransformPoint(contactInner);
        bool open = damaging || leadingDiveTrail || HasVisualStroke();
        if (open && !wasOpen)
        {
            if (!damaging && !leadingDiveTrail) compactness = owner.IsExecuting ? .74f : diving ? .32f : .42f;
            // 连斩的下一刀开窗时，上一刀仍在原处消散。换到另一种刀弧时长才重新起采样。
            if (strokeLife != (diving ? DiveLifetime : SweepLifetime)) samples.Clear();
            strokeLife = diving ? DiveLifetime : SweepLifetime;
            Vector3 edge = currentOuter;
            bool found = Physics.Raycast(edge + Vector3.up * 2f, Vector3.down, out var floor, 10f, groundMask, QueryTriggerInteraction.Ignore);
            Vector3 n = floor.normal;
            floorPlane = found ? new Vector4(n.x,n.y,n.z,-Vector3.Dot(n,floor.point)) : new Vector4(0,0,0,1);
            settings.SetVector("_FloorPlane", floorPlane);
            settings.SetFloat("_Dive", diving ? 1f : 0f);
            if (diving)
            {
                // 从这一刀的实际握姿投影碰撞盒中心；预先绘制剑弧时盒子尚未启用，但局部中心已经可读。
                Vector3 span = currentOuter - currentInner;
                arcCenter = .65f;
                if (attackWindow is BoxCollider box)
                    arcCenter = Mathf.Clamp01(Vector3.Dot(box.transform.TransformPoint(box.center) - currentInner, span) / span.sqrMagnitude);
                settings.SetFloat("_DiveArcCenter", arcCenter);
                settings.SetVector("_DiveStartInner", currentInner);
                settings.SetVector("_DiveStartOuter", edge);
            }
            ribbon.SetPropertyBlock(settings);
        }
        if (open && (fighter.GetInteger("GreatswordMoveSlot") is 7 or 8))
            TraceLift(currentContactInner, currentOuter);
        else tracingLift = false;
        if (impactStrength > 0f && now >= impactFrom && now <= impactUntil)
            CheckGroundContact(currentContactInner, currentOuter);
        previousInner = currentContactInner;
        previousOuter = currentOuter;
        if (open && (!wasOpen || samples.Count == 0 || now - samples[^1].time >= Interval))
        {
            var sample = new Sample { inner = currentInner, outer = currentOuter, time = now, compactness = compactness, arcLight = damaging ? 1f : .71f, thrust = fighter.GetInteger("GreatswordMoveSlot") == 5 && !owner.IsExecuting };
            bool connected = wasOpen && samples.Count > 0 &&
                Vector3.Distance(samples[^1].inner, sample.inner) <= Vector3.Distance(sample.inner,sample.outer)*2.5f;
            if (!connected) { stroke++; strokeStart = now; }
            if (connected) sample.distance = samples[^1].distance + Vector3.Distance(samples[^1].outer, sample.outer);
            sample.start = strokeStart;
            sample.stroke = stroke;

            samples.Add(sample);
        }
        wasOpen = open;
        if (samples.Count < 2) { ribbon.enabled = false; return; }

        vertices.Clear();
        uvs.Clear();
        flameCorners.Clear();
        flameWidths.Clear();
        flameHeights.Clear();
        indices.Clear();
        Matrix4x4 local = transform.worldToLocalMatrix;
        int end = -1;
        for (int i = 0; i < samples.Count; i++)
        {
            Sample sample = samples[i];
            if (i > end)
            {
                end = i;
                while (end + 1 < samples.Count && samples[end + 1].stroke == sample.stroke) end++;
            }
            Sample last = samples[end];
            bool finished = !open || end < samples.Count - 1;
            if (i == 0 || samples[i-1].stroke != sample.stroke)
            {
                Vector3 tangent = i < end ? samples[i+1].outer - sample.outer : Vector3.zero;
                AddSection(local, sample.inner, sample.outer, tangent, now, sample.time, sample.start, sample.distance, last, finished, false, sample.arcLight);
                continue;
            }
            Sample previous = samples[i-1];
            Sample before = i >= 2 && samples[i-2].stroke == sample.stroke ? samples[i-2] : previous;
            Sample after = i+1 < samples.Count && samples[i+1].stroke == sample.stroke ? samples[i+1] : sample;
            int steps = Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(previous.outer, sample.outer) / .15f),1,8);
            for (int j = 1; j <= steps; j++)
            {
                float t = (float)j/steps;
                AddSection(local, Curve(before.inner,previous.inner,sample.inner,after.inner,t),
                    Curve(before.outer,previous.outer,sample.outer,after.outer,t), sample.outer-previous.outer, now,
                    Mathf.Lerp(previous.time,sample.time,t), sample.start, Mathf.Lerp(previous.distance, sample.distance, t), last, finished, true, Mathf.Lerp(previous.arcLight, sample.arcLight, t));
            }
            // 在真实路程的固定刻度插值。待剑移开，这些位置仍留在世界中。
            float spacing = sample.thrust ? .23f : FlameSpacing;
            int firstFlame = Mathf.FloorToInt(previous.distance / spacing) + 1;
            int lastFlame = Mathf.FloorToInt(sample.distance / spacing);
            for (int flame = firstFlame; flame <= lastFlame; flame++)
            {
                float distance = flame * spacing;
                float t = Mathf.InverseLerp(previous.distance, sample.distance, distance);
                Vector3 innerPoint = Curve(before.inner, previous.inner, sample.inner, after.inner, t);
                Vector3 outerPoint = Curve(before.outer, previous.outer, sample.outer, after.outer, t);
                float time = Mathf.Lerp(previous.time, sample.time, t);
                AddFlame(local, innerPoint, outerPoint, sample.outer - previous.outer, now - time,
                    distance, sample.stroke, EndWeight(now, time, sample.start, distance, last, finished), sample.compactness, sample.thrust);
            }
        }
        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetUVs(1, flameCorners);
        mesh.SetUVs(2, flameWidths);
        mesh.SetUVs(3, flameHeights);
        mesh.SetTriangles(indices, 0);
        if (indices.Count != 0)
        {
            // Shader 会在剑路两侧展开火腹，包围盒也要包含镜头恰好擦过的外焰。
            Bounds bounds = mesh.bounds;
            Vector3 scale = transform.lossyScale;
            bounds.Expand(new Vector3(2f / Mathf.Abs(scale.x), 2f / Mathf.Abs(scale.y), 2f / Mathf.Abs(scale.z)));
            mesh.bounds = bounds;
        }
        ribbon.enabled = indices.Count > 0;
    }

    /// <summary>在末段向下运动时求地表交点。剑身压低而剑尖上翘时，从较低的刃段判断接触。</summary>
    private void CheckGroundContact(Vector3 currentInner, Vector3 currentOuter)
    {
        bool useTip = currentOuter.y <= currentInner.y;
        Vector3 edge = useTip ? currentOuter : currentInner;
        Vector3 previous = useTip ? previousOuter : previousInner;
        if (previous.y - edge.y < .002f) return;
        float rayHeight = Mathf.Max(0, previous.y-edge.y) + 1.5f;
        if (!Physics.Raycast(edge + Vector3.up * rayHeight, Vector3.down, out var hit,
            rayHeight + impactClearance, groundMask, QueryTriggerInteraction.Ignore)) return;
        Vector3 direction = Vector3.ProjectOnPlane(edge - previous, hit.normal).normalized;
        float before = Vector3.Dot(previous - hit.point, hit.normal);
        float after = Vector3.Dot(edge - hit.point, hit.normal);
        // 三种下劈都等最低刃段接近地面才点火。较宽的容差只用于估算一起掠过地面的剑长。
        if ((swingSlot is 16 or 17 or 18) && after > .13f) return;
        if (before > 0f && after < 0f)
        {
            Vector3 crossing = Vector3.Lerp(previous, edge, before / (before - after));
            if (Physics.Raycast(crossing + Vector3.up * .4f, Vector3.down, out var projected, .8f, groundMask, QueryTriggerInteraction.Ignore))
                hit = projected;
        }
        Vector3 contactSpan = Vector3.zero;
        // 只投影贴近石面的刃段，另一端抬高时按离地距离截短。
        Vector3 other = useTip ? currentInner : currentOuter;
        float height = Vector3.Dot(other - hit.point, hit.normal);
        float fraction = height <= impactClearance ? 1f : Mathf.Clamp01((impactClearance - after) / (height - after));
        Vector3 end = Vector3.Lerp(edge, other, fraction);
        if (Physics.Raycast(end + hit.normal * .35f, -hit.normal, out var last, .72f, groundMask, QueryTriggerInteraction.Ignore))
            contactSpan = Vector3.ProjectOnPlane(last.point - hit.point, hit.normal);
        PlayContact(hit, direction, contactSpan);
    }

    /// <summary>战斗判定测到右脚着地后，在同一接触点播放踏地火。</summary>
    public void PlayStompImpact(RaycastHit hit)
    {
        impactStrength = .94f;
        PlayContact(hit, Vector3.zero, Vector3.zero);
    }

    /// <summary>在脚掌或剑刃真正靠近的地面播放一次火焰，跨越刃段的火以接触段中点为中心。</summary>
    private void PlayContact(RaycastHit hit, Vector3 direction, Vector3 contactSpan, bool lifting = false)
    {
        if (groundFlame == null)
        {
            groundFlame = new GameObject("大剑触地火").AddComponent<GreatswordGroundFlame>();
            groundFlame.Prepare(ribbon.sharedMaterial, gameObject.layer);
        }
        groundFlame.PlayAt(hit, sparks, impactStrength, direction, contactSpan, lifting);
        impactStrength = 0f;
    }
    /// <summary>在相邻的两个真实采样间补圆弧。限制切线长度，避免急停或反向时越过刀路。</summary>
    private static Vector3 Curve(Vector3 previous, Vector3 from, Vector3 to, Vector3 next, float t)
    {
        float distance = Vector3.Distance(from, to);
        Vector3 a = Vector3.ClampMagnitude((to-previous)*.5f,distance);
        Vector3 b = Vector3.ClampMagnitude((next-from)*.5f,distance);
        float s = 1f-t;
        return Vector3.LerpUnclamped(from,to,t*t*(3f-2f*t)) + a*(t*s*s) - b*(t*t*s);
    }

    /// <summary>把内外两点转换到渲染器坐标，写入火弧年龄，再按需接到前一段。</summary>
    private void AddSection(Matrix4x4 local, Vector3 inside, Vector3 outside, Vector3 tangent, float now, float time, float start, float distance, Sample last, bool finished, bool connect, float arcLight)
    {
        int v = vertices.Count;
        float age = now - time;
        // 只为还能发亮的刀弧写顶点，旧采样继续单独供后续火团使用。
        if (age >= (strokeLife == DiveLifetime ? .12f : .165f))
        {
            previousArc = -1;
            return;
        }
        connect &= previousArc >= 0;
        float tail = EndWeight(now, time, start, distance, last, finished);
        if (strokeLife == SweepLifetime)
        {
            // 低扫时刃尖会短暂穿过地表。将这部分历史刀路留在石面上，火弧就能接到剑的入地点。
            Vector3 normal = floorPlane;
            inside += normal * Mathf.Max(0, .05f - Vector3.Dot(normal, inside) - floorPlane.w);
            outside += normal * Mathf.Max(0, .05f - Vector3.Dot(normal, outside) - floorPlane.w);
        }
        // 中部鼓起，侧面也能看到这道弧。朝上轻抬，尽量避免翻刀时突然倒向另一侧。
        Vector3 cross = Vector3.Cross(tangent, outside - inside).normalized;
        if (cross.y < 0f) cross = -cross;
        Vector3 loft = Vector3.Lerp(Vector3.up, cross, .55f);
        float depth = Mathf.Lerp(.10f,.26f,Mathf.Clamp01(Vector3.Distance(inside,outside)*.65f));
        // 剑刚划过时，两边的热流陆续翻起，弧面沿路程有高低差，亮芯仍贴着实际刀路。
        float swell = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / .12f));
        float phase = distance * 2.3f - age * 7f;
        for (int column = 0; column < ArcColumns; column++)
        {
            float across = column / (ArcColumns - 1f);
            float fold = Mathf.Sin(across * 2f * Mathf.PI + phase) * swell * depth * .67f;
            Vector3 position = Vector3.Lerp(inside,outside,across) + loft * (Mathf.Sin(across*Mathf.PI)*(depth + fold));
            vertices.Add(local.MultiplyPoint3x4(position));
            uvs.Add(new Vector4(age, across, tail * arcLight, -1f));
            flameCorners.Add(Vector4.zero);
            flameWidths.Add(Vector3.zero);
            flameHeights.Add(Vector3.zero);
            if (!connect || column == 0) continue;
            int previous = previousArc + column - 1;
            int current = v + column - 1;
            indices.Add(previous); indices.Add(previous+1); indices.Add(current);
            indices.Add(current); indices.Add(previous+1); indices.Add(current+1);
        }
        // 剑路与视线平行时，保留一小段穿过火芯的弧厚。正面由原弧面交代挥动方向。
        float middle = strokeLife == DiveLifetime ? arcCenter : .65f;
        float middleFold = Mathf.Sin(middle * 2f * Mathf.PI + phase) * swell * depth * .67f;
        Vector3 spine = Vector3.Lerp(inside,outside,middle) + loft * (Mathf.Sin(middle*Mathf.PI)*(depth + middleFold));
        for (int edge = 0; edge < 2; edge++)
        {
            vertices.Add(local.MultiplyPoint3x4(spine + cross * ((edge * 2f - 1f) * .067f)));
            uvs.Add(new Vector4(age, edge, tail * arcLight, -2f));
            flameCorners.Add(Vector4.zero);
            flameWidths.Add(cross);
            flameHeights.Add(Vector3.zero);
        }
        if (connect)
        {
            int a = previousArc + ArcColumns, b = v + ArcColumns;
            indices.Add(a); indices.Add(a + 1); indices.Add(b);
            indices.Add(b); indices.Add(a + 1); indices.Add(b + 1);
        }
        previousArc = v;
    }

    /// <summary>让同一刀的亮弧与余焰都在起点和收刀位置逐渐变薄。</summary>
    private static float EndWeight(float now, float time, float start, float distance, Sample last, bool finished)
    {
        float tail = Mathf.Clamp01((time-start)/.032f) * Mathf.Clamp01(distance / (last.thrust ? .24f : .55f));
        if (finished)
        {
            // 动画收刀时连续两帧可能停在同处。按剩余路程渐隐，火带不会在最后一道截面齐刷刷切断。
            tail *= Mathf.Lerp(1f, Mathf.Clamp01((last.distance-distance) / (last.thrust ? .30f : .88f)), Mathf.Clamp01((now-last.time)/.055f));
        }
        return tail;
    }

    /// <summary>沿真实挥动方向铺出一束宽底的火，周围几束相互覆盖。每束朝向略有差别，火尖随时间向上卷。</summary>
    private void AddFlame(Matrix4x4 local, Vector3 inside, Vector3 outside, Vector3 motion, float elapsed, float distance, int strokeId, float tail, float compact, bool thrust)
    {
        float seed = Mathf.Repeat(distance * 1.87f + strokeId * .38197f, 1f);
        float variation = Mathf.PerlinNoise(distance * .78f, strokeId * .37f);
        Vector3 basePoint = Vector3.Lerp(inside, outside, .65f + .14f * seed);
        Vector3 floorNormal = floorPlane;
        float aboveFloor = Vector3.Dot(floorNormal, basePoint) + floorPlane.w;
        // 齐腰横扫的余火收得更矮，出刀抬高后仍能看清身后的手臂。
        if (strokeLife == SweepLifetime && aboveFloor > .68f)
            compact = Mathf.Max(compact, .40f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.68f,1.05f,aboveFloor)));
        // 每束火从剑经过自己的位置开始计时。亮弧先走，贴着刀路的小火先于膨胀出现。
        bool diveStroke = strokeLife == DiveLifetime;
        float pathProgress = Mathf.Clamp01(distance / 4.5f);
        float delay = diveStroke ? .085f + .020f * pathProgress : .09f + .05f * pathProgress;
        float burn = (elapsed - delay) / ((strokeLife - delay) * Mathf.Lerp(1f,.85f,compact));
        if (burn <= 0f || burn >= 1f) return;
        // 同一刀先沿旧路径起低火。各火团按所在路段分别翻起，旺火之间留下较暗的空隙。
        float section = .5f + .5f * Mathf.Sin(distance * 2.31f + strokeId * 1.70f + variation * 2.4f);
        burn += burn * (1f - burn) * Mathf.Lerp(.46f, -.32f, section);
        float rise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.16f, .50f, burn));
        basePoint += floorNormal * Mathf.Max(0, .045f - aboveFloor);
        Vector3 along = Vector3.ProjectOnPlane(motion, Vector3.up);
        if (along.sqrMagnitude < .00001f) along = Vector3.ProjectOnPlane(outside - inside, Vector3.up);
        along = along.sqrMagnitude > .00001f ? along.normalized : Vector3.right;
        Vector3 bank = Vector3.Cross(Vector3.up, along);
        // 刃尖较远的一侧为外侧。同一段刀路上的火根相接，火冠向路径两侧错开。
        if (Vector3.Dot(bank, outside - inside) < 0f) bank = -bank;
        float size = Mathf.Lerp(1f, .58f, compact) * (diveStroke ? .78f : 1f);
        float width = Mathf.Lerp(.56f, 1.29f, rise) * (.82f + .38f * variation) * size;
        float groundWake = (diveStroke || thrust) ? 0f : 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.12f, .68f, aboveFloor));
        width *= 1f + .40f * groundWake * rise;
        float surge = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.33f, .68f, variation));
        float height = Mathf.Lerp(.59f, Mathf.Lerp(1.30f,1.72f,section), rise) * (.58f + .72f * variation + .22f * seed);
        height *= (.56f + .54f * surge * surge) * Mathf.Lerp(1f,.48f,compact) * (diveStroke ? .65f : .92f);
        float spread = rise * size * (.48f + .53f * variation);
        // 火腹先冲向两侧，火尖稍后向回卷，留下能透见手臂的间隙。
        float turn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.45f,.78f,burn));
        float crownSpread = spread * (1f - .72f * turn) * (1f + groundWake);
        // 连段下一刀开始后，前一刀的余火逐渐转淡，把最清楚的亮弧留给正在挥动的剑。
        if (strokeId != stroke)
            tail *= Mathf.Lerp(1f, .54f, Mathf.SmoothStep(0f,1f,Mathf.Clamp01((Time.time - strokeStart) / .10f)));
        Vector4 trailUv = new Vector4(burn, 0f, tail * (.34f + .66f * section) * (.84f + .16f * surge), distance);
        // 下劈的宽面也沿着向下的刀路倾斜，前后相邻的火根能接上。
        Vector3 pitch = Vector3.up * (.83f * motion.normalized.y);
        Vector3 direction = (along + pitch + bank * ((seed - .5f) * 1.3f)).normalized;
        Vector3 crown = basePoint + Vector3.up * height + along * (.28f * height) + bank * crownSpread;
        if (thrust)
        {
            // 旧刺痕沿取样时的剑轴向前翻起，保留较低的火冠和较窄的横向宽度。
            Vector3 axis = (outside - inside).normalized;
            Vector3 across = Vector3.Cross(Vector3.up, axis).normalized;
            Vector3 radial = Vector3.Cross(axis, across).normalized;
            crown = basePoint + axis * (.34f + 1.28f * rise) * size + radial * (.10f + .18f * rise);
            float radius = (.19f + .65f * rise) * size * (.83f + .28f * variation);
            trailUv.z = tail;
            // 两个截面绕剑轴交叉。火向前走，侧看仍能看到竖向的厚度。
            WriteFlameLobe(local, basePoint, crown, (radial + across * .42f).normalized * radius,
                across * radius * .54f, trailUv, seed, rise, 0f);
            WriteFlameLobe(local, basePoint - axis * .10f, crown - radial * radius * .33f,
                (across - radial * .50f).normalized * radius, radial * radius * .62f,
                trailUv, seed + .37f, rise, 1f);
            return;
        }
        WriteFlameLobe(local, basePoint, crown, direction * width, bank * (.10f + .59f * rise) * size,
            trailUv, seed, rise, 0f);

        // 内侧火从同一条刀路稍晚翻起。紧凑的上挑与突进只在部分位置补这一层。
        if (compact < .72f || seed > .55f)
        {
            Vector3 innerRoot = basePoint - bank * ((.08f + .43f * groundWake * rise) * size);
            Vector3 innerCrown = innerRoot + Vector3.up * height * (.48f + .26f * seed)
                + along * (.10f * rise) - bank * crownSpread * .71f;
            WriteFlameLobe(local, innerRoot, innerCrown, ((along + pitch) * .58f + bank * .81f).normalized * width * .85f,
                -bank * (.10f + .32f * rise) * size, trailUv, seed + .39f, rise, 1f);
        }
    }

    /// <summary>在已挥过的位置留下一个倾斜的空间火团。四角只限定绘制范围，火焰厚度由 Shader 沿视线计算。</summary>
    private void WriteFlameLobe(Matrix4x4 local, Vector3 root, Vector3 crown, Vector3 width, Vector3 curl,
        Vector4 trailUv, float seed, float rise, float layer)
    {
        Vector3 lift = (crown - root) * .55f;
        Vector3 across = Vector3.ProjectOnPlane(width, lift.normalized).normalized * (width.magnitude * .84f);
        Vector3 center = Vector3.Lerp(root, crown, .43f) + curl * (.16f + .18f * seed);
        int start = vertices.Count;
        for (int corner = 0; corner < 4; corner++)
        {
            float x = (corner & 1) * 2f - 1f;
            float y = corner / 2;
            vertices.Add(local.MultiplyPoint3x4(center + x * across + (2f * y - 1f) * lift));
            trailUv.y = y;
            uvs.Add(trailUv);
            flameCorners.Add(new Vector4(x, seed, rise, layer));
            flameWidths.Add(across);
            flameHeights.Add(lift);
        }
        indices.Add(start); indices.Add(start + 2); indices.Add(start + 1);
        indices.Add(start + 1); indices.Add(start + 2); indices.Add(start + 3);
    }
    /// <summary>死亡、停用或强化中断时立即丢弃旧刀路。</summary>
    private void OnDisable()
    {
        samples.Clear();
        wasOpen = false;
        tracingLift = false;
        if (ribbon != null) ribbon.enabled = false;
        SetDiving(false);
        if (groundFlame != null) groundFlame.gameObject.SetActive(false);
    }
    /// <summary>退出场景时释放运行中创建的网格。</summary>
    private void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
        if (groundFlame != null) Destroy(groundFlame.gameObject);
    }
}
