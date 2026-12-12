using UnityEngine;

/// <summary>
/// 在游戏运行期间使环境飘灰粒子发射盒跟随主相机移动，并在相机进入地下出生石棺墓室时暂停室外灰烬发射。
/// </summary>
[DisallowMultipleComponent]
public sealed class AmbientAshFollower : MonoBehaviour
{
    /// <summary>缓存同物体上的环境灰烬粒子系统组件，用于控制进入地下墓室时的发射开关。</summary>
    [SerializeField]
    private ParticleSystem ashParticles;

    /// <summary>粒子发射盒相对于主相机位置的垂直抬升偏移量（米），使飘落灰烬覆盖相机上方视野。</summary>
    [SerializeField]
    private float verticalOffset = 3.5f;

    /// <summary>西山地下出生墓室门洞分界X坐标；相机X小于该阈值且低于门洞高度时判定为处于室内墓室。</summary>
    [SerializeField]
    private float indoorCryptMaxX = -71.2f;

    /// <summary>西山地下出生墓室门洞分界Y坐标；相机Y低于该高度且X位于门洞西侧时暂停室外飘灰。</summary>
    [SerializeField]
    private float indoorCryptMaxY = 2.2f;

    /// <summary>在组件唤醒时缓存同物体挂载的粒子系统引用。</summary>
    private void Awake()
    {
        if (ashParticles == null)
        {
            ashParticles = GetComponent<ParticleSystem>();
        }
    }

    /// <summary>在每帧相机变换更新完成后将世界空间发射盒对齐至主相机周围，并根据室内外位置切换发射状态。</summary>
    private void LateUpdate()
    {
        Camera mainCam = Camera.main;
        if (mainCam == null)
        {
            return;
        }

        Vector3 camPos = mainCam.transform.position;
        transform.position = new Vector3(camPos.x, camPos.y + verticalOffset, camPos.z);

        if (ashParticles != null)
        {
            bool insideUndergroundCrypt = camPos.x < indoorCryptMaxX && camPos.y < indoorCryptMaxY;
            ParticleSystem.EmissionModule emission = ashParticles.emission;
            bool shouldEmit = !insideUndergroundCrypt;
            if (emission.enabled != shouldEmit)
            {
                emission.enabled = shouldEmit;
            }
        }
    }
}
