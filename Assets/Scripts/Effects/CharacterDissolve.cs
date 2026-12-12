using System.Collections.Generic;
using UnityEngine;

/// <summary>通过一个进度控制身体与装备消融，并按配置时长播放；每个角色持有自己的材质实例。</summary>
public class CharacterDissolve : MonoBehaviour
{
    /// <summary>
    /// 要参与消融的渲染器清单：在 Inspector 里把身体、装备等部位的渲染器拖进来。
    /// 用 Renderer 基类数组，因为身体是 SkinnedMeshRenderer、装备可能是 MeshRenderer，基类能同时装。
    /// 只填材质里真有 _DissolveAmount 属性的部位；填无关部位不生效，也浪费遍历。
    /// 默认给空数组而不是 null：没拖东西时遍历 0 次，不会空引用崩溃。
    /// </summary>
    [SerializeField]
    private Renderer[] targetRenderers = System.Array.Empty<Renderer>();

    /// <summary>负责生成余烬的组件，重置或重播时清除上一轮火星。</summary>
    [SerializeField]
    private DissolveEmbers emberEmitter = null;

    /// <summary>模块化多部位角色（如大剑首领披风与胸甲）运行时附加的余烬发射器列表，重置时一并清空粒子。</summary>
    private DissolveEmbers[] extraEmberEmitters = System.Array.Empty<DissolveEmbers>();

    /// <summary>从进度0播放到1所需的秒数，必须大于0。</summary>
    [SerializeField, Min(0.1f)]
    private float duration = 3f;

    /// <summary>统一进度，0保留完整角色，1裁掉所有已接入部位；未自动播放时可手动调整。</summary>
    [SerializeField, Range(0f, 1f)]
    private float dissolveAmount = 0f;

    /// <summary>
    /// 本角色自己的材质实例表：key=原共享材质，value=为本角色复制出的实例。
    /// 目的：多个角色可能拖同一个共享材质，直接改共享材质会互相影响、还会污染资产；
    /// 所以每个角色复制一份自己的实例，各改各的。
    /// 规则：同一角色内多个部位用同一个原材质时，只复制一份、共享复用，省内存。
    /// </summary>
    private readonly Dictionary<Material, Material> materialInstances = new Dictionary<Material, Material>();

    /// <summary>各渲染器原来的材质列表，销毁组件时恢复，避免留下将被释放的材质引用。</summary>
    private Material[][] originalMaterials;

    /// <summary>调用播放方法后为true，进度到1或重置、停用后为false。</summary>
    private bool isPlaying = false;

    /// <summary>供余烬脚本读取同一个消融进度，身体和装备也使用这个数值。</summary>
    public float DissolveAmount => dissolveAmount;

    /// <summary>Unity在启用角色时调用Awake；先为这个角色创建材质实例，再写入初始进度。</summary>
    private void Awake()
    {
        CreateMaterialInstances();
        ApplyAmount(dissolveAmount);
    }

    /// <summary>Awake调用本方法；不同角色创建不同实例，同一角色内部仍复用相同材质。</summary>
    //   给这个角色"复印"一套自己的材质。以后改进度只改复印件，不动原件，
    //   不污染材质资产，也不影响别的角色。
    //
    // 为什么必须复印：
    //   多个角色可能拖同一个共享材质。直接改共享材质 → 所有角色一起变，
    //   关掉Play还可能写回资产。所以每个角色必须有自己的副本。
    //
    // 怎么复印（两层循环）：
    //   外层：遍历每个部位（身体、衣服、剑……）
    //   内层：遍历这个部位的每个材质槽（一个部位可能有多个槽，对应多个子网格）
    //
    // 去重：
    //   同一个原件只复印一份。比如身体和衣服都用 Skin.mat，
    //   第一个槽复印出实例A存表，后面的槽查表直接复用A，不再复印。省内存。
    //
    // 复印完之后：
    //   把部位的材质槽从"原件"换成"复印件"。
    //   从此 SetFloat 只改复印件，原件纹丝不动。
    //
    // 销毁时：
    //   先把部位换回原件（originalMaterials），再销毁复印件，不留悬空引用。/// 
    private void CreateMaterialInstances()
    {
        // 先记下每个渲染器原来的材质列表，OnDestroy时恢复用。
        originalMaterials = new Material[targetRenderers.Length][];

        // 遍历每个参与消融的渲染器（身体、装备各一个）。
        for (int i = 0; i < targetRenderers.Length; i++)
        {
            // 拿这个渲染器当前的所有材质槽。
            Material[] originals = targetRenderers[i].sharedMaterials;

            // 原样存一份，销毁时恢复。
            originalMaterials[i] = originals;

            // 准备同长度的数组，装本角色对应的实例。
            var instances = new Material[originals.Length];

            // 遍历这个渲染器的每个材质槽。
            for (int j = 0; j < originals.Length; j++)
            {
                Material original = originals[j];

                // 查表：这个原材质在本角色内复制过实例吗？
                //   TryGetValue 一次完成"查+取"：
                //     返回 true  → 找到了，instance 里是现成实例
                //     返回 false → 没找到，instance 是 null
                //   用 ! 取反：没找到才进 if，新建一份并存表。
                //   找到的话不进 if，instance 已经是现成的，下面直接用。
                //   目的：同一角色内相同原材质只复制一份，多个部位共享，省内存。
                if (!materialInstances.TryGetValue(original, out Material instance))
                {
                    instance = new Material(original);
                    materialInstances.Add(original, instance);
                }

                // 把实例填进这个槽对应的位置。
                instances[j] = instance;
            }

            // 把渲染器的材质换成实例数组——之后SetFloat只改实例，不碰共享资产。
            targetRenderers[i].sharedMaterials = instances;
        }
    }

