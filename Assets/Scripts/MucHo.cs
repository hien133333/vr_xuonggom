using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Attachment;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Bước lọc nguyên liệu: cầm gáo múc hồ đất ở bể đánh, đổ qua sàng sang bể lắng. Gắn lên SM_GaoMucHo.
/// Hạ gáo xuống gần mặt nước -> gáo đầy hồ đất. Đưa gáo lên trên sàng -> hồ chảy qua sàng xuống bể lắng,
/// sỏi to bị giữ lại trên sàng. Khuấy xong mới múc được, đủ số gáo thì báo đủ và chuyển sang bước vớt rễ, lá.
/// </summary>
[RequireComponent(typeof(XRGrabInteractable))]
public class MucHo : MonoBehaviour
{
    [Header("Các món liên quan")]
    [Tooltip("Mặt nước bể đánh, chỗ múc: SM_Mat_BeDanh")]
    public Transform matBeDanh;
    [Tooltip("Cái sàng, chỗ đổ: SM_SangTre")]
    public Transform sang;
    [Tooltip("Mặt nước bể lắng, nằm dưới sàng: SM_Mat_BeLang")]
    public Transform matBeLang;
    [Tooltip("Sỏi, rễ, lá: ẩn lúc đầu. Mỗi lần đổ có vài viên sỏi đọng lại trên sàng")]
    public Transform[] tapChat;

    [Header("Luật chơi")]
    [Tooltip("Đổ đủ bao nhiêu gáo thì xong")]
    public int soGaoCan = 3;
    [Tooltip("Gáo cách mặt nước bao nhiêu mét thì múc được. Càng lớn càng dễ")]
    public float tamMuc = 0.25f;
    [Tooltip("Gáo lệch khỏi tâm sàng bao nhiêu mét (tính ngang) vẫn đổ được. Càng lớn càng dễ")]
    public float tamDo = 0.3f;
    [Tooltip("Ghi khoảng cách gáo - sàng ra Console mỗi nửa giây khi đang cầm gáo")]
    public bool baoLoi = true;
    [Tooltip("Thử trên máy tính: gáo đầy hồ thì bấm phím này để đổ luôn")]
    public Key phimDo = Key.Digit5;
    [Range(0f, 20f), Tooltip("Gáo đi theo tay êm cỡ nào: số nhỏ thì êm nhưng trễ hơn, 0 = dính cứng vào tay")]
    public float doEm = 12f;
    [Tooltip("Việc sẽ làm khi đổ đủ, ví dụ mở bước nhặt tạp chất")]
    public UnityEvent khiXong;

    public int SoGaoDaDo { get; private set; }
    float lanBaoSau;
    public bool DangCoHo { get; private set; }
    public bool DaXong { get; private set; }            // đã đổ đủ số gáo
    public BangChu Bang { get; private set; }           // dòng chữ phía sau bể lắng, bước sau dùng tiếp

    XRGrabInteractable cam;
    IXRSelectInteractor tay;
    CharacterController nguoiChoi;
    Vector3 viTriGoc;
    Quaternion gocXoayGoc;
    Coroutine dangVe;
    float lucCam;                           // cầm gáo lúc mấy giây
    bool dangLam;                           // đang múc hoặc đang đổ dở
    bool daMo;                              // đã tới lượt bước này chưa
    KhuayDat khuay;                         // bước trước: phải khuấy xong mới múc
    Transform[] soi;
    Material nuocLang;
    Color mauLangLucDau;
    Transform hoTrongGao;                   // mặt hồ đất trong gáo
    Vector3 coHoDay;                        // cỡ của mặt hồ khi gáo đầy
    Transform dongTren, dongDuoi;           // dòng chảy từ gáo xuống sàng, từ sàng xuống bể lắng

