using UnityEngine;
using UnityEngine.Rendering;

/// <summary>在大剑兵二阶段绘制贴着左眼的红光，以及随头部转动的短尾。</summary>
[RequireComponent(typeof(GreatswordEnemyController))]
[DefaultExecutionOrder(210)]
public sealed class GreatswordLeftEyeFire : MonoBehaviour
{
    /// <summary>K25 左眼前方的默认挂点，场景可根据头部模型单独调整。</summary>
    private static readonly Vector3 DefaultEyeOffset = new(-.0394f, -.0931f, -.0372f);

    /// <summary>首领死亡倒地期间左眼红光与尾焰从满亮平滑褪尽的秒数。</summary>
    private const float ExtinguishSeconds = .90f;

    /// <summary>传给左眼着色器的熄灭亮度系数属性ID，1为正常燃烧，0为完全熄灭。</summary>
    private static readonly int FadeProperty = Shader.PropertyToID("_Fade");

    /// <summary>由眼芯面片和拖尾共用的透明发光材质。</summary>
    [SerializeField] private Material eyeMaterial;

    /// <summary>K25 模型上从头骨到兜帽内左眼前方的局部坐标。</summary>
    [SerializeField] private Vector3 eyeOffset = DefaultEyeOffset;

    /// <summary>K25 头骨坐标中朝向兜帽开口的方向。</summary>
    [SerializeField] private Vector3 hoodForward = new(-.4941f, -.8619f, -.1143f);

    /// <summary>K25 头骨坐标中朝向头顶的方向。</summary>
    [SerializeField] private Vector3 hoodUp = new(-.8404f, .5071f, -.1914f);

    /// <summary>旧场景没有材质引用时，使用左眼 Shader 的默认颜色创建的材质。</summary>
    private Material runtimeMaterial;

    /// <summary>提供强化施力、强化完成和死亡状态。</summary>
    private GreatswordEnemyController boss;

    /// <summary>取自 Humanoid 骨架，抬头和转头时带动眼光。</summary>
    private Transform head;

    /// <summary>挂在头骨下的眼芯和拖尾根对象。</summary>
    private GameObject eye;

    /// <summary>运行时创建的眼芯面片，组件销毁时释放。</summary>
    private Mesh eyeMesh;

    /// <summary>由眼睛向前外侧上方延伸的红色短尾。</summary>
    private LineRenderer tail;

    /// <summary>兜帽内左眼发光面片的渲染器，死亡渐隐时与尾焰同步压低亮度。</summary>
    private MeshRenderer eyeGlowRenderer;

    /// <summary>写入左眼眼芯面片绘制标记与熄灭系数的属性块。</summary>
    private MaterialPropertyBlock eyeProperties;

    /// <summary>写入左眼红尾熄灭系数的属性块。</summary>
    private MaterialPropertyBlock tailProperties;

    /// <summary>当前左眼火焰保留亮度比例，存活点亮时为1，死亡后在ExtinguishSeconds秒内平滑降至0。</summary>
    private float eyeFade = 1f;

    /// <summary>首领死亡后左眼火焰是否仍在渐隐褪去中，供死亡消融组件等待火焰先褪尽。</summary>
    public bool IsFadingOut => eye != null && eye.activeSelf && boss != null && boss.IsDead && eyeFade > .001f;

    /// <summary>同时传给拖尾渲染器的世界坐标，逐帧复用。</summary>
    private readonly Vector3[] points = new Vector3[12];

    /// <summary>跟随眼睛位置的平滑值。快速转身或移动时，尾端会落后一点。</summary>
    private Vector3 followingEye;

    /// <summary>缓慢跟随左眼尾焰的方向，转头时让尾梢延迟转过去。</summary>
    private Vector3 followingOutward;

    /// <summary>初始化时获取同一角色的控制器，并把旧版的默认挂点更新到兜帽内。</summary>
    private void Awake()
    {
        boss = GetComponent<GreatswordEnemyController>();
        if (eyeOffset == new Vector3(-.0744f, -.1504f, -.0398f))
            eyeOffset = DefaultEyeOffset;
    }

