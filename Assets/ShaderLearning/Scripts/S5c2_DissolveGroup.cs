using UnityEngine;

/// <summary>S5c2新增：通过一个Inspector进度控制本批独立材质，让身体与装备一起消融。</summary>
public class S5c2_DissolveGroup : MonoBehaviour
{
    /// <summary>S5c2新增：仅填写本批独立的消融材质，使用这些材质的部位会一起变化。</summary>
    [SerializeField]
    private Material[] dissolveMaterials = System.Array.Empty<Material>();

    /// <summary>S5c2新增：手动调整的统一进度，0保留完整角色，1裁掉所有已接入部位。</summary>
    [SerializeField, Range(0f, 1f)]
    private float dissolveAmount = 0f;

    /// <summary>S6b新增：供火星脚本读取同一个消融进度，滑动条仍由本组件保存和写入材质。</summary>
    public float DissolveAmount => dissolveAmount;

    // S6d新增：自动播放脚本传入0到1的进度，同时更新滑动条和材质，避免依赖两个Update的先后顺序。
    public void SetDissolveAmount(float amount)
    {
        dissolveAmount = amount;
        ApplyAmount(amount);
    }

    // S5c2新增：Unity在Play期间每帧调用Update，将Inspector中的当前值传给ApplyAmount。
    private void Update()
    {
        ApplyAmount(dissolveAmount);
    }

    // S5c2新增：组件停用或退出Play时恢复材质进度，避免练习材质继续保持消失状态。
    private void OnDisable()
    {
        ApplyAmount(0f);
    }

    // S5c2新增：Update传入当前进度，OnDisable传入0；每个材质都收到同一个数值。
    private void ApplyAmount(float amount)
    {
        // S5c2新增：ponytail: 直接修改本批独立材质；正式支持多个敌人独立消融时，再使用每个角色自己的材质实例。
        foreach (Material material in dissolveMaterials)
        {
            // S5c2新增：属性名对应Shader里的_DissolveAmount，下一次绘制时Shader就会读取新值。
            material.SetFloat("_DissolveAmount", amount);
        }
    }
}
