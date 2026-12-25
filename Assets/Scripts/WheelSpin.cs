using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Bàn xoay gốm: quay mặt bàn, tăng/giảm tốc mượt, và tìm khối đất đang nằm trên bàn.
/// Gắn lên GameObject gốc của bàn xoay.
/// </summary>
public class WheelSpin : MonoBehaviour
{
    [Header("Mặt bàn")]
    [Tooltip("Object mặt bàn sẽ quay (pivot ở tâm)")]
    public Transform platter;
    public float maxRpm = 120f;
    [Tooltip("Bao nhiêu giây để đạt tốc độ tối đa")]
    public float spinUpSeconds = 0.7f;
    public bool startOn = false;

    [Header("Điều khiển (tùy chọn)")]
    [Tooltip("Nút bật/tắt bàn, ví dụ Primary Button của tay trái. Để trống nếu dùng nút bấm trong cảnh.")]
    public InputActionProperty toggleAction;

    [Header("Tìm khối đất")]
    [Tooltip("Điểm trên mặt bàn nơi đặt đất (thường là Attach Transform của Socket)")]
    public Transform clayAnchor;
    public float detectRadius = 0.12f;

    [Header("Âm thanh (tùy chọn)")]
    public AudioSource spinAudio;

    public bool IsOn { get; private set; }
    public float CurrentRpm { get; private set; }
    public bool IsSpinning => CurrentRpm > maxRpm * 0.3f;
    public ClayLathe CurrentClay { get; private set; }

    readonly Collider[] hits = new Collider[8];

    void Start()
    {
        IsOn = startOn;
    }

    void OnEnable()
    {
        if (toggleAction.action != null) toggleAction.action.Enable();
    }

    void Update()
    {
        if (toggleAction.action != null && toggleAction.action.WasPressedThisFrame())
            Toggle();

        // Tăng/giảm tốc mượt
        float target = IsOn ? maxRpm : 0f;
        float step = maxRpm / Mathf.Max(0.01f, spinUpSeconds) * Time.deltaTime;
        CurrentRpm = Mathf.MoveTowards(CurrentRpm, target, step);

        // rpm -> độ/giây: rpm * 360 / 60 = rpm * 6
        if (platter != null)
            platter.Rotate(0f, CurrentRpm * 6f * Time.deltaTime, 0f, Space.World);   // quanh trục đứng, kể cả khi mô hình có góc xoay gốc

        UpdateAudio();
        FindClay();
    }

    void FindClay()
    {
        CurrentClay = null;
        Transform anchor = clayAnchor != null ? clayAnchor : platter;
        if (anchor == null) return;

        int n = Physics.OverlapSphereNonAlloc(anchor.position, detectRadius, hits,
                                              ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < n; i++)
        {
            var clay = hits[i].GetComponentInParent<ClayLathe>();
            if (clay != null && !clay.locked) { CurrentClay = clay; return; }
        }
    }

    void UpdateAudio()
    {
        if (spinAudio == null) return;
        float t = CurrentRpm / maxRpm;
        spinAudio.volume = t;
        spinAudio.pitch = 0.6f + 0.6f * t;
        if (t > 0.01f && !spinAudio.isPlaying) spinAudio.Play();
        else if (t <= 0.01f && spinAudio.isPlaying) spinAudio.Stop();
    }

    // Gọi được từ UnityEvent (ví dụ XR Simple Interactable > Select Entered, hoặc nút UI)
    public void Toggle() => IsOn = !IsOn;
    public void SetOn(bool on) => IsOn = on;

    void OnDrawGizmosSelected()
    {
        Transform anchor = clayAnchor != null ? clayAnchor : platter;
        if (anchor == null) return;
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(anchor.position, detectRadius);
    }
}
