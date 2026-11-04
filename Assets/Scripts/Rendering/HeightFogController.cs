using UnityEngine;

namespace DarkSouls.Rendering
{
    /// <summary>挂在场景空物件上保存全局高度雾参数，由HeightFogFeature在每次绘制时读取。</summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [AddComponentMenu("DarkSouls/Rendering/Height Fog Controller")]
    public sealed class HeightFogController : MonoBehaviour
    {
        /// <summary>当前场景中负责全局高度雾的控制组件；停用或卸载物件后清空。</summary>
        public static HeightFogController Active { get; private set; }

        /// <summary>关闭时让使用场景控制的Feature跳过雾绘制，其他参数保留。</summary>
        [Header("高度雾")]
        [InspectorName("启用高度雾")]
        public bool enableFog = true;

        /// <summary>高度雾的颜色，按与普通材质Color属性相同的颜色空间约定传给GPU。</summary>
        [InspectorName("雾色")]
        [ColorUsage(false)]
        public Color fogColor = new Color(0.30f, 0.36f, 0.42f, 1f);

        /// <summary>参考世界高度处的每米密度；零密度保留原画面。</summary>
        [InspectorName("参考高度处密度（每米）")]
        [Range(0f, 0.5f)]
        public float baseDensity = 0.05f;

        /// <summary>密度降低到原来1/e所升高的米数，数值越大密度随高度下降越慢。</summary>
        [InspectorName("衰减高度（米）")]
        [Min(0.01f)]
        public float falloff = 4f;

        /// <summary>密度曲线的参考世界高度；雾层不跟随本物件的Transform移动。</summary>
        [InspectorName("参考世界高度")]
        public float groundY;

        /// <summary>几何与天空方向允许累积雾的最大视线长度，单位为米。</summary>
        [InspectorName("最大积分距离（米）")]
        [Min(0f)]
        public float maxDistance = 60f;

        /// <summary>R2太阳散射新增：指定提供方向、颜色与强度的方向光；留空时使用RenderSettings.sun。</summary>
        [Header("太阳散射")]
        [InspectorName("太阳方向光（留空使用场景太阳）")]
        public Light sun;

        /// <summary>R2太阳散射新增：沿太阳方向增加雾色的强度；零值恢复原来的高度雾。</summary>
        [InspectorName("太阳散射强度")]
        [Range(0f, 2f)]
        public float sunScatteringStrength = 0.5f;

        /// <summary>正式Shader中的雾色属性。</summary>
        private static readonly int FogColorId = Shader.PropertyToID("_FogColor");
        /// <summary>正式Shader中的参考密度属性。</summary>
        private static readonly int DensityId = Shader.PropertyToID("_BaseDensity");
        /// <summary>正式Shader中的衰减高度属性。</summary>
        private static readonly int FalloffId = Shader.PropertyToID("_Falloff");
        /// <summary>正式Shader中的参考世界高度属性。</summary>
        private static readonly int GroundYId = Shader.PropertyToID("_GroundY");
        /// <summary>正式Shader中的最大积分距离属性。</summary>
        private static readonly int MaxDistanceId = Shader.PropertyToID("_MaxDistance");

        /// <summary>R2太阳散射新增：Shader读取的朝向太阳的单位世界向量。</summary>
        private static readonly int SunDirectionId = Shader.PropertyToID("_HeightFogSunDirection");
        /// <summary>R2太阳散射新增：已经换算到渲染颜色空间并乘以光强的太阳颜色。</summary>
        private static readonly int SunColorId = Shader.PropertyToID("_HeightFogSunColor");
        /// <summary>R2太阳散射新增：本次Draw使用的太阳散射强度。</summary>
        private static readonly int SunStrengthId = Shader.PropertyToID("_SunScatteringStrength");

        /// <summary>场景组件启用时登记控制者；Prefab编辑预览不接管已加载场景的全局雾。</summary>
        private void OnEnable()
        {
#if UNITY_EDITOR
            if (UnityEditor.SceneManagement.PrefabStageUtility.GetPrefabStage(gameObject) != null) return;
#endif
            // 当前只支持一个全局雾控制者，避免多个已加载场景同时争用这层雾。
            if (Active != null && Active != this)
            {
                Debug.LogWarning("已有启用的HeightFogController；每次只启用一个高度雾控制物件。", this);
                enabled = false;
                return;
            }
            Active = this;
        }

        /// <summary>组件或物件停用、场景卸载时解除登记，使依赖场景控制的Feature停止绘制。</summary>
        private void OnDisable()
        {
            if (Active == this) Active = null;
        }

