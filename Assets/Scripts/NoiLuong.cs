using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Nối các bước thành một luồng và làm bảng tổng kết cuối.
/// Gắn lên một object trống (ví dụ tạo object "NoiLuong"). Không cần kéo gì: tự tìm các bước trong scene.
///
///  1. Lúc đầu khối đất vuốt (Clay) được cất đi, bàn xoay trống.
///  2. Bốc đất xong (BocDat của Quỳnh, cục đất nằm trên tấm bạt): bảng giải thích việc nhồi đất,
///     rồi cục đất trên bạt được thay bằng CHÍNH khối đất vuốt (cùng chỗ, cùng vật liệu, méo mó như đất thật).
///  3. Người chơi cầm cục đất đó mang lên bàn xoay. Đặt vào mâm là vuốt được.
///  4. Nung xong (LoNung): hiện PHIẾU HOÀN THÀNH.
/// Thử vuốt ngay không cần chơi lại các bước xử lý đất: tick "Thu Vuot Ngay".
/// </summary>
public class NoiLuong : MonoBehaviour
{
    [Tooltip("Thêm bước vẽ hoa tiết (vẽ dưới men) giữa phơi bình và tráng men")]
    public bool coBuocVeHoaTiet = true;
    [Tooltip("Cho mở / đóng cửa hông nhà (ra lò nung) và cổng chính")]
    public bool choMoCua = true;

    [Tooltip("Tick để khối đất nằm sẵn trên bàn xoay như cũ (thử nhanh phần vuốt gốm)")]
    public bool thuVuotNgay = false;
    [Tooltip("Danh hiệu cao nhất khi nung đạt và độ giống từ mức này trở lên")]
    public float mucNgheNhan = 85f;

    BocDat bocDat;
    ClayFinishPanel bangVuotGom;
    TrangMen trangMen;
    LoNung loNung;
    XRGrabInteractable camDat;
    DauCho dauBanXoay;
    BangChu chuBanXoay;
    BangNoi phieu;
    float batDau;
    bool choLenBan;

    void Start()
    {
        batDau = Time.time;
        if (FindAnyObjectByType<ChuDeDoc>() == null) gameObject.AddComponent<ChuDeDoc>();   // mọi chữ nổi to, đậm, dễ đọc
        if (coBuocVeHoaTiet && FindAnyObjectByType<VeHoaTiet>() == null) gameObject.AddComponent<VeHoaTiet>();   // bước vẽ hoa tiết trước tráng men
        if (choMoCua) CanhCua.GanTatCa();                                                                       // cửa hông ra lò nung + cổng chính
        bocDat = FindAnyObjectByType<BocDat>();
        bangVuotGom = FindAnyObjectByType<ClayFinishPanel>();
        trangMen = FindAnyObjectByType<TrangMen>();
        loNung = FindAnyObjectByType<LoNung>();
        if (bangVuotGom != null && bangVuotGom.clay != null) camDat = bangVuotGom.clay.GetComponent<XRGrabInteractable>();
        if (camDat != null) camDat.throwOnDetach = false;                     // thả tay thì rơi xuống, không bị ném văng đi xa

        if (loNung != null) loNung.khiXong.AddListener(TongKet);

        // Cục đất và khối đất vuốt: rơi đi đâu cũng nằm lại trên sàn, không lọt xuống dưới
        if (bocDat != null && bocDat.cucDat != null) ThemGiu(bocDat.cucDat.gameObject);
        if (bangVuotGom != null && bangVuotGom.clay != null) ThemGiu(bangVuotGom.clay.gameObject);

        // Có bước bốc đất thì cất khối đất vuốt đi, đợi người chơi bê đất tới
        if (!thuVuotNgay && bocDat != null && bangVuotGom != null && bangVuotGom.clay != null)
        {
            BocVoDat();
            theoBuocDat = true;
            bangVuotGom.clay.gameObject.SetActive(false);
            bocDat.khiXong.AddListener(ThayCucDat);
        }
    }

    // ---- Cục đất của bước bốc đất mang luôn hình méo của khối đất vuốt ----
    Renderer hinhCuc;      // hình gốc của cục đất (Quỳnh), chỉ ẩn đi chứ không tắt
    MeshRenderer voDat;
    bool theoBuocDat;      // đang chơi theo chuỗi bước đất (không phải thử vuốt ngay)    // lớp vỏ mang hình khối đất vuốt, gắn theo cục đất

