using Unity.VisualScripting;
using UnityEngine;

public static class TransformHelpers
{
    // 编译器看到 this Transform parent 时，会在后台做一次静态方法调用的转换
    // myTransform.DeepSeek("Player") 被翻译成 TransformHelpers.DeepSeek(myTransform, "Player")
    public static Transform DeepSeek(this Transform parent, string TargetName)
    {
        // Transform 类实现了 IEnumerable 接口, 可以获取子物体
        foreach (Transform child in parent)
        {
            if (child.name == TargetName)
            {
                return child;
            }
            Transform result = DeepSeek(child, TargetName);
            if (result != null)
            {
                return result;
            }
        }

        return null;
    }
}
