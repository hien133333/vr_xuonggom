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
    float lucDungCuoi = -10f;
    readonly System.Collections.Generic.List<Transform> nguonTia = new System.Collections.Generic.List<Transform>();
    float lanTimTia;

    /// <summary>
    /// Tia của tay nào (trái hoặc phải) đang trỏ vào khối đất thì lấy tầng ở đó.
    /// Dò theo hình đất thật, nới thêm 3 cm để trỏ vào vòng mẫu nằm ngoài đất cũng trúng.
    /// </summary>
    bool TiaTrungDat(out int tang)
    {
        tang = -1;
        if (Time.time >= lanTimTia)
        {
            lanTimTia = Time.time + 2f;
            nguonTia.Clear();
            if (aimFrom != null) nguonTia.Add(aimFrom);
            foreach (var it in FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Interactors.XRBaseInteractor>(FindObjectsSortMode.None))
                if (it.handedness != UnityEngine.XR.Interaction.Toolkit.Interactors.InteractorHandedness.None
                    && !(it is UnityEngine.XR.Interaction.Toolkit.Interactors.XRSocketInteractor)
                    && it.isActiveAndEnabled && !nguonTia.Contains(it.transform))
                    nguonTia.Add(it.transform);
        }
        foreach (var t in nguonTia)
            if (t != null && t.gameObject.activeInHierarchy && clay.TiaTrungTang(new Ray(t.position, t.forward), 5f, 0.03f, out tang)) return true;
        return false;
    }
    ClayShapeGuide guide;

    /// <summary>Đưa tầng về đúng tầng có vẽ vòng mẫu gần nhất, để vòng trắng luôn trùng một vòng mẫu.</summary>
    int BamVong(int tang)
    {
        int n = clay.rings;
        int buoc = guide != null ? Mathf.Max(1, guide.buocVong) : 1;
        int cuoi = (n - 1) / buoc * buoc;                             // vòng mẫu cao nhất có vẽ
        return Mathf.Clamp(Mathf.RoundToInt(tang / (float)buoc) * buoc, 0, cuoi);
    }

    void Start()
    {
        clay = GetComponent<ClayLathe>();
        col = GetComponent<Collider>();
        if (wheel == null) wheel = FindAnyObjectByType<WheelSpin>();
        guide = GetComponent<ClayShapeGuide>();
        selectedRing = BamVong(selectedRing);
        var go = new GameObject("SelectedRingMarker");
        go.transform.SetParent(transform, false);
        marker = go.AddComponent<LineRenderer>();
        marker.useWorldSpace = false;
        marker.loop = true;
        marker.positionCount = 48;
        marker.widthMultiplier = 0.005f;
        marker.sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = new Color(0.35f, 0.75f, 1f) };   // xanh dương: khác hẳn vòng mẫu (trắng / xanh lá)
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

        // Chọn tầng bằng tia của tay cầm: trỏ vào đâu trên khối đất thì chọn tầng đó (tay nào trỏ cũng được)
        {
            aiming = TiaTrungDat(out int tangTrung);                      // dò đúng mặt đất thật, không dùng collider
            if (aiming) selectedRing = BamVong(tangTrung);
        }

        // Chọn tầng: giữ phím thì cứ 0,1 giây đổi 1 tầng
        if (kb != null && Time.time >= nextMove)
        {
            int buoc = guide != null ? Mathf.Max(1, guide.buocVong) : 1;       // nhảy đúng từ vòng mẫu này sang vòng mẫu kế
            if (kb[phimLenTang].isPressed) { selectedRing = BamVong(selectedRing + buoc); nextMove = Time.time + 0.15f; }
            else if (kb[phimXuongTang].isPressed) { selectedRing = BamVong(selectedRing - buoc); nextMove = Time.time + 0.15f; }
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
        // vòng chọn tầng chỉ hiện khi đang dùng phím / tia (2 giây gần nhất), đỡ rối mắt
        bool dungPhim = kb != null && (kb[phimLenTang].isPressed || kb[phimXuongTang].isPressed || kb[squeezeKey].isPressed || kb[widenKey].isPressed || kb[openKey].isPressed);
        if (dungPhim || aiming) lucDungCuoi = Time.time;
        // có vòng mẫu thì tô chính vòng mẫu đang chọn thành màu trắng (khỏi vẽ thêm vòng riêng)
        if (guide != null) { guide.VongDangChon = trenBan && !clay.locked ? selectedRing : -1; marker.enabled = false; }
        else marker.enabled = !clay.locked && trenBan && Time.time - lucDungCuoi < 2f;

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