    // Chạy một lần lúc gắn script vào gáo: tự chỉnh các ô và tự tìm các món theo tên.
    void Reset()
    {
        var than = GetComponent<Rigidbody>();
        than.isKinematic = true;
        than.useGravity = false;

        var grab = GetComponent<XRGrabInteractable>();
        grab.useDynamicAttach = true;       // nắm chỗ nào thì cầm đúng chỗ đó
        grab.throwOnDetach = false;
        grab.farAttachMode = InteractableFarAttachMode.Near;    // chỉ từ xa thì gáo bay về tay

        var vo = GetComponent<MeshCollider>();                  // gáo chưa có vỏ va chạm thì tay không cầm được
        if (vo == null) vo = gameObject.AddComponent<MeshCollider>();
        vo.convex = true;

        matBeDanh = Tim("SM_Mat_BeDanh");
        sang = Tim("SM_SangTre");
        matBeLang = Tim("SM_Mat_BeLang");

        var tim = new List<Transform>();
        foreach (Transform mon in transform.parent)
            if (mon.name.StartsWith("SM_TapChat_")) tim.Add(mon);
        tapChat = tim.ToArray();
    }

    static Transform Tim(string ten)
    {
        GameObject vat = GameObject.Find(ten);
        return vat != null ? vat.transform : null;
    }

    void Awake()
    {
        cam = GetComponent<XRGrabInteractable>();
        viTriGoc = transform.position;
        gocXoayGoc = transform.rotation;
        cam.smoothPosition = cam.smoothRotation = doEm > 0f;            // lọc bớt rung tay, rung chuột
        cam.smoothPositionAmount = cam.smoothRotationAmount = doEm;
        cam.tightenPosition = cam.tightenRotation = 0.1f;
        foreach (Transform mon in tapChat) if (mon != null) mon.gameObject.SetActive(false);
        soi = tapChat.Where(mon => mon != null && mon.name.Contains("Soi")).ToArray();
        khuay = FindAnyObjectByType<KhuayDat>();
        nuocLang = matBeLang.GetComponent<Renderer>().material;         // bản riêng, không làm đổi màu tệp vật liệu gốc
        mauLangLucDau = nuocLang.color;
        Bang = BangChu.Tao("ChuBeLang", matBeLang.GetComponent<Renderer>().bounds.center + new Vector3(0f, 0.56f, -0.35f));
    }

    void Start()
    {
        // Không có model hồ đất, nên tạo bằng khối có sẵn của Unity, dùng luôn màu nước bể đánh.
        hoTrongGao = TaoKhoi(PrimitiveType.Sphere, "HoTrongGao");       // quả cầu ép dẹt, vồng lên miệng gáo
        hoTrongGao.localScale = new Vector3(0.16f, 0.05f, 0.16f);
        hoTrongGao.rotation = Quaternion.FromToRotation(Vector3.up, transform.forward);
        hoTrongGao.SetParent(transform, true);
        coHoDay = hoTrongGao.localScale;
        dongTren = TaoKhoi(PrimitiveType.Cylinder, "DongChayTren");
        dongDuoi = TaoKhoi(PrimitiveType.Cylinder, "DongChayDuoi");
    }

    Transform TaoKhoi(PrimitiveType kieu, string ten)
    {
        GameObject khoi = GameObject.CreatePrimitive(kieu);
        khoi.name = ten;
        Collider vo = khoi.GetComponent<Collider>();
        vo.enabled = false;                 // chỉ để nhìn, không va chạm
        Destroy(vo);
        if (matBeDanh != null) khoi.GetComponent<Renderer>().sharedMaterial = matBeDanh.GetComponent<Renderer>().sharedMaterial;
        khoi.SetActive(false);
        return khoi.transform;
    }

    void OnEnable()
    {
        cam.selectEntered.AddListener(KhiCam);
        cam.selectExited.AddListener(KhiTha);
    }

    void OnDisable()
    {
        cam.selectEntered.RemoveListener(KhiCam);
        cam.selectExited.RemoveListener(KhiTha);
    }

