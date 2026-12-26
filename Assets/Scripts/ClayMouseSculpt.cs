using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// CHỈ ĐỂ THỬ TRÊN MÁY TÍNH (không có kính VR).
/// Trỏ chuột vào khối đất rồi giữ phím:
///   J = bóp vào (đất thon lại, cao lên)
///   L = kéo ra  (đất phình ra, thấp xuống)
/// Gắn lên bất kỳ object nào trong scene (ví dụ Clay). Khi build ra kính thì bỏ tick script này.
/// </summary>
public class ClayMouseSculpt : MonoBehaviour
{
    public ClayLathe clay;
    [Tooltip("Để trống thì dùng camera chính")]
    public Camera cam;
    [Tooltip("Nếu gán thì chỉ vuốt được khi bàn đang quay")]
    public WheelSpin wheel;

    public Key squeezeKey = Key.J;   // bóp vào
    public Key widenKey = Key.L;     // kéo ra
    [Tooltip("Mỗi khung hình, điểm tay ảo nằm lệch vào trong / ra ngoài bề mặt bao nhiêu mét")]
    public float push = 0.01f;

    Collider clayCollider;

    void Update()
    {
        if (clay == null || clay.locked) return;
        var kb = Keyboard.current;
        var mouse = Mouse.current;
        if (kb == null || mouse == null) return;

        bool squeeze = kb[squeezeKey].isPressed;
        bool widen = kb[widenKey].isPressed;
        if (!squeeze && !widen) return;
        if (wheel != null && !wheel.IsSpinning) return;

        if (cam == null) cam = Camera.main;
        if (cam == null) return;
        if (clayCollider == null) clayCollider = clay.GetComponent<Collider>();
        if (clayCollider == null) return;

        // Bắn tia từ camera qua vị trí chuột, chỉ xét collider của khối đất
        Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
        if (!clayCollider.Raycast(ray, out RaycastHit hit, 10f)) return;

        // Đổi điểm trúng sang toạ độ riêng của khối đất: biết độ cao (tầng) và hướng từ trục ra
        Vector3 p = clay.transform.InverseTransformPoint(hit.point);
        Vector2 dir = new Vector2(p.x, p.z);
        if (dir.sqrMagnitude < 1e-8f) return;
        dir.Normalize();

        float r = clay.RadiusAtLocalY(p.y);                     // bán kính hiện tại ở độ cao đó
        float target = squeeze ? r - push : r + push;           // tay ảo nằm trong hoặc ngoài bề mặt
        Vector3 local = new Vector3(dir.x * target, p.y, dir.y * target);

        clay.Sculpt(clay.transform.TransformPoint(local), Time.deltaTime);
    }
}
