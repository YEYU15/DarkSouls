using UnityEngine;

/// <summary>S6d新增：用播放和重置按钮，在独立场景中演示一次完整消融。</summary>
public class S6d_DissolvePlayback : MonoBehaviour
{
    /// <summary>S6d新增：接收自动进度的组件，继续由它统一更新身体和装备材质。</summary>
    [SerializeField]
    private S5c2_DissolveGroup dissolveGroup = null;

    /// <summary>S6d新增：提供火星粒子系统，重置或重播时清除上一轮火星。</summary>
    [SerializeField]
    private S6a_SparkEmitter sparkEmitter = null;

    /// <summary>S6d新增：从进度0播放到1所需的秒数，必须大于0。</summary>
    [SerializeField, Min(0.1f)]
    private float duration = 3f;

    /// <summary>S6d新增：S6a在Awake创建的粒子系统，只在重置时清空，不中断正常结束后的消散。</summary>
    private ParticleSystem particles;

    /// <summary>S6d新增：点击播放后为true，进度到1或点击重置后为false。</summary>
    private bool isPlaying = false;

    // S6d新增：Unity在所有Awake之后调用Start，此时可以取得S6a创建的粒子系统。
    private void Start()
    {
        particles = sparkEmitter.GetComponent<ParticleSystem>();
    }

    // S6d新增：Unity每帧调用Update；按秒推进并停在1，S6c随后在LateUpdate读取同一个进度。
    private void Update()
    {
        if (!isPlaying) return;

        // 以 1/duration 的速度把当前进度向 1 逼近：
        // Time.deltaTime / duration 是这一帧应前进的比例，
        // MoveTowards 保证不会超过 1，总时长约等于 duration，且与帧率无关。
        float amount = Mathf.MoveTowards(dissolveGroup.DissolveAmount, 1f, Time.deltaTime / duration);
        dissolveGroup.SetDissolveAmount(amount);

        // 到 1 自动停止。
        isPlaying = amount < 1f;
    }

    // S6d新增：按钮调用本方法；先恢复完整角色并清空旧火星，再从0开始播放。
    public void PlayDissolve()
    {
        ResetDissolve();
        isPlaying = true;
    }

    // S6d新增：按钮或PlayDissolve调用本方法，停止推进、恢复角色，并立即清空上一轮粒子。
    public void ResetDissolve()
    {
        isPlaying = false;
        dissolveGroup.SetDissolveAmount(0f);
        particles.Clear(true);
    }

    // S6d新增：Unity调用OnGUI绘制练习按钮；只有点击时才调用对应方法，不在这里推进时间。
    private void OnGUI()
    {
        if (GUI.Button(new Rect(20f, 20f, 160f, 36f), "播放消融"))
            PlayDissolve();

        if (GUI.Button(new Rect(190f, 20f, 100f, 36f), "重置"))
            ResetDissolve();

        GUI.Label(new Rect(20f, 62f, 320f, 26f),
            $"消融进度：{dissolveGroup.DissolveAmount:P0}    时长：{duration:0.0}秒");
    }
}
