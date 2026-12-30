using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// BƯỚC NUNG. Gắn lên lò 01_LoBau. Nối tiếp bước tráng men (TrangMen) của Quỳnh.
///
/// Luật chơi:
///  1. Tráng men xong -> chữ "Đem bình vào lò" + dấu vàng ở cửa lò.
///  2. Mở cửa lò (trỏ tia vào cửa + Grip, hoặc phím 7), đặt bình vào chỗ đặt bình, đóng cửa.
///  3. Giữ cần lửa (trỏ tia vào cần + Grip, hoặc giữ phím 9): lửa to, nhiệt tăng. Thả ra: nhiệt giảm.
///     Lần giữ cần đầu tiên khi đã có bình và cửa đóng thì bắt đầu nung (hoặc bấm phím 8).
///  4. Mẻ nung dài <thoiGianNung> giây. Kim nhiệt nằm trong VÙNG XANH đủ <canTrongVung> giây là ĐẠT.
///     Chưa đủ: phần lớn thời gian quá nóng -> "Quá lửa: bình nứt"; quá nguội -> "Non lửa: men chưa chín".
///  5. Đạt: lớp men của bình bóng lên. Hỏng: men xỉn / sẫm. Bấm phím 8 hoặc giữ cần lần nữa để nung lại.
///
/// Các ô để trống thì script tự tìm theo tên: SM_CuaLo, SM_KimNhiet, SM_CanLua, TrangMen trong scene.
/// </summary>
public class LoNung : MonoBehaviour
{
    [Header("Bộ phận (để trống: tự tìm theo tên)")]
    public Transform cuaLo;                 // SM_CuaLo, điểm gốc ở bản lề
    public Transform kimNhiet;              // SM_KimNhiet
    public Transform canLua;                // SM_CanLua
    public XRSocketInteractor choDatBinh;   // để trống: tự tạo bên trong lò, ngay sau cửa
    public TrangMen trangMen;               // bước trước (của Quỳnh)
    public Light anhLua;                    // tuỳ chọn: đèn trong lò

    [Header("Cửa lò")]
    public float gocMoCua = 100f;
    public Vector3 trucBanLe = Vector3.up;

    [Header("Kim nhiệt")]
    public float gocKimMin = 120f;
    public float gocKimMax = -120f;
    public Vector3 trucKim = Vector3.forward;

    [Header("Nhiệt độ (°C)")]
    public float nhietMax = 1400f;
    [Tooltip("Gốm sành nung chín khoảng 1.100–1.280°C")]
    public float vungXanhTu = 1200f;
    public float vungXanhDen = 1280f;
    public float tocDoTang = 260f;
    public float tocDoGiam = 140f;
    public float daoDong = 60f;

    [Header("Luật chơi")]
    public float thoiGianNung = 25f;
    public float canTrongVung = 10f;
    [Tooltip("Thử nhanh khi chưa làm xong bước tráng men: tick để lò mở luôn từ đầu")]
    public bool khongCanTrangMen = false;

    [Header("Phím thử trên máy tính")]
    public Key phimCua = Key.Digit7;
    public Key phimDot = Key.Digit8;
    public Key phimGiuLua = Key.Digit4;   // 9 trùng phím của XR Simulator
    [Tooltip("Thử nhanh: đưa thẳng bình đang có (khối đất ở bàn xoay) vào lò, khỏi phải bê")]
    public Key phimDuaBinh = Key.Digit6;

    public UnityEvent khiXong;

    public enum TrangThai { ChuaMo, ChoBinh, DangNung, Xong }
    public TrangThai trangThai { get; private set; } = TrangThai.ChuaMo;
    public float Nhiet { get; private set; } = 25f;
    public float GiayTrongVung { get; private set; }
    public bool Dat { get; private set; }
    public string KetQua { get; private set; } = "";
    public bool CuaMo { get; private set; }

    Quaternion cuaDong, kimGoc;
    float giayDaNung, giayQuaNong, giayQuaNguoi, pha;
    bool dangGiuLua;
    BangChu bang;
    DauCho dau;
    string thongBao = ""; float hetThongBao;