    /// <summary>Unity每帧调用Update；自动播放时按秒推进，未播放时仍把Inspector中的当前值传给ApplyAmount。</summary>
    private void Update()
    {
        if (isPlaying)
        {
            // 以 1/duration 的速度把当前进度向 1 逼近：
            // Time.deltaTime / duration 是这一帧应前进的比例，
            // MoveTowards 保证不会超过 1，总时长约等于 duration，且与帧率无关。
            dissolveAmount = Mathf.MoveTowards(dissolveAmount, 1f, Time.deltaTime / duration);

            // 到 1 自动停止。
            isPlaying = dissolveAmount < 1f;
        }
        ApplyAmount(dissolveAmount);
    }

    /// <summary>外部播放入口：先恢复完整角色并清空旧火星，再从0开始播放。</summary>
    public void PlayDissolve()
    {
        ResetDissolve();
        isPlaying = true;
    }

    /// <summary>外部调用或PlayDissolve调用：停止推进、恢复角色，并立即清空上一轮粒子。</summary>
    public void ResetDissolve()
    {
        isPlaying = false;
        SetDissolveAmount(0f);
        if (emberEmitter != null)
            emberEmitter.ClearParticles();
        for (int i = 0; i < extraEmberEmitters.Length; i++)
        {
            if (extraEmberEmitters[i] != null && extraEmberEmitters[i] != emberEmitter)
                extraEmberEmitters[i].ClearParticles();
        }
    }

    /// <summary>在首领死亡且二阶段火焰褪尽后，把身体、披风与大剑的现有材质切换为保留原底图和双面镂空设置的消融材质实例。</summary>
    public void PrepareRuntimeDissolve(Renderer[] renderers, Material dissolveTemplate, DissolveEmbers[] emitters, float dissolveDuration)
    {
        ReleaseRuntimeInstances();
        targetRenderers = renderers ?? System.Array.Empty<Renderer>();
        duration = Mathf.Max(0.1f, dissolveDuration);
        extraEmberEmitters = emitters ?? System.Array.Empty<DissolveEmbers>();
        if (extraEmberEmitters.Length > 0)
            emberEmitter = extraEmberEmitters[0];

        originalMaterials = new Material[targetRenderers.Length][];
        for (int i = 0; i < targetRenderers.Length; i++)
        {
            Renderer target = targetRenderers[i];
            if (target == null)
            {
                originalMaterials[i] = System.Array.Empty<Material>();
                continue;
            }

            Material[] originals = target.sharedMaterials;
            originalMaterials[i] = originals;
            var instances = new Material[originals.Length];

            for (int j = 0; j < originals.Length; j++)
            {
                Material original = originals[j];
                if (original == null)
                    continue;

                if (!materialInstances.TryGetValue(original, out Material instance))
                {
                    instance = new Material(dissolveTemplate);
                    CopySurfacePropertiesToDissolveInstance(original, instance);
                    materialInstances.Add(original, instance);
                }

                instances[j] = instance;
            }

            target.sharedMaterials = instances;
        }

        SetDissolveAmount(0f);
    }