    /// <summary>
    /// Từ lúc cục đất được lấy ra khỏi bể ủ, nó đã trông giống hệt khối đất sẽ vuốt:
    /// cùng hình méo, cùng vật liệu, cùng cỡ. Lên tới bàn xoay thì thay bằng chính khối đất đó.
    /// </summary>
    void BocVoDat()
    {
        Transform cuc = bocDat.cucDat;
        if (cuc == null) return;
        hinhCuc = cuc.GetComponent<Renderer>();
        var datLuoi = bangVuotGom.clay.GetComponent<MeshFilter>();
        if (hinhCuc == null || datLuoi == null || datLuoi.sharedMesh == null) return;

        var go = new GameObject("VoDat");
        go.transform.SetParent(cuc, false);
        // đáy khối đất đặt ở đáy cục đất cũ, đứng thẳng
        Vector3 day = new Vector3(hinhCuc.bounds.center.x, hinhCuc.bounds.min.y, hinhCuc.bounds.center.z);
        go.transform.position = day;
        go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        Vector3 co = cuc.lossyScale;                                          // giữ đúng cỡ thật của khối đất vuốt,
        go.transform.localScale = new Vector3(1f / co.x, 1f / co.y, 1f / co.z); // nhưng vẫn co lại khi cục đất co lại lúc cầm
        go.AddComponent<MeshFilter>().sharedMesh = datLuoi.sharedMesh;      // dùng chung lưới: cùng hình méo
        voDat = go.AddComponent<MeshRenderer>();
        voDat.sharedMaterial = hinhCuc.sharedMaterial;                       // cùng vật liệu đất của bước ủ
        voDat.enabled = hinhCuc.enabled;
        hinhCuc.forceRenderingOff = true;                                     // giấu hình cũ, script của Quỳnh vẫn bật/tắt như thường
    }

    void LateUpdate()
    {
        if (voDat != null && hinhCuc != null) voDat.enabled = hinhCuc.enabled && hinhCuc.gameObject.activeInHierarchy;
    }

    /// <summary>Cục đất trên bạt -> khối đất vuốt (cùng chỗ, cùng vật liệu).</summary>
    void ThayCucDat()
    {
        if (bocDat.Bang != null)
            bocDat.Bang.Viet(bocDat.DatLenBanXoay
                ? "Đất đã nhồi kỹ: nhào đi nhào lại cho mịn\nvà đuổi hết bọt khí, rồi mới lên bàn xoay."
                : "Đất được nhồi kỹ: nhào đi nhào lại cho mịn\nvà đuổi hết bọt khí. Mang đất lên bàn xoay!");

        GameObject dat = bangVuotGom.clay.gameObject;
        Transform cuc = bocDat.cucDat;
        Vector3 cho = cuc != null ? cuc.position : bocDat.transform.position;
        Quaternion huong = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        if (voDat != null) { cho = voDat.transform.position; huong = voDat.transform.rotation; }   // đúng chỗ, đúng hướng lớp vỏ
        Material vatLieu = null;
        if (cuc != null)
        {
            var hinh = cuc.GetComponent<Renderer>();
            if (hinh != null)
            {
                vatLieu = hinh.sharedMaterial;
                if (voDat == null) cho = new Vector3(hinh.bounds.center.x, hinh.bounds.min.y + 0.005f, hinh.bounds.center.z);
            }
            cuc.gameObject.SetActive(false);                                   // cất cục đất của bước bốc đất
        }

        dat.transform.SetPositionAndRotation(cho, huong);
        if (vatLieu != null) dat.GetComponent<Renderer>().sharedMaterial = vatLieu;   // giữ đúng màu đất người chơi vừa bê
        // cục đất bị bẹp vì làm rơi lúc bê: khối đất vuốt cũng bẹp đúng như vậy
        var giuCuc = cuc != null ? cuc.GetComponent<GiuKhongMat>() : null;
        if (giuCuc != null && giuCuc.HeSoBep < 0.995f) bangVuotGom.clay.LamBep(giuCuc.HeSoBep);
        dat.SetActive(true);
        var than = dat.GetComponent<Rigidbody>();
        if (than != null) { than.linearVelocity = Vector3.zero; than.angularVelocity = Vector3.zero; }

        // Người chơi đặt thẳng lên bàn xoay: gắn luôn đất vào mâm
        if (bocDat.DatLenBanXoay && GanVaoMam())
            return;                                   // bảng điểm cạnh khối đất sẽ hướng dẫn bật bàn và vuốt

        // Chỉ đường sang bàn xoay
        Vector3 mam = bangVuotGom.wheel != null ? bangVuotGom.wheel.transform.position : dat.transform.position;
        chuBanXoay = BangChu.Tao("ChuBanXoay", mam + Vector3.up * 1.2f);
        chuBanXoay.Viet("Đặt đất vào giữa bàn xoay");
        dauBanXoay = DauCho.Tao("DauChoBanXoay", mam + Vector3.up * 0.8f);
        choLenBan = true;
    }