    void KhiCam(SelectEnterEventArgs args)
    {
        tay = args.interactorObject;
        lucCam = Time.time;
        if (dangVe != null) StopCoroutine(dangVe);
        nguoiChoi = tay.transform.GetComponentInParent<CharacterController>();
        ChoXuyenNguoi(true);                // đang cầm gáo thì không bị gáo, xẻng cản bước chân
        Debug.Log("Đã cầm gáo");
        if (!daMo) khuay.Nhac("Khuấy cho đất tan rồi mới múc");
    }

    void KhiTha(SelectExitEventArgs args)
    {
        tay = null;
        DangCoHo = false;
        DatMucHo(0f);
        if (isActiveAndEnabled) dangVe = StartCoroutine(VeChoCu());
    }

    void Update()
    {
        if (!daMo && (khuay == null || khuay.DaXong))
        {
            daMo = true;
            Bang.Viet("Múc hồ đổ qua sàng: 0/" + soGaoCan + " gáo");
        }
        if (!daMo || DaXong) return;        // chưa tới lượt, hoặc đã múc đủ
        if (tay == null || dangLam || matBeDanh == null || sang == null || matBeLang == null) return;

        Vector3 gao = DiemGao();
        if (baoLoi && Time.time > lanBaoSau)
        {
            lanBaoSau = Time.time + 0.5f;
            Bounds o = sang.GetComponent<Renderer>().bounds;
            float ngang = Vector2.Distance(new Vector2(gao.x, gao.z), new Vector2(o.center.x, o.center.z));
            Debug.Log($"[Gáo] {(DangCoHo ? "ĐẦY hồ" : "rỗng")} | cách tâm sàng (ngang) {ngang:0.00} m, cần ≤ {o.extents.x + tamDo * 2f:0.00} | " +
                      $"gáo cao {gao.y:0.00} m, sàng từ {o.min.y:0.00} tới {o.max.y + 0.9f:0.00} m");
        }
        if (!DangCoHo && Time.time - lucCam > 0.6f && GanMatNuoc(gao)) StartCoroutine(Muc());   // chờ gáo bay về tay xong
        else if (DangCoHo && (TrenSang(gao) || (Keyboard.current != null && Keyboard.current[phimDo].wasPressedThisFrame))) StartCoroutine(Do());
    }

    /// <summary>Điểm giữa lòng gáo, tính theo mét trong scene.</summary>
    public Vector3 DiemGao()
    {
        return transform.position + transform.forward * 0.055f;         // gốc của model nằm ở đáy gáo
    }

    bool GanMatNuoc(Vector3 gao)
    {
        Bounds nuoc = matBeDanh.GetComponent<Renderer>().bounds;
        nuoc.Expand(new Vector3(0.3f, 0f, 0.3f));                       // lệch ra mép bể một chút vẫn tính
        return TrongO(gao, nuoc) && gao.y < nuoc.max.y + tamMuc;
    }

    bool TrenSang(Vector3 gao)
    {
        Bounds o = sang.GetComponent<Renderer>().bounds;
        o.Expand(new Vector3(tamDo * 2f, 0f, tamDo * 2f));               // lệch khỏi sàng một chút vẫn tính
        return TrongO(gao, o) && gao.y > o.min.y - 0.05f && gao.y < o.max.y + 0.9f;
    }

    static bool TrongO(Vector3 p, Bounds o)
    {
        return p.x > o.min.x && p.x < o.max.x && p.z > o.min.z && p.z < o.max.z;
    }

    /// <summary>Hồ trong gáo đầy tới đâu: 0 = gáo rỗng, 1 = đầy tới miệng.</summary>
    void DatMucHo(float day)
    {
        hoTrongGao.gameObject.SetActive(day > 0.01f);
        hoTrongGao.position = transform.position + transform.forward * Mathf.Lerp(0.02f, 0.07f, day);
        hoTrongGao.localScale = coHoDay * Mathf.Lerp(0.5f, 1f, day);    // đáy gáo hẹp hơn miệng gáo
    }