    /// <summary>从首领或敌人的原有PBR、自定义武器ORM或ShaderGraph材质中解析主颜色贴图及其属性名，防止切换到消融材质时丢失贴图变成白模。</summary>
    private static bool TryResolveSourceBaseTexture(Material source, out string propertyName, out Texture texture)
    {
        string[] candidateProps =
        {
            "_BaseMap",
            "_MainTex",
            "Texture2D_F892CEB7",
            "_AlbedoMap",
            "_ColorMap",
            "_Diffuse"
        };

        for (int i = 0; i < candidateProps.Length; i++)
        {
            string prop = candidateProps[i];
            if (source.HasProperty(prop))
            {
                Texture candidate = source.GetTexture(prop);
                if (candidate != null)
                {
                    propertyName = prop;
                    texture = candidate;
                    return true;
                }
            }
        }

        Shader shader = source.shader;
        if (shader != null)
        {
            int count = shader.GetPropertyCount();
            for (int i = 0; i < count; i++)
            {
                if (shader.GetPropertyType(i) != UnityEngine.Rendering.ShaderPropertyType.Texture)
                    continue;

                string prop = shader.GetPropertyName(i);
                string desc = shader.GetPropertyDescription(i) ?? string.Empty;
                string combined = (prop + " " + desc).ToLowerInvariant();
                if (combined.Contains("normal") || combined.Contains("bump") || combined.Contains("orm") ||
                    combined.Contains("mask") || combined.Contains("metal") || combined.Contains("rough") ||
                    combined.Contains("occlusion") || combined.Contains("noise") || combined.Contains("emission"))
                    continue;

                if (combined.Contains("color") || combined.Contains("base") || combined.Contains("albedo") || combined.Contains("diffuse"))
                {
                    Texture candidate = source.GetTexture(prop);
                    if (candidate != null)
                    {
                        propertyName = prop;
                        texture = candidate;
                        return true;
                    }
                }
            }
        }

        propertyName = null;
        texture = null;
        return false;
    }

    /// <summary>从原有的角色身体或武器材质读取底色贴图、PBR金属度光滑度、法线、环境遮蔽、二阶段披风烧损缺口及双面镂空设置并写入消融材质实例。</summary>
    private static void CopySurfacePropertiesToDissolveInstance(Material source, Material target)
    {
        if (TryResolveSourceBaseTexture(source, out string texProp, out Texture baseTex))
        {
            target.SetTexture("_BaseMap", baseTex);
            target.SetTextureScale("_BaseMap", source.GetTextureScale(texProp));
            target.SetTextureOffset("_BaseMap", source.GetTextureOffset(texProp));
        }

        if (source.HasProperty("_BaseColor"))
            target.SetColor("_BaseColor", source.GetColor("_BaseColor"));
        else if (source.HasProperty("_Color"))
            target.SetColor("_BaseColor", source.GetColor("_Color"));

        bool alphaClipEnabled = source.IsKeywordEnabled("_ALPHATEST_ON")
            || (source.HasProperty("_AlphaClip") && source.GetFloat("_AlphaClip") > 0.5f)
            || source.GetTag("RenderType", false) == "TransparentCutout";
        target.SetFloat("_Cutoff", alphaClipEnabled && source.HasProperty("_Cutoff") ? source.GetFloat("_Cutoff") : (alphaClipEnabled ? 0.33f : 0f));

        if (source.HasProperty("_Cull"))
            target.SetFloat("_Cull", source.GetFloat("_Cull"));

        // 同步原PBR金属度、光滑度、法线与AO贴图，防止金属度为1的黑铁盔甲在消融前变成纯漫反射白膜。
        target.SetFloat("_UsePBRSurface", 1f);

        Texture normalTex = null;
        if (source.HasProperty("_BumpMap"))
            normalTex = source.GetTexture("_BumpMap");
        if (normalTex == null && source.HasProperty("Texture2D_BD29A88"))
            normalTex = source.GetTexture("Texture2D_BD29A88");
        if (normalTex != null)
        {
            target.SetTexture("_BumpMap", normalTex);
            target.SetFloat("_HasNormalMap", 1f);
            target.SetFloat("_BumpScale", source.HasProperty("_BumpScale") ? source.GetFloat("_BumpScale") : 1f);
        }
        else
        {
            target.SetFloat("_HasNormalMap", 0f);
        }

        Texture weaponOrmTex = source.HasProperty("Texture2D_42B296A") ? source.GetTexture("Texture2D_42B296A") : null;
        if (weaponOrmTex != null)
        {
            target.SetTexture("_MetallicGlossMap", weaponOrmTex);
            target.SetFloat("_HasMetallicMap", 1f);
            target.SetFloat("_UseWeaponORM", 1f);
            float forceMetal = (source.HasProperty("_MetalOnly") && source.GetFloat("_MetalOnly") > 0.5f) ? 1f : 0f;
            target.SetFloat("_Metallic", forceMetal);
            target.SetFloat("_Smoothness", 1f);
            target.SetFloat("_OcclusionStrength", 1f);
        }
        else
        {
            target.SetFloat("_UseWeaponORM", 0f);
            bool isBossEmberShader = source.shader != null && source.shader.name == "EnemyEffects/Boss Armor Embers";
            Texture metalGlossTex = source.HasProperty("_MetallicGlossMap") ? source.GetTexture("_MetallicGlossMap") : null;
            if (metalGlossTex != null)
            {
                target.SetTexture("_MetallicGlossMap", metalGlossTex);
                target.SetFloat("_HasMetallicMap", 1f);
                float smoothScale = isBossEmberShader
                    ? (source.HasProperty("_GlossMapScale") ? source.GetFloat("_GlossMapScale") : 1f)
                    : (source.HasProperty("_Smoothness") ? source.GetFloat("_Smoothness") : 1f);
                target.SetFloat("_Smoothness", smoothScale);
            }
            else
            {
                target.SetFloat("_HasMetallicMap", 0f);
                target.SetFloat("_Metallic", source.HasProperty("_Metallic") ? source.GetFloat("_Metallic") : 0f);
                float scalarSmooth = isBossEmberShader
                    ? (source.HasProperty("_Glossiness") ? source.GetFloat("_Glossiness") : 0.5f)
                    : (source.HasProperty("_Smoothness") ? source.GetFloat("_Smoothness") : 0.35f);
                target.SetFloat("_Smoothness", scalarSmooth);
            }

            Texture aoTex = source.HasProperty("_OcclusionMap") ? source.GetTexture("_OcclusionMap") : null;
            if (aoTex != null)
            {
                target.SetTexture("_OcclusionMap", aoTex);
                target.SetFloat("_HasOcclusionMap", 1f);
                target.SetFloat("_OcclusionStrength", source.HasProperty("_OcclusionStrength") ? source.GetFloat("_OcclusionStrength") : 1f);
            }
            else
            {
                target.SetFloat("_HasOcclusionMap", 0f);
            }
        }

        bool hasClothBurn = (source.IsKeywordEnabled("_CLOTH_BURN") || (source.HasProperty("_ClothBurn") && source.GetFloat("_ClothBurn") > 0.5f))
            && source.HasProperty("_ClothWearMap")
            && source.GetTexture("_ClothWearMap") != null;
        if (hasClothBurn)
        {
            target.SetFloat("_UseClothBurn", 1f);
            target.SetTexture("_ClothWearMap", source.GetTexture("_ClothWearMap"));
            if (source.HasProperty("_EmberGrain") && source.GetTexture("_EmberGrain") != null)
                target.SetTexture("_EmberGrain", source.GetTexture("_EmberGrain"));
            target.SetFloat("_ClothBurnProgress", source.HasProperty("_ClothBurnProgress") ? source.GetFloat("_ClothBurnProgress") : 0f);
        }
        else
        {
            target.SetFloat("_UseClothBurn", 0f);
        }
    }

