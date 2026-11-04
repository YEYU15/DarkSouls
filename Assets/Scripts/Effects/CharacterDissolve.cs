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
        emberEmitter.ClearParticles();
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
        for (int i = 0; i < targetRenderers.Length; i++)
        {
            if (targetRenderers[i] != null)
                targetRenderers[i].sharedMaterials = originalMaterials[i];
        }
        foreach (Material material in materialInstances.Values)
            Destroy(material);
    }
}
