using UnityEngine;
using UnityEngine.Rendering;

/// <summary>在剑刃或脚掌的触地点铺开地火，并短暂照亮地面。</summary>
public sealed class GreatswordGroundFlame : MonoBehaviour
{
    /// <summary>从触地闪亮到余焰散尽的游戏时间，单位为秒。</summary>
    private const float Duration = .88f;
    /// <summary>本次触地的时间。</summary>
    private float started;
    /// <summary>本次触地的强度，决定火焰范围、余火时长和点光亮度。</summary>
    private float strength;
    /// <summary>含贴地火和错开火冠的静态网格。</summary>
    private Mesh quad;
    /// <summary>在同一份火弧 Shader 上启用触地绘制的材质实例。</summary>
    private Material material;
    /// <summary>照亮原有地表材质的点光源。</summary>
    private Light glow;

    /// <summary>首次触地时创建一次面片与点光，后续下劈直接复用。</summary>
    public void Prepare(Material trailMaterial, int layer)
    {
        gameObject.layer = layer;
        quad = new Mesh { name = "触地火团采样范围" };
        // 每组四角包住一个空间火团。六团翻起，三团沿地面铺开，最后一团连着接触点。
        const int lobes = 10;
        const int columns = 2;
        const int rows = 2;
        var vertices = new Vector3[lobes * rows * columns];
        var uv = new Vector2[vertices.Length];
        var layers = new Vector2[vertices.Length];
        var triangles = new int[lobes * (rows - 1) * (columns - 1) * 6];
        int triangle = 0;
        for (int lobe = 0; lobe < lobes; lobe++)
        for (int row = 0; row < rows; row++)
        for (int column = 0; column < columns; column++)
        {
            int i = (lobe * rows + row) * columns + column;
            float u = (float)column / (columns - 1);
            float h = (float)row / (rows - 1);
            vertices[i] = new Vector3(u * 2f - 1f, h, 0f);
            uv[i] = new Vector2(u, h);
            layers[i] = new Vector2(lobe, lobe >= 6 ? 1f : 0f);
            if (row == rows - 1 || column == columns - 1) continue;
            triangles[triangle++] = i;
            triangles[triangle++] = i + columns;
            triangles[triangle++] = i + 1;
            triangles[triangle++] = i + 1;
            triangles[triangle++] = i + columns;
            triangles[triangle++] = i + columns + 1;
        }
        quad.vertices = vertices;
        quad.uv = uv;
        quad.uv2 = layers;
        quad.triangles = triangles;
        quad.bounds = new Bounds(Vector3.up, new Vector3(13,9,13));
        gameObject.AddComponent<MeshFilter>().sharedMesh = quad;
        var renderer = gameObject.AddComponent<MeshRenderer>();
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        material = new Material(trailMaterial);
        material.EnableKeyword("BLADE_GROUND_FIRE");
        renderer.sharedMaterial = material;
        var lamp = new GameObject("触地暖光");
        lamp.transform.SetParent(transform,false);
        lamp.transform.localPosition = Vector3.up * .48f;
        glow = lamp.AddComponent<Light>();
        glow.color = new Color(1f,.47f,.17f);
        glow.range = 2.7f;
        glow.shadows = LightShadows.None;
    }

    /// <summary>把火固定在地表交点，按下劈力度和方向向外弹出最多五颗短命火星。</summary>
    public void PlayAt(RaycastHit hit, ParticleSystem sparks, float strength, Vector3 direction, Vector3 contactSpan, bool lifting)
    {
        transform.SetPositionAndRotation(hit.point + .5f * contactSpan, Quaternion.FromToRotation(Vector3.up,hit.normal));
        this.strength = strength;
        material.SetFloat("_ImpactScale", .47f + .53f * strength);
        material.SetVector("_ImpactDirection", direction);
        material.SetFloat("_LiftFire", lifting ? 1f : 0f);
        material.SetVector("_ContactSpan", contactSpan);
        glow.range = 1.2f + 1.5f * strength;
        started = Time.time;
        gameObject.SetActive(true);
        Update();
        if (sparks == null) return;
        int count = Mathf.Min(5, Mathf.RoundToInt(5f * strength));
        for (int i = 0; i < count; i++)
        {
            float angle = i * 2.4f;
            Vector3 velocity = new Vector3(Mathf.Cos(angle), 1.3f + .2f*i, Mathf.Sin(angle)) * 1.2f;
            var particle = new ParticleSystem.EmitParams { position = hit.point + hit.normal*.12f,
                velocity = transform.TransformDirection(velocity) * strength + direction * .68f,
                startLifetime = .27f + .16f * strength, startSize = (.10f+.014f*i) * strength };
            sparks.Emit(particle,1);
        }
    }

    /// <summary>推进上翻和散开进度，让地表反光随余焰退去。</summary>
    private void Update()
    {
        float age = Mathf.Clamp01((Time.time-started)/(Duration*(.55f+.45f*strength)));
        material.SetFloat("_ImpactAge",age);
        float rise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.06f, .34f, age));
        glow.intensity = 3.4f * strength * rise * (1f-age)*(1f-age);
        if (age >= 1f) gameObject.SetActive(false);
    }

    /// <summary>随 Boss 退出时释放本次创建的材质和网格。</summary>
    private void OnDestroy()
    {
        Destroy(material);
        Destroy(quad);
    }
}