    void Start()
    {
        cuaLo ??= TimCon("SM_CuaLo");
        kimNhiet ??= TimTrongScene("SM_KimNhiet");
        canLua ??= TimTrongScene("SM_CanLua");
        if (trangMen == null) trangMen = FindAnyObjectByType<TrangMen>();
        if (cuaLo != null) cuaDong = cuaLo.localRotation;
        if (kimNhiet != null) kimGoc = kimNhiet.localRotation;
        pha = Random.value * 100f;

        // Cửa và cần lửa: trỏ tia + Grip để dùng
        var tuongTacCua = ChoTuongTac(cuaLo);
        if (tuongTacCua != null) tuongTacCua.selectEntered.AddListener(_ => DoiCua());
        var tuongTacCan = ChoTuongTac(canLua);
        if (tuongTacCan != null)
        {
            tuongTacCan.selectEntered.AddListener(_ => { dangGiuLua = true; if (trangThai == TrangThai.ChoBinh || trangThai == TrangThai.Xong) DotLo(); });
            tuongTacCan.selectExited.AddListener(_ => dangGiuLua = false);
        }

        if (choDatBinh == null) choDatBinh = TaoChoDatBinh();
        CapNhatSocket();
        Debug.Log($"[Lò nung] Tìm thấy: cửa = {(cuaLo ? cuaLo.name : "KHÔNG")}, kim = {(kimNhiet ? kimNhiet.name : "KHÔNG")}, " +
                  $"cần lửa = {(canLua ? canLua.name : "KHÔNG")}, tráng men = {(trangMen ? "có" : "KHÔNG")}, " +
                  $"bỏ qua tráng men = {khongCanTrangMen}, chỗ đặt bình tại {choDatBinh.transform.position}");

        Vector3 tren = Bao(transform).center + Vector3.up * (Bao(transform).extents.y + 0.35f);
        // chữ hướng dẫn đặt ngay trên cần lửa + kim nhiệt (ngang tầm mắt), vừa nhìn kim vừa đọc chữ
        Transform moc = kimNhiet != null ? kimNhiet : canLua;
        if (moc != null)
        {
            Bounds bc = Bao(moc);
            if (canLua != null) bc.Encapsulate(Bao(canLua));
            Vector3 raNgoai = Vector3.ProjectOnPlane(bc.center - Bao(transform).center, Vector3.up);
            raNgoai = raNgoai.sqrMagnitude > 0.0001f ? raNgoai.normalized : Vector3.zero;
            tren = new Vector3(bc.center.x, bc.max.y + 0.3f, bc.center.z) + raNgoai * 0.15f;
        }
        bang = BangChu.Tao("ChuLoNung", tren);
        bang.Viet("");
    }

    void Update()
    {
        // Mở lò khi bước tráng men xong
        if (trangThai == TrangThai.ChuaMo && (khongCanTrangMen || (trangMen != null && trangMen.DaXong)))
        {
            trangThai = TrangThai.ChoBinh;
            Vector3 cho = cuaLo != null ? Bao(cuaLo).center + Vector3.up * 0.6f : transform.position + Vector3.up * 1.5f;
            dau = DauCho.Tao("DauChoLoNung", cho);
            CapNhatSocket();
        }

        TuNhanBinh();

        var kb = Keyboard.current;
        bool giuPhimLua = kb != null && kb[phimGiuLua].isPressed;
        if (kb != null && kb[phimCua].wasPressedThisFrame) DoiCua();
        if (kb != null && kb[phimDot].wasPressedThisFrame) DotLo();
        if (kb != null && kb[phimDuaBinh].wasPressedThisFrame) DuaBinhVaoLo();

        if (cuaLo != null)
        {
            Quaternion muon = CuaMo ? cuaDong * Quaternion.AngleAxis(gocMoCua, trucBanLe) : cuaDong;
            cuaLo.localRotation = Quaternion.Slerp(cuaLo.localRotation, muon, Time.deltaTime * 6f);
        }

        if (trangThai == TrangThai.DangNung)
        {
            float dt = Time.deltaTime;
            Nhiet += ((dangGiuLua || giuPhimLua) ? tocDoTang : -tocDoGiam) * dt;
            Nhiet += (Mathf.PerlinNoise(pha, Time.time * 0.7f) - 0.5f) * 2f * daoDong * dt;   // lửa lúc mạnh lúc yếu
            Nhiet = Mathf.Clamp(Nhiet, 25f, nhietMax);
            giayDaNung += dt;
            if (Nhiet >= vungXanhTu && Nhiet <= vungXanhDen) GiayTrongVung += dt;
            else if (Nhiet > vungXanhDen) giayQuaNong += dt;
            else if (Nhiet > 600f) giayQuaNguoi += dt;
            if (giayDaNung >= thoiGianNung) KetThuc();
        }
        else Nhiet = Mathf.MoveTowards(Nhiet, 25f, tocDoGiam * 0.5f * Time.deltaTime);

        if (kimNhiet != null)
            kimNhiet.localRotation = kimGoc * Quaternion.AngleAxis(Mathf.Lerp(gocKimMin, gocKimMax, Nhiet / nhietMax), trucKim);
        if (anhLua != null)
        {
            float t = Nhiet / nhietMax;
            anhLua.intensity = Mathf.Lerp(0f, 4f, t);
            anhLua.color = Color.Lerp(new Color(1f, 0.35f, 0.1f), new Color(1f, 0.9f, 0.7f), t);
        }
        CapNhatChu();
    }