        /// <summary>
        /// 由 Feature 的执行回调调用，只覆盖本次 Draw 的雾参数，不修改共享材质资产。
        /// 用 MaterialPropertyBlock 而不是直接改材质，是为了多个相机各自持有一份参数，
        /// 且不污染材质资产（材质是共享的，改了会影响所有使用者）。
        /// </summary>
        public void ApplyTo(MaterialPropertyBlock properties)
        {
            properties.SetColor(FogColorId, fogColor);
            properties.SetFloat(DensityId, baseDensity);
            properties.SetFloat(FalloffId, falloff);
            properties.SetFloat(GroundYId, groundY);
            properties.SetFloat(MaxDistanceId, maxDistance);
            // R2 太阳散射新增：沿用这次 Draw 的属性块，不改变共享材质。
            ApplySunProperties(properties);
        }

        /// <summary>R3第三步新增：保留R2原调用入口，转发到共用的太阳参数绑定方法。</summary>
        private void ApplySunProperties(MaterialPropertyBlock properties)
        {
            ApplySunProperties(properties, sun, sunScatteringStrength);
        }


        /// <summary>
        /// R2 太阳散射新增：向本次 Draw 传入方向光数据；没有可用方向光时清零散射。
        /// 清成 0 而不是跳过设置，是为了避免复用 MPB 时残留上一次相机的旧值。
        /// </summary>
        /// <remarks>R3第三步新增：让局部雾复用此重载，R2与R3使用相同的方向、色温和颜色空间处理。</remarks>
        public static void ApplySunProperties(MaterialPropertyBlock properties, Light sun, float sunScatteringStrength)
        {
            // 优先用 Inspector 指定的 sun，没有就退回场景的 RenderSettings.sun（默认方向光）。
            Light source = sun != null ? sun : RenderSettings.sun;

            // 判定光是否可用：非空、启用中、是方向光、强度 > 0，四条缺一不可。
            bool available = source != null && source.isActiveAndEnabled
                && source.type == LightType.Directional && source.intensity > 0f;

            // 强度：不可用时写 0（关闭散射）；可用时钳到非负。
            properties.SetFloat(SunStrengthId, available ? Mathf.Max(0f, sunScatteringStrength) : 0f);

            // 方向：Transform.forward 是光的“传播方向”（从太阳射向场景），
            // shader 里需要的是“从雾指向太阳”的方向，所以要取反。
            // 不可用时写一个占位方向，避免传入 NaN/零向量导致 shader 里归一化出问题。
            properties.SetVector(SunDirectionId, available ? -source.transform.forward : Vector3.forward);

            if (!available)
            {
                // 没有可用光：颜色也清零，保证散射彻底关闭。
                properties.SetVector(SunColorId, Vector4.zero);
                return;
            }

            // ── 颜色空间处理 ──
            // 目标：算出「太阳颜色 × 色温 × 光强」的结果，且整个乘法必须在同一个色彩空间里做。
            // 问题：Unity 的 Light.color 在 Inspector 里是按 sRGB（人眼看到的样子）保存的，
            //       而 Shader 里的光照/散射计算需要的是线性空间的值。如果直接拿 sRGB 颜色相乘，
            //       等于在错误的空间里做乘法，结果会偏亮/偏暗，所以要先统一到同一空间。
            // Transform.forward是光传播方向，Shader需要从雾中指向太阳的反方向。
            // 色温函数返回线性RGB；Linear工程先把Inspector光色转为线性，再与色温及光强相乘。
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;

            // 先把「光色」统一成「乘法要用的空间」：
            // - Linear 工程：把 sRGB 存储的 color 转成线性（.linear），后面所有乘法都在线性空间做。
            // - Gamma 工程：本身就在 gamma 空间算，直接用原值即可，不用转。
            Color color = linear ? source.color.linear : source.color;

            if (source.useColorTemperature)
            {
                // 色温 → RGB 这个函数固定返回「线性空间」的颜色，跟工程设置无关。
                Color temperature = Mathf.CorrelatedColorTemperatureToRGB(source.colorTemperature);

                // 为了让色温和上面 color 处于同一空间才能相乘：
                // - Linear 工程：两边都是线性，直接乘。
                // - Gamma 工程：color 是 gamma 空间，所以要把线性的 temperature 用 .gamma 转成 gamma 空间再乘。
                color *= linear ? temperature : temperature.gamma;
            }

            // 最后乘光强。光强是标量（不涉及色彩空间），乘上去相当于把 HDR 亮度直接塞进颜色里，
            // Shader 之后会把这个颜色当作「散射亮度」使用。
            color *= source.intensity;

            // 已经手动做过颜色空间转换，用 SetVector 而不是 SetColor，
            // 避免 SetColor 内部再执行一次 sRGB 转换（会二次转换导致颜色发白）。
            // w 分量填 0，占位，shader 不用。
            // 已经转换过颜色空间，用SetVector保留HDR数值，避免SetColor再次执行sRGB转换。
            properties.SetVector(SunColorId, new Vector4(color.r, color.g, color.b, 0f));
        }
    }
}
