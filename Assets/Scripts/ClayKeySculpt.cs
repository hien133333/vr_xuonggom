using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// CHỈ ĐỂ THỬ TRÊN MÁY TÍNH.
/// Chọn tầng: trỏ tia của tay cầm (Aim From) vào đất, tầng được trỏ sẽ tự chọn;
/// hoặc dùng phím - và = (một vòng trắng đánh dấu tầng đang chọn).
/// Giữ phím , (dấu phẩy) để bóp vào, giữ phím . (dấu chấm) để kéo ra.
/// Giữ phím / (gạch chéo) để mở lòng bình (làm rỗng ở giữa).
/// Trên kính / tay cầm (chế độ tia): trỏ tia tay phải vào đất rồi
///   giữ cò (trigger) = bóp vào, giữ nút A = kéo ra, giữ nút B = mở lòng.
/// Gắn lên Clay.
/// </summary>
[RequireComponent(typeof(ClayLathe))]
public class ClayKeySculpt : MonoBehaviour
{
    public Key phimXuongTang = Key.Minus;     // - : xuống 1 tầng ([ ] trùng phím chọn tay của XR Simulator)
    public Key phimLenTang = Key.Equals;     // = : lên 1 tầng
    public Key squeezeKey = Key.Comma;       // , : bóp vào
    public Key widenKey = Key.Period;        // . : kéo ra
    public Key openKey = Key.Slash;          // / : mở lòng bình
    [Tooltip("Mỗi khung hình, tay ảo nằm lệch vào trong / ra ngoài bề mặt bao nhiêu mét")]
    public float push = 0.01f;
    public int selectedRing = 12;
    [Tooltip("Kéo Right Controller vào đây: trỏ tia vào đất để chọn tầng. Để trống nếu chỉ dùng phím - =")]
    public Transform aimFrom;
    [Tooltip("Cho phép vuốt bằng nút tay cầm phải khi đang trỏ tia vào đất")]
    public bool useControllerButtons = true;
    [Tooltip("Bàn xoay. Chỉ vuốt được khi đất đang nằm trên bàn và bàn đang quay. Để trống thì tự tìm.")]
    public WheelSpin wheel;

    InputAction trigAct, aAct, bAct;
    bool aiming;

    ClayLathe clay;
    Collider col;
    LineRenderer marker;
    float nextMove;

    void Start()
    {
        clay = GetComponent<ClayLathe>();
        col = GetComponent<Collider>();
        if (wheel == null) wheel = FindAnyObjectByType<WheelSpin>();
        var go = new GameObject("SelectedRingMarker");
        go.transform.SetParent(transform, false);
        marker = go.AddComponent<LineRenderer>();
        marker.useWorldSpace = false;
        marker.loop = true;
        marker.positionCount = 48;
        marker.widthMultiplier = 0.004f;
        marker.sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = Color.white };
        marker.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    void OnEnable()
    {
        // Gắn thẳng vào nút của tay cầm phải (chạy cả trên kính thật lẫn Simulator)
        trigAct = new InputAction("BopVao", InputActionType.Value, "<XRController>{RightHand}/trigger");
        aAct = new InputAction("KeoRa", InputActionType.Button, "<XRController>{RightHand}/primaryButton");
        bAct = new InputAction("MoLong", InputActionType.Button, "<XRController>{RightHand}/secondaryButton");
        trigAct.Enable(); aAct.Enable(); bAct.Enable();
    }

    void OnDisable()
    {
        trigAct?.Disable(); aAct?.Disable(); bAct?.Disable();
    }

    void Update()
    {
        if (clay == null || clay.radii == null) return;
        var kb = Keyboard.current;
        int n = clay.rings;

        // Chọn tầng bằng tia của tay cầm: trỏ vào đâu trên khối đất thì chọn tầng đó
        if (aimFrom != null)
        {
            if (col == null) col = GetComponent<Collider>();
            Ray ray = new Ray(aimFrom.position, aimFrom.forward);
            RaycastHit hit = default;
            aiming = col != null && col.Raycast(ray, out hit, 5f);
            if (aiming)
            {
                float hy = transform.InverseTransformPoint(hit.point).y;
                selectedRing = Mathf.Clamp(Mathf.RoundToInt(hy / clay.height * (n - 1)), 0, n - 1);
            }
        }

        // Chọn tầng: giữ phím thì cứ 0,1 giây đổi 1 tầng
        if (kb != null && Time.time >= nextMove)
        {
            if (kb[phimLenTang].isPressed) { selectedRing = Mathf.Min(n - 1, selectedRing + 1); nextMove = Time.time + 0.1f; }
            else if (kb[phimXuongTang].isPressed) { selectedRing = Mathf.Max(0, selectedRing - 1); nextMove = Time.time + 0.1f; }
        }

        float y = (float)selectedRing / (n - 1) * clay.height;
        float r = clay.radii[selectedRing];

        // Vẽ vòng trắng ở tầng đang chọn, nằm sát ngoài bề mặt đất
        float rm = r + 0.004f;
        for (int k = 0; k < marker.positionCount; k++)
        {
            float a = k / (float)marker.positionCount * Mathf.PI * 2f;
            marker.SetPosition(k, new Vector3(Mathf.Cos(a) * rm, y, Mathf.Sin(a) * rm));
        }
        // chỉ vuốt được khi đất đang nằm trên bàn xoay (giống vuốt bằng tay)
        bool trenBan = wheel == null || wheel.CurrentClay == clay;
        marker.enabled = !clay.locked && trenBan;

        if (clay.locked || !trenBan) return;
        if (wheel != null && !wheel.IsSpinning) return;   // bàn chưa quay thì không vuốt được
        bool btn = useControllerButtons && aiming;     // nút tay cầm chỉ có tác dụng khi đang trỏ vào đất
        bool open = (kb != null && kb[openKey].isPressed) || (btn && bAct.IsPressed());
        if (open) { clay.Open(Time.deltaTime); return; }
        bool squeeze = (kb != null && kb[squeezeKey].isPressed) || (btn && trigAct.ReadValue<float>() > 0.5f);
        bool widen = (kb != null && kb[widenKey].isPressed) || (btn && aAct.IsPressed());
        if (!squeeze && !widen) return;

        // Tay ảo đặt ở tầng đang chọn, lệch vào trong hoặc ra ngoài bề mặt một chút
        // giữ Ctrl khi bóp = ấn mạnh tay (đất có thể văng ra). Shift trùng phím của XR Simulator
        bool manh = kb != null && (kb[Key.LeftCtrl].isPressed || kb[Key.RightCtrl].isPressed);
        float luc = squeeze && manh ? push * 3f : push;
        float target = squeeze ? r - luc : r + push;
        Vector3 local = new Vector3(target, y, 0f);
        clay.Sculpt(clay.transform.TransformPoint(local), Time.deltaTime);
    }
}