    void Update()
    {
        // Vòng mẫu màu chỉ hiện khi đất đã nằm trên bàn xoay
        if (theoBuocDat && bangVuotGom != null && bangVuotGom.guide != null)
            bangVuotGom.guide.hienVong = camDat != null && DangTrenBanXoay();

        // Đất đã nằm trên mâm (bàn xoay giữ bằng socket) thì đổi hướng dẫn
        if (choLenBan && camDat != null && DangTrenBanXoay())
        {
            choLenBan = false;
            if (dauBanXoay != null) Destroy(dauBanXoay.gameObject);
            if (chuBanXoay != null) { Destroy(chuBanXoay.gameObject); chuBanXoay = null; }   // từ đây bảng điểm cạnh khối đất hướng dẫn tiếp
            if (bocDat != null && bocDat.Bang != null) bocDat.Bang.Viet("");                // cất chữ "Đất được nhồi kỹ..." trên tấm bạt
        }
        // Đã bắt đầu vuốt thì cất chữ
        if (!choLenBan && chuBanXoay != null && bangVuotGom.clay != null && bangVuotGom.clay.Meo <= 0f)
        {
            Destroy(chuBanXoay.gameObject);
            chuBanXoay = null;
        }
    }

    /// <summary>Gắn khối đất vào socket của bàn xoay (socket gần tâm mâm nhất).</summary>
    bool GanVaoMam()
    {
        if (camDat == null || bangVuotGom.wheel == null) return false;
        var wheel = bangVuotGom.wheel;
        Transform mam = wheel.clayAnchor != null ? wheel.clayAnchor : wheel.platter;
        if (mam == null) return false;
        XRSocketInteractor gan = null;
        float tot = 0.3f;
        foreach (var s in FindObjectsByType<XRSocketInteractor>(FindObjectsSortMode.None))
        {
            float d = Vector3.Distance(s.transform.position, mam.position);
            if (d < tot) { tot = d; gan = s; }
        }
        if (gan == null) return false;
        Transform cho = gan.attachTransform != null ? gan.attachTransform : gan.transform;
        camDat.transform.position = cho.position;
        camDat.interactionManager.SelectEnter((IXRSelectInteractor)gan, (IXRSelectInteractable)camDat);
        return true;
    }

    static void ThemGiu(GameObject vat)
    {
        if (vat.GetComponent<GiuKhongMat>() == null) vat.AddComponent<GiuKhongMat>();
    }

    bool DangTrenBanXoay()
    {
        foreach (var ai in camDat.interactorsSelecting)
            if (ai is XRSocketInteractor) return true;
        return false;
    }

    void TongKet()
    {
        float doGiong = bangVuotGom != null && bangVuotGom.guide != null ? bangVuotGom.guide.Percent : 0f;
        string tenPhieu = bangVuotGom != null && bangVuotGom.guide != null ? bangVuotGom.guide.OrderName : "?";
        string nguon = bangVuotGom != null && bangVuotGom.guide != null ? bangVuotGom.guide.OrderSource : "";
        string men = trangMen != null && !string.IsNullOrEmpty(trangMen.TenMenDaChon) ? trangMen.TenMenDaChon : "chưa rõ";
        int phut = Mathf.FloorToInt((Time.time - batDau) / 60f), giay = Mathf.FloorToInt((Time.time - batDau) % 60f);

        string danhHieu = !loNung.Dat ? "THỢ HỌC VIỆC"
                        : doGiong >= mucNgheNhan ? "NGHỆ NHÂN"
                        : "THỢ LÀNH NGHỀ";

        string noiDung =
            "<b>PHIẾU HOÀN THÀNH</b>\n" +
            $"Phiếu: {tenPhieu}\n<size=60%>{nguon}</size>\n" +
            $"Dáng bình: {Mathf.RoundToInt(doGiong)}% giống mẫu\n" +
            $"Men: {men}\n" +
            $"Nung: {loNung.KetQua} ({loNung.GiayTrongVung:0}/{loNung.canTrongVung:0} giây)\n" +
            $"Thời gian: {phut} phút {giay} giây\n" +
            $"<color=#F0C040><b>{danhHieu}</b></color>";

        // phiếu tổng kết: bảng nổi có nền tối, chữ vẽ đè lên mọi thứ (không bị tường lò che, không chồng chữ),
        // luôn ở trước mặt người chơi
        if (phieu != null) Destroy(phieu.gameObject);
        phieu = BangNoi.Tao(loNung.transform, "PhieuHoanThanh");
        phieu.anKhiXa = 1000f;                                          // đi đâu cũng thấy
        phieu.cachMat = 0.8f;
        phieu.caoHonDo = 6f;
        phieu.chu.fontSize = 0.17f;
        phieu.chu.rectTransform.sizeDelta = new Vector2(0.7f, 0.55f);
        phieu.Viet(noiDung);
        Debug.Log("[Tổng kết] " + noiDung.Replace("\n", " | "));
    }
}