    /// <summary>
    /// Bình đã được thả vào trong lò (gần chỗ đặt bình, không còn ai cầm) mà chỗ đặt bình chưa hút được
    /// (do va chạm, do bình đứng lệch...) thì lò tự nhận bình luôn, khỏi phải bấm phím 6.
    /// </summary>
    void TuNhanBinh()
    {
        if (trangThai != TrangThai.ChoBinh || !CuaMo || CoBinh || choDatBinh == null) return;
        if (binhLo == null)
        {
            var panel = FindAnyObjectByType<ClayFinishPanel>();
            if (panel == null || panel.clay == null) return;
            binhLo = panel.clay.GetComponent<XRGrabInteractable>();
            if (binhLo == null) return;
        }
        if (binhLo.isSelected) return;                                   // tay còn đang cầm thì chưa nhận
        Vector3 cach = binhLo.transform.position - choDatBinh.transform.position;
        if (new Vector2(cach.x, cach.z).magnitude > tamTuNhan || Mathf.Abs(cach.y) > 0.6f) return;
        binhLo.enabled = true;
        binhLo.transform.position = choDatBinh.transform.position;
        binhLo.interactionManager.SelectEnter((IXRSelectInteractor)choDatBinh, (IXRSelectInteractable)binhLo);
        Debug.Log("[Lò nung] Bình đã thả trong lò, lò tự nhận bình");
    }

    [Tooltip("Thả bình cách chỗ đặt bình trong lò trong khoảng này (mét) thì lò tự nhận bình")]
    public float tamTuNhan = 0.8f;
    XRGrabInteractable binhLo;

    bool CoBinh => choDatBinh != null && choDatBinh.hasSelection;

    public void DoiCua()
    {
        Debug.Log($"[Lò nung] Bấm mở/đóng cửa. Trạng thái: {trangThai}, cửa đang {(CuaMo ? "mở" : "đóng")}");
        if (trangThai == TrangThai.ChuaMo) { BaoTam("Tráng men xong mới nung được"); return; }
        if (trangThai == TrangThai.DangNung) { BaoTam("Đang nung, không mở cửa được!"); return; }
        CuaMo = !CuaMo;
        CapNhatSocket();
    }

    /// <summary>Thử nhanh / dự phòng khi quay video: đưa bình thẳng vào chỗ đặt bình trong lò.</summary>
    public void DuaBinhVaoLo()
    {
        if (trangThai == TrangThai.ChuaMo || trangThai == TrangThai.DangNung || choDatBinh == null) return;
        if (!CuaMo) { BaoTam(ThietBi.HienPhim ? "Mở cửa lò trước (phím 7)" : "Mở cửa lò trước"); return; }
        var panel = FindAnyObjectByType<ClayFinishPanel>();
        var binh = panel != null && panel.clay != null ? panel.clay.GetComponent<XRGrabInteractable>() : null;
        if (binh == null) { BaoTam("Không tìm thấy bình"); return; }
        var ql = binh.interactionManager;
        binh.enabled = true;                                            // bình đang bị khoá cầm (nằm trên giá) thì mở ra để đặt vào lò được
        if (binh.isSelected) ql.CancelInteractableSelection((IXRSelectInteractable)binh);   // nhấc khỏi bàn xoay / giá
        binh.transform.position = choDatBinh.transform.position;
        ql.SelectEnter((IXRSelectInteractor)choDatBinh, (IXRSelectInteractable)binh);
        Debug.Log("[Lò nung] Đã đưa bình vào lò");
    }

    public void DotLo()
    {
        if (trangThai == TrangThai.ChuaMo || trangThai == TrangThai.DangNung) return;
        if (!CoBinh) { BaoTam("Chưa có bình trong lò"); return; }
        if (CuaMo) { BaoTam("Đóng cửa lò trước đã"); return; }
        if (dau != null) Destroy(dau.gameObject);
        trangThai = TrangThai.DangNung;
        giayDaNung = GiayTrongVung = giayQuaNong = giayQuaNguoi = 0f;
        KetQua = "";
        CapNhatSocket();
        Debug.Log("[Lò nung] Bắt đầu nung");
    }