    IEnumerator Muc()
    {
        dangLam = true;
        Rung(0.25f, 0.5f);
        for (float t = 0f; t < 0.5f && tay != null; t += Time.deltaTime)
        {
            DatMucHo(Mathf.SmoothStep(0f, 1f, t / 0.5f));               // hồ dâng dần lên miệng gáo
            matBeDanh.position += Vector3.down * (0.01f * Time.deltaTime / 0.5f);     // nước bể đánh vơi dần 1 cm
            yield return null;
        }
        dangLam = false;
        DangCoHo = tay != null;             // thả gáo lúc đang múc thì coi như chưa múc
        DatMucHo(DangCoHo ? 1f : 0f);
        if (DangCoHo) Debug.Log("Đã múc hồ đất, giờ nhấc lên và đưa sang sàng");
    }

    IEnumerator Do()
    {
        dangLam = true;
        DangCoHo = false;
        SoGaoDaDo++;
        int lan = SoGaoDaDo;
        Rung(0.3f, 0.9f);
        Debug.Log("Đã lọc " + lan + "/" + soGaoCan + " gáo");
        Bang.Viet("Múc hồ đổ qua sàng: " + lan + "/" + soGaoCan + " gáo");
        Color mauHo = matBeDanh.GetComponent<Renderer>().material.color;
        Color mauTruoc = nuocLang.color, mauSau = Color.Lerp(mauLangLucDau, mauHo, (float)lan / soGaoCan);

        Bounds o = sang.GetComponent<Renderer>().bounds;
        Vector3 mieng = o.center, roi = o.center;       // chỗ hồ rời miệng gáo, chỗ hồ rơi xuống sàng
        bool daRoi = false;
        for (float t = 0f; t < 1.3f; t += Time.deltaTime)
        {
            bool conTrenSang = false;
            if (tay != null)
            {
                DatMucHo(1f - Mathf.SmoothStep(0f, 1f, t / 0.9f));      // hồ trong gáo vơi dần
                Vector3 gao = DiemGao();
                conTrenSang = Vector2.Distance(new Vector2(gao.x, gao.z), new Vector2(o.center.x, o.center.z)) < 0.45f;
                if (conTrenSang)
                {
                    roi = Vector3.Lerp(o.center, new Vector3(gao.x, o.center.y, gao.z), 0.5f);
                    Vector3 huong = roi - gao; huong.y = 0f;
                    mieng = gao + Vector3.up * 0.02f + huong.normalized * 0.085f;       // tràn qua miệng gáo, về phía giữa sàng
                }
            }

            // Đầu dòng chảy rơi xuống trước, hết hồ thì đuôi dòng chảy rơi theo.
            Chay(dongTren, mieng, roi, Roi(t, 0f), Roi(t, 0.9f), 0.025f, conTrenSang);
            Chay(dongDuoi, roi, new Vector3(roi.x, matBeLang.position.y, roi.z), Roi(t, 0.18f), Roi(t, 1.08f), 0.06f, true);

            matBeLang.position += Vector3.up * (0.01f * Time.deltaTime / 1.3f);         // bể lắng dâng dần khoảng 1 cm
            nuocLang.color = Color.Lerp(mauTruoc, mauSau, t / 1.3f);                    // và ngả dần sang màu hồ đất
            if (!daRoi && t > 0.25f)
            {
                daRoi = true;               // sàng giữ lại sỏi: mỗi lần đổ rơi xuống thêm vài viên
                for (int i = 0; i < soi.Length; i++)
                    if (!soi[i].gameObject.activeSelf && i * soGaoCan < lan * soi.Length)
                        StartCoroutine(RoiXuongSang(soi[i], roi, Random.Range(0f, 0.5f)));
            }
            yield return null;
        }
        dongTren.gameObject.SetActive(false);
        dongDuoi.gameObject.SetActive(false);
        dangLam = false;

        if (lan == soGaoCan) BaoDu();
    }