    /// <summary>骨骼姿势更新后跟进左眼位置。强化施力时点亮，死亡时随倒地头部动作平滑熄灭，退出强化时立即隐藏。</summary>
    private void LateUpdate()
    {
        if (!boss.ShowsEnrageEffects)
        {
            if (eye == null || !eye.activeSelf) return;
            if (!boss.IsDead)
            {
                eyeFade = 1f;
                ApplyEyeFade(1f);
                eye.SetActive(false);
                return;
            }

            eyeFade = Mathf.MoveTowards(eyeFade, 0f, Time.deltaTime / ExtinguishSeconds);
            ApplyEyeFade(eyeFade);
            if (eyeFade <= 0f)
            {
                eye.SetActive(false);
                return;
            }
        }
        else if (eyeFade < 1f)
        {
            eyeFade = 1f;
            if (eye != null) ApplyEyeFade(1f);
        }

        if (eye == null)
        {
            if (eyeMaterial == null)
            {
                runtimeMaterial = new Material(Shader.Find("EnemyEffects/Boss Left Eye Fire"));
                eyeMaterial = runtimeMaterial;
            }
            CreateEye();
        }
        Vector3 origin = eye.transform.position;
        Vector3 forward = head.TransformDirection(hoodForward);
        Vector3 up = head.TransformDirection(hoodUp);
        Vector3 left = Vector3.Cross(forward, up).normalized;
        Vector3 outward = forward * .223f + left * .122f;
        if (!eye.activeSelf)
        {
            eyeFade = 1f;
            ApplyEyeFade(1f);
            followingEye = origin;
            followingOutward = outward;
            eye.SetActive(true);
        }

        float follow = 1f - Mathf.Exp(-Time.deltaTime / .092f);
        followingEye = Vector3.Lerp(followingEye, origin, follow);
        followingOutward = Vector3.Lerp(followingOutward, outward, follow);
        Vector3 drag = followingEye - origin + (followingOutward - outward) * .60f;
        Vector3 lag = Vector3.ClampMagnitude(Vector3.ProjectOnPlane(drag, forward), .12f);
        lag -= up * Mathf.Min(0f, Vector3.Dot(lag, up)) * .66f;
        for (int i = 0; i < points.Length; i++)
        {
            float t = i / (float)(points.Length - 1);
            float wave = Mathf.Sin(9f * t - Time.time * 7.8f) * .021f * t;
            points[i] = origin + outward * t + up * (.036f * t + .109f * t * t + wave) +
                (left * (wave * .42f) + lag * t) * t;
        }
        tail.SetPositions(points);
    }

    /// <summary>首次点亮时从头骨创建眼芯面片和细尾，两者共用一份材质。</summary>
    private void CreateEye()
    {
        head = boss.animator.GetBoneTransform(HumanBodyBones.Head);
        eye = new GameObject("左眼发光") { layer = head.gameObject.layer };
        eye.SetActive(false);
        eye.transform.SetParent(head, false);
        eye.transform.localPosition = eyeOffset;

        const float size = .055f;
        eyeMesh = new Mesh { name = "左眼光晕" };
        eyeMesh.vertices = new[]
        {
            new Vector3(-size, -size), new Vector3(size, -size),
            new Vector3(-size, size), new Vector3(size, size)
        };
        eyeMesh.uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one };
        eyeMesh.triangles = new[] { 0, 1, 2, 2, 1, 3 };
        eyeMesh.bounds = new Bounds(Vector3.zero, Vector3.one * (size * 3f));
        eye.AddComponent<MeshFilter>().sharedMesh = eyeMesh;
        eyeGlowRenderer = eye.AddComponent<MeshRenderer>();
        eyeGlowRenderer.sharedMaterial = eyeMaterial;
        eyeGlowRenderer.shadowCastingMode = ShadowCastingMode.Off;
        eyeGlowRenderer.receiveShadows = false;
        eyeProperties = new MaterialPropertyBlock();
        eyeProperties.SetFloat("_Eye", 1f);
        eyeProperties.SetFloat(FadeProperty, 1f);
        eyeGlowRenderer.SetPropertyBlock(eyeProperties);

        var ribbon = new GameObject("左眼红尾") { layer = eye.layer };
        ribbon.transform.SetParent(eye.transform, false);
        tail = ribbon.AddComponent<LineRenderer>();
        tail.sharedMaterial = eyeMaterial;
        tail.shadowCastingMode = ShadowCastingMode.Off;
        tail.receiveShadows = false;
        tail.useWorldSpace = true;
        tail.positionCount = points.Length;
        tail.widthCurve = new AnimationCurve(new Keyframe(0f, .016f), new Keyframe(.30f, .030f), new Keyframe(1f, 0f));
        tailProperties = new MaterialPropertyBlock();
        tailProperties.SetFloat(FadeProperty, 1f);
        tail.SetPropertyBlock(tailProperties);
    }

    /// <summary>向眼芯面片和红色拖尾同时写入当前熄灭亮度比例。</summary>
    private void ApplyEyeFade(float fade)
    {
        if (eyeGlowRenderer != null && eyeProperties != null)
        {
            eyeProperties.SetFloat("_Eye", 1f);
            eyeProperties.SetFloat(FadeProperty, fade);
            eyeGlowRenderer.SetPropertyBlock(eyeProperties);
        }

        if (tail != null && tailProperties != null)
        {
            tailProperties.SetFloat(FadeProperty, fade);
            tail.SetPropertyBlock(tailProperties);
        }
    }

    /// <summary>组件停用时同时隐藏眼芯和拖尾。</summary>
    private void OnDisable()
    {
        if (eye != null) eye.SetActive(false);
    }

    /// <summary>组件销毁时清除创建的对象和网格。</summary>
    private void OnDestroy()
    {
        if (eye != null) Destroy(eye);
        if (eyeMesh != null) Destroy(eyeMesh);
        if (runtimeMaterial != null) Destroy(runtimeMaterial);
    }
}