    void KetThuc()
    {
        trangThai = TrangThai.Xong;
        Dat = GiayTrongVung >= canTrongVung;
        if (Dat) KetQua = "ĐẠT: men chín, bóng đều";
        else if (giayQuaNong >= giayQuaNguoi) KetQua = "Quá lửa: bình bị nứt";
        else KetQua = "Non lửa: men chưa chín";

        // Đổi lớp men do bước tráng men tạo ra
        Material men = trangMen != null ? trangMen.Men : null;
        if (men != null)
        {
            Color c = men.HasProperty("_BaseColor") ? men.GetColor("_BaseColor") : Color.white;
            if (Dat) { men.SetFloat("_Smoothness", 0.92f); c = Color.Lerp(c, c * 1.05f, 0.5f); }
            else if (giayQuaNong >= giayQuaNguoi) { men.SetFloat("_Smoothness", 0.35f); c *= 0.55f; }
            else { men.SetFloat("_Smoothness", 0.08f); c = Color.Lerp(c, Color.white, 0.35f); }
            c.a = 1f;
            if (men.HasProperty("_BaseColor")) men.SetColor("_BaseColor", c);
        }
        CapNhatSocket();
        Debug.Log($"[Lò nung] {KetQua} ({GiayTrongVung:0.0}/{canTrongVung} giây trong vùng xanh)");
        khiXong.Invoke();
    }

    void CapNhatSocket()
    {
        if (choDatBinh != null)
            // Tắt socket là XRI tự nhả bình ra ngay, nên khi đã có bình trong lò thì giữ socket bật
            // (đóng cửa, đang nung vẫn giữ bình). Chưa có bình thì chỉ nhận bình khi cửa mở.
            choDatBinh.socketActive = trangThai != TrangThai.ChuaMo && (CuaMo || CoBinh || trangThai == TrangThai.DangNung);
    }

    void BaoTam(string s) { thongBao = s; hetThongBao = Time.time + 2.5f; }

    void CapNhatChu()
    {
        if (bang == null) return;
        string chinh;
        switch (trangThai)
        {
            case TrangThai.ChuaMo: chinh = ""; break;
            case TrangThai.ChoBinh:
                chinh = !CoBinh ? (CuaMo ? "Đặt bình vào lò" : "Đem bình tới, mở cửa lò")
                      : CuaMo ? "Đóng cửa lò lại" : "Giữ cần lửa để đốt lò";
                break;
            case TrangThai.DangNung:
                chinh = $"{Mathf.RoundToInt(Nhiet)}°C  (vùng xanh {vungXanhTu:0}–{vungXanhDen:0}°C)\n" +
                        $"Trong vùng xanh: {GiayTrongVung:0.0}/{canTrongVung:0} giây · còn {Mathf.Max(0f, thoiGianNung - giayDaNung):0} giây";
                break;
            default: chinh = KetQua + "\n<size=70%>Giữ cần lửa để nung lại</size>"; break;
        }
        if (Time.time < hetThongBao) chinh += "\n<color=#F0A030>" + thongBao + "</color>";
        bang.Viet(chinh);
    }

    // ---------- tiện ích ----------

    Transform TimCon(string ten)
    {
        foreach (Transform t in GetComponentsInChildren<Transform>(true)) if (t.name == ten) return t;
        return null;
    }

    static Transform TimTrongScene(string ten)
    {
        foreach (Transform t in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t.name == ten) return t;
        return null;
    }

    static Bounds Bao(Transform t)
    {
        var rs = t.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(t.position, Vector3.one * 0.2f);
        Bounds b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    /// <summary>Cho một bộ phận trỏ tia + Grip vào được: thêm va chạm và XR Simple Interactable nếu chưa có.</summary>
    static XRSimpleInteractable ChoTuongTac(Transform t)
    {
        if (t == null) return null;
        if (t.GetComponent<Collider>() == null)
        {
            var mf = t.GetComponent<MeshFilter>();
            if (mf != null) { var mc = t.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; mc.convex = true; }
            else t.gameObject.AddComponent<BoxCollider>();
        }
        var s = t.GetComponent<XRSimpleInteractable>();
        return s != null ? s : t.gameObject.AddComponent<XRSimpleInteractable>();
    }

    /// <summary>Tạo chỗ đặt bình bên trong lò: lùi từ cửa vào phía thân lò 30 cm, sát đáy cửa.</summary>
    XRSocketInteractor TaoChoDatBinh()
    {
        Bounds than = Bao(transform);
        Vector3 viTri;
        if (cuaLo != null)
        {
            Bounds cua = Bao(cuaLo);
            Vector3 vao = than.center - cua.center; vao.y = 0f;
            viTri = cua.center + vao.normalized * 0.3f;
            viTri.y = cua.min.y + 0.03f;
        }
        else viTri = than.center;

        var go = new GameObject("ChoDatBinh");
        go.transform.SetParent(transform, true);
        go.transform.position = viTri;
        var cau = go.AddComponent<SphereCollider>(); cau.isTrigger = true; cau.radius = 0.2f;
        var socket = go.AddComponent<XRSocketInteractor>();
        var diemGiu = new GameObject("DiemGiu").transform;
        diemGiu.SetParent(go.transform, false);
        socket.attachTransform = diemGiu;
        return socket;
    }
}