    /// <summary>重新绑定运行时消融渲染器前，先将已有渲染器恢复原材质并销毁旧的消融材质实例。</summary>
    private void ReleaseRuntimeInstances()
    {
        if (originalMaterials != null)
        {
            for (int i = 0; i < targetRenderers.Length && i < originalMaterials.Length; i++)
            {
                if (targetRenderers[i] != null)
                    targetRenderers[i].sharedMaterials = originalMaterials[i];
            }
        }

        foreach (Material material in materialInstances.Values)
        {
            if (material != null)
                Destroy(material);
        }
        materialInstances.Clear();
    }

    /// <summary>调用方传入0到1的进度，同时更新滑动条和材质，下一次绘制就使用这个值。</summary>
    public void SetDissolveAmount(float amount)
    {
        dissolveAmount = amount;
        ApplyAmount(amount);
    }

    /// <summary>Update或SetDissolveAmount传入当前进度；每个材质都收到同一个数值。</summary>
    private void ApplyAmount(float amount)
    {
        foreach (Material material in materialInstances.Values)
        {
            // 属性名对应Shader里的_DissolveAmount，下一次绘制时Shader就会读取新值。
            material.SetFloat("_DissolveAmount", amount);
        }
    }

    /// <summary>组件停用或退出Play时停止推进并恢复完整状态，不把运行进度写回材质资产。</summary>
    private void OnDisable()
    {
        isPlaying = false;
        dissolveAmount = 0f;
        ApplyAmount(0f);
    }

    /// <summary>组件移除时恢复仍存在的渲染器，再释放本角色创建的实例；场景卸载时渲染器可能已被销毁。</summary>
    private void OnDestroy()
    {
        ReleaseRuntimeInstances();
    }
}
