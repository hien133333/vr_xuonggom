using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

/// <summary>
/// Gắn lên MỖI tay (Left/Right Controller trong XR Origin).
/// Khi bàn đang quay + giữ cò (trigger) + tay chạm bề mặt đất -> vuốt gốm, kèm rung tay cầm.
/// Dùng cò thay vì nút grip để không vô tình nhấc khối đất ra khỏi bàn.
/// </summary>
public class ClayHandSculptor : MonoBehaviour
{
    [Tooltip("Điểm chạm (đầu ngón tay). Để trống thì dùng vị trí tay cầm.")]
    public Transform fingerTip;
    public WheelSpin wheel;

    [Tooltip("Action đọc lực bóp cò, ví dụ XRI Right Interaction/Activate Value")]
    public InputActionProperty sculptAction;
    public bool requireButton = true;

    [Header("Rung tay cầm")]
    public XRNode hand = XRNode.RightHand;
    [Range(0f, 1f)] public float hapticAmplitude = 0.25f;

    [Header("Hiển thị (tùy chọn)")]
    [Tooltip("Một quả cầu nhỏ ở đầu ngón tay, hiện lên khi đang chạm đất")]
    public GameObject touchIndicator;

    [Header("Kiểm tra lỗi")]
    [Tooltip("In trạng thái ra Console mỗi 0,5 giây để biết vì sao chưa vuốt được")]
    public bool debugLog = false;
    float nextLog;

    public bool IsTouching { get; private set; }

    void OnEnable()
    {
        if (sculptAction.action != null) sculptAction.action.Enable();
    }

    void Update()
    {
        Transform tip = fingerTip != null ? fingerTip : transform;
        ClayLathe clay = wheel != null ? wheel.CurrentClay : null;

        bool pressed = !requireButton ||
                       (sculptAction.action != null && sculptAction.action.ReadValue<float>() > 0.5f);

        IsTouching = false;
        if (clay != null && pressed && wheel.IsSpinning)
        {
            if (clay.IsPressingTop(tip.position))
            {
                clay.Open(Time.deltaTime);          // ấn vào giữa đỉnh: mở lòng bình
                IsTouching = true;
            }
            else
                IsTouching = clay.Sculpt(tip.position, Time.deltaTime);
        }

        if (IsTouching)
        {
            var device = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(hand);
            if (device.isValid) device.SendHapticImpulse(0u, hapticAmplitude, 0.05f);
        }

        if (touchIndicator != null && touchIndicator.activeSelf != IsTouching)
            touchIndicator.SetActive(IsTouching);

        if (debugLog && Time.time >= nextLog)
        {
            nextLog = Time.time + 0.5f;
            string kc = "—";
            if (clay != null)
            {
                float d = clay.SurfaceDistance(tip.position);
                float day = clay.transform.position.y;
                float mieng = day + clay.height;
                string caoDo = $" [tay cao {tip.position.y:0.00} m, đất từ {day:0.00} đến {mieng:0.00} m]";
                if (d < 0f)
                    kc = (tip.position.y > mieng ? "tay CAO hơn miệng đất" : "tay THẤP hơn đáy đất") + caoDo;
                else
                    kc = d.ToString("0.000") + " m (cần ≤ " + clay.touchRange + ")" + caoDo;
            }
            Debug.Log($"[{name}] Wheel: {(wheel != null ? "có" : "THIẾU")} | " +
                      $"Tìm thấy đất: {(clay != null ? "có" : "KHÔNG")} | " +
                      $"Bàn đang quay: {(wheel != null && wheel.IsSpinning ? "có" : "KHÔNG")} | " +
                      $"Nút: {(pressed ? "đang giữ" : "KHÔNG")} | " +
                      $"Cách bề mặt: {kc} | Đang vuốt: {IsTouching}");
        }
    }
}
