// 用途：驱动 URP 的距离雾（L1）。
// 为什么需要这个组件：URP 17 的雾走 multi_compile_fog 变体，数据来自 unity_FogParams 与 FOG_EXP2 关键字，
// 而这两个全局量在 SRP 下不会随 RenderSettings 自动更新。实测只设 RenderSettings.fog = true 时，
// unity_FogParams 全为 0、FOG_EXP2 关键字未启用，材质拿不到雾数据，画面完全不变化。
// 所以必须在代码里显式写这三项，本条结论见 Docs/渲染/第二批/开发/渲染与Shader_后续开发路线图.md 第 9 节。

// 用途：驱动 URP 的距离雾（L1）。
// URP 17 的雾依赖 FOG_EXP2 关键字 + unity_FogParams / unity_FogColor 全局量，
// 这两者在 SRP 下不会随 RenderSettings 自动同步，必须手动写入。
// 只支持指数平方雾（ExponentialSquared），因为只有这一种标定过量级。
// 详见 Docs/渲染/第二批/开发/渲染与Shader_后续开发路线图.md 第 9 节。
using UnityEngine;

namespace DarkSouls.Rendering
{
    /// <summary>
    /// 把 URP 需要的雾参数每帧写进 shader 全局量，让场景里的 URP 材质真正吃到雾。
    /// 只支持指数平方雾（ExponentialSquared），因为实测只有这一种标定过量级。
    /// </summary>
    // 每帧把 URP 需要的雾参数写入 shader 全局量，让 URP 材质真正吃到雾。
    [ExecuteAlways]   // 编辑器下也执行，调参可实时预览
    [AddComponentMenu("DarkSouls/Rendering/URP Fog Controller")]
    public class URPFogController : MonoBehaviour
    {
        /// <summary>关闭后雾完全消失，并清空全局雾参数，避免影响其它相机。</summary>
        [Tooltip("关闭后雾完全消失，并清空全局雾参数")]
        public bool enableFog = true;

        /// <summary>
        /// 雾的颜色。建议取天空盒地平线附近的颜色：若雾色与天空差太多，
        /// 远处物体褪成雾色后会与天空形成一道明显的分界。
        /// </summary>
        // 雾色，建议取天空地平线附近的颜色，避免远处与天空出现分界。
        [Tooltip("雾色，建议取天空地平线附近的颜色")]
        public Color fogColor = new Color(0.30f, 0.36f, 0.42f, 1f);

        /// <summary>
        /// 雾浓度。注意这不是米单位的密度：URP 的雾公式里深度已被标准化到 0~1，
        /// 所以同一场景下 0.05 是轻微空气感、0.12 是深处明显被冲淡、0.25 以上远处接近全白。
        /// </summary>
        // 雾浓度。URP 雾公式里深度已标准化到 0~1，非米制密度。
        [Tooltip("雾浓度：0.02 几乎看不出，0.05 轻微空气感，0.12 深处明显冲淡，0.25+ 远处近全白")]
        [Range(0f, 1f)]
        public float density = 0.05f;

        // 缓存 PropertyID，避免每帧做字符串哈希。
        private static readonly int s_FogParamsId = Shader.PropertyToID("unity_FogParams");
        private static readonly int s_FogColorId = Shader.PropertyToID("unity_FogColor");

        // 脏检查用的缓存。每帧无条件写关键字会有额外开销，参数没变就跳过。
        // 脏检查缓存。m_Applied 单独存在：刚启用时缓存可能恰好等于当前值，
        // 但全局量还没真正写过，所以需要 force 参数强制应用一次。
        private bool m_Applied;
        private bool m_LastEnabled;
        private Color m_LastColor;
        private float m_LastDensity;

        // 启用 / Inspector 改动时强制 Apply，不能信任缓存。
        private void OnEnable()
        {
            Apply(true);
        }

        private void OnValidate()
        {
            Apply(true);
        }

        // 运行时每帧检查，参数没变则跳过。
        private void Update()
        {
            Apply(false);
        }

        private void OnDisable()
        {
            // 组件被关掉时清空，避免留下"幽灵雾"：材质还带着 FOG_EXP2 关键字但拿不到参数。
            // 多实例场景（未来按区域切雾）需要换成 Volume 方案，不能靠这里的清空来互斥。
            // 组件关闭时清空，避免"幽灵雾"。
            // 多实例按区域切雾需改用 Volume 方案。
            DisableFog();
            m_Applied = false;
        }

        /// <summary>
        /// 写入雾参数。<paramref name="force"/> 为真时无视脏检查，用于 OnEnable / OnValidate。
        /// </summary>
        // 写入雾参数。force 为真时无视脏检查（用于 OnEnable / OnValidate）。
        private void Apply(bool force)
        {
            // 脏检查：已应用过且参数未变则跳过。密度用 Approximately 抗浮点误差。
            if (!force && m_Applied
                && m_LastEnabled == enableFog
                && m_LastColor == fogColor
                && Mathf.Approximately(m_LastDensity, density))
            {
                return;
            }

            // ── A. RenderSettings：让 Lighting 面板显示正确、内置管线材质也能吃雾。
            //    但对 URP 材质真正起作用的是下面 B 段。
            RenderSettings.fog = enableFog;
            RenderSettings.fogMode = FogMode.ExponentialSquared;   // 硬写，避免残留其它模式的值
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogDensity = density;

            if (enableFog)
            {
                // ── B. Shader 全局量 + 关键字 ──
                // 关键字是编译期开关，必须先开，否则雾代码不会被编译进去。
                Shader.EnableKeyword("FOG_EXP2");
                // x 与 y 都写 density：URP 的 ComputeFogFactorZ0ToFar 只用 x，
                // y 留给其它雾模式，一并写上避免切换模式时读到旧值。
                // URP 只用 x；y 一并填，z/w 当前模式不用，写 0 占位。
                Shader.SetGlobalVector(s_FogParamsId, new Vector4(density, density, 0f, 0f));
                Shader.SetGlobalColor(s_FogColorId, fogColor);
            }
            else
            {
                // 关闭时清 params，避免其它相机/组件读到残留密度。
                DisableFog();
            }

            m_Applied = true;
            m_LastEnabled = enableFog;
            m_LastColor = fogColor;
            m_LastDensity = density;
        }

        private static void DisableFog()
        {
            // 先关关键字再清参数：反过来的话中间一帧雾会突然消失再恢复。
            Shader.DisableKeyword("FOG_EXP2");
            Shader.SetGlobalVector(s_FogParamsId, Vector4.zero);
        }
    }
}
