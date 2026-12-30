using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Cánh cửa mở / đóng được: cửa hông nhà xưởng (SM_CanhCua, lối ra lò nung ngoài sân sau)
/// và hai cánh cổng chính (SM_CanhCong_Trai, SM_CanhCong_Phai).
///
/// Cách mở: chỉ tia vào cánh cửa rồi bấm nút cầm; hoặc đứng gần (trong 3 m) bấm phím O khi thử trên máy tính.
/// Cửa luôn mở ra phía xa người chơi. Cổng hai cánh thì mở cả hai cánh cùng lúc.
/// Không cần gắn tay: NoiLuong tự tìm các cánh cửa theo tên và gắn script này.
/// </summary>
public class CanhCua : MonoBehaviour
{
    [Tooltip("Mở bao nhiêu độ")]
    public float gocMo = 95f;
    [Tooltip("Mở / đóng mất bao nhiêu giây")]
    public float giayMo = 0.9f;
    [Tooltip("Cửa một cánh: đổi bản lề sang mép bên kia nếu cửa xoay sai mép")]
    public bool doiBanLe;
    [Tooltip("Phím mở / đóng cửa gần nhất (thử trên máy tính)")]
    public Key phimMo = Key.O;

    public bool DangMo { get; private set; }

    public static readonly string[] TenCanh = { "SM_CanhCua", "SM_CanhCong_Trai", "SM_CanhCong_Phai" };
    static readonly System.Collections.Generic.List<CanhCua> tatCa = new System.Collections.Generic.List<CanhCua>();
    static int khungDaXuLyPhim = -1;

    Vector3 viTriDong, banLe, mepTuDo;
    Quaternion gocDong;
    float goc, gocDich;
    CanhCua canhDoi;            // cánh còn lại của cổng hai cánh

    /// <summary>Tìm mọi cánh cửa trong scene theo tên và gắn script này.</summary>
    public static void GanTatCa()
    {
        foreach (var t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            if (System.Array.IndexOf(TenCanh, t.name) >= 0 && t.GetComponent<CanhCua>() == null)
                t.gameObject.AddComponent<CanhCua>();
    }

    void OnEnable() { if (!tatCa.Contains(this)) tatCa.Add(this); }
    void OnDisable() { tatCa.Remove(this); }

    void Start()
    {
        viTriDong = transform.position;
        gocDong = transform.rotation;
        var ve = GetComponent<Renderer>();
        if (ve == null) { enabled = false; return; }
        Bounds b = ve.bounds;

        // cánh cổng còn lại (cùng cha, tên Trai / Phai)
        if (transform.parent != null)
            foreach (Transform anh in transform.parent)
                if (anh != transform && System.Array.IndexOf(TenCanh, anh.name) >= 1 && System.Array.IndexOf(TenCanh, transform.name) >= 1)
                {
                    canhDoi = anh.GetComponent<CanhCua>();
                    if (canhDoi == null) canhDoi = anh.gameObject.AddComponent<CanhCua>();
                }

        // cánh cửa mỏng theo một chiều ngang, rộng theo chiều kia: bản lề nằm ở một mép đứng của chiều rộng
        bool rongTheoX = b.size.x >= b.size.z;
        Vector3 mepNho = rongTheoX ? new Vector3(b.min.x, b.center.y, b.center.z) : new Vector3(b.center.x, b.center.y, b.min.z);
        Vector3 mepLon = rongTheoX ? new Vector3(b.max.x, b.center.y, b.center.z) : new Vector3(b.center.x, b.center.y, b.max.z);
        bool banLeMepNho;
        if (canhDoi != null)
        {
            // cổng hai cánh: bản lề ở mép xa giữa cổng
            var veDoi = canhDoi.GetComponent<Renderer>();
            Vector3 giuaCong = veDoi != null ? (b.center + veDoi.bounds.center) * 0.5f : b.center;
            banLeMepNho = (mepNho - giuaCong).sqrMagnitude > (mepLon - giuaCong).sqrMagnitude;
        }
        else banLeMepNho = !doiBanLe;
        banLe = banLeMepNho ? mepNho : mepLon;
        mepTuDo = banLeMepNho ? mepLon : mepNho;

        // chỉ tia + bấm nút cầm để mở / đóng
        if (GetComponent<Collider>() == null) gameObject.AddComponent<MeshCollider>();
        var bam = gameObject.AddComponent<XRSimpleInteractable>();
        bam.selectEntered.AddListener(_ => DaoCua());
    }

    /// <summary>Mở nếu đang đóng, đóng nếu đang mở (cổng thì cả hai cánh).</summary>
    public void DaoCua()
    {
        DatTrangThai(!DangMo);
        if (canhDoi != null) canhDoi.DatTrangThai(DangMo);
    }

    void DatTrangThai(bool mo)
    {
        DangMo = mo;
        if (!mo) { gocDich = 0f; return; }
        // mở ra phía xa người chơi: thử hai chiều, chọn chiều đưa mép tự do ra xa người hơn
        Vector3 nguoi = Camera.main != null ? Camera.main.transform.position : transform.position;
        Vector3 cong = banLe + Quaternion.AngleAxis(gocMo, Vector3.up) * (mepTuDo - banLe);
        Vector3 tru = banLe + Quaternion.AngleAxis(-gocMo, Vector3.up) * (mepTuDo - banLe);
        gocDich = (cong - nguoi).sqrMagnitude > (tru - nguoi).sqrMagnitude ? gocMo : -gocMo;
    }

    void Update()
    {
        // phím O: mở / đóng cánh cửa gần nhất (mỗi khung hình chỉ một cánh xử lý)
        var kb = Keyboard.current;
        if (kb != null && kb[phimMo].wasPressedThisFrame && khungDaXuLyPhim != Time.frameCount && Camera.main != null)
        {
            khungDaXuLyPhim = Time.frameCount;
            CanhCua gan = null; float xa = 3f;
            foreach (var c in tatCa)
            {
                float d = Vector3.Distance(c.viTriDong, Camera.main.transform.position);
                if (d < xa) { xa = d; gan = c; }
            }
            if (gan != null) gan.DaoCua();
        }

        if (Mathf.Approximately(goc, gocDich)) return;
        goc = Mathf.MoveTowards(goc, gocDich, gocMo / Mathf.Max(0.05f, giayMo) * Time.deltaTime);
        transform.SetPositionAndRotation(viTriDong, gocDong);
        transform.RotateAround(banLe, Vector3.up, goc);               // xoay quanh bản lề
    }
}