    void BaoDu()
    {
        DaXong = true;
        Bang.Viet("Đủ " + soGaoCan + " gáo rồi!");
        Rung(0.6f, 0.4f);                   // rung dài hơn để người chơi biết là đủ
        Debug.Log("Xong bước lọc, đủ " + soGaoCan + " gáo");
        khiXong.Invoke();
    }

    /// <summary>Để thử nhanh lúc đang Play: bấm chuột phải vào tên script, chọn dòng này.</summary>
    [ContextMenu("Thử nhanh: coi như đã múc đủ")]
    void BoQua()
    {
        daMo = true;
        SoGaoDaDo = soGaoCan;
        foreach (Transform mon in soi) mon.gameObject.SetActive(true);
        nuocLang.color = matBeDanh.GetComponent<Renderer>().material.color;
        BaoDu();
    }

    /// <summary>Rơi mất 0,18 giây, bắt đầu từ giây thứ luc: 0 = chưa rơi, 1 = tới nơi.</summary>
    static float Roi(float t, float luc)
    {
        float k = Mathf.Clamp01((t - luc) / 0.18f);
        return k * k;                       // càng rơi càng nhanh
    }

    static void Chay(Transform dong, Vector3 tu, Vector3 den, float dau, float duoi, float rong, bool hien)
    {
        hien = hien && dau - duoi > 0.01f;
        dong.gameObject.SetActive(hien);
        if (hien) KeoDong(dong, Vector3.Lerp(tu, den, duoi), Vector3.Lerp(tu, den, dau), rong);
    }

    IEnumerator RoiXuongSang(Transform mon, Vector3 roi, float cho)
    {
        yield return new WaitForSeconds(cho);
        Vector3 choNam = mon.position;
        Vector3 tu = new Vector3(roi.x, choNam.y + 0.15f, roi.z);
        mon.position = tu;
        mon.gameObject.SetActive(true);
        for (float t = 0f; t < 0.2f; t += Time.deltaTime)
        {
            Vector3 p = Vector3.Lerp(tu, choNam, t / 0.2f);
            p.y = Mathf.Lerp(tu.y, choNam.y, (t / 0.2f) * (t / 0.2f));
            mon.position = p;
            yield return null;
        }
        mon.position = choNam;
    }

    static void KeoDong(Transform dong, Vector3 tu, Vector3 den, float rong)
    {
        Vector3 huong = tu - den;
        dong.position = (tu + den) * 0.5f;
        dong.rotation = Quaternion.FromToRotation(Vector3.up, huong);
        dong.localScale = new Vector3(rong, huong.magnitude * 0.5f, rong);
    }

    IEnumerator VeChoCu()
    {
        Vector3 tuViTri = transform.position;
        Quaternion tuGoc = transform.rotation;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.4f)
        {
            transform.SetPositionAndRotation(Vector3.Lerp(tuViTri, viTriGoc, t), Quaternion.Slerp(tuGoc, gocXoayGoc, t));
            yield return null;
        }
        transform.SetPositionAndRotation(viTriGoc, gocXoayGoc);
        ChoXuyenNguoi(false);
        dangVe = null;
    }

    void ChoXuyenNguoi(bool xuyen)
    {
        if (nguoiChoi == null) return;
        foreach (var mon in FindObjectsByType<XRGrabInteractable>(FindObjectsSortMode.None))
            foreach (Collider vo in mon.GetComponentsInChildren<Collider>())
                Physics.IgnoreCollision(vo, nguoiChoi, xuyen);
    }

    void Rung(float manh, float giay)
    {
        if (tay is XRBaseInputInteractor tayCam) tayCam.SendHapticImpulse(manh, giay);
    }
}
