using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit.Attachment;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Lắng và phơi đất. Vớt sạch rễ, lá rồi thì đất lắng xuống đáy, nước trong được bơm về bể đánh.
/// Cầm xẻng xúc đất lắng ở bể lắng đổ sang bể phơi, đủ số xẻng thì phơi nắng tới khi đất khô nứt mặt.
/// Gắn thêm lên SM_Xeng, nằm chung với script Xuc Dat.
/// </summary>
[RequireComponent(typeof(XucDat))]
public class PhoiDat : MonoBehaviour
{
    [Header("Các món liên quan")]
    [Tooltip("Cái rổ có script Vot Tap Chat, để biết đã vớt sạch chưa: SM_RoTapChat")]
    public VotTapChat votTapChat;
    [Tooltip("Mặt nước bể đánh, chỗ nước trong được bơm về: SM_Mat_BeDanh")]
    public Transform matBeDanh;
    [Tooltip("Mặt nước bể lắng, chỗ xúc đất: SM_Mat_BeLang")]
    public Transform matBeLang;
    [Tooltip("Mặt đất ướt trong bể phơi, chỗ đổ đất: SM_Mat_BePhoi")]
    public Transform matBePhoi;
    [Tooltip("Mặt đất khô nứt, hiện ra khi phơi xong: SM_Mat_BePhoi_Nut")]
    public Transform matNut;

    [Header("Luật chơi")]
    [Tooltip("Xúc đủ bao nhiêu xẻng sang bể phơi thì đem phơi")]
    public int soXengCan = 3;
    [Tooltip("Lưỡi xẻng còn cách mặt đất trong bể lắng bao nhiêu mét thì xúc được. Càng lớn càng dễ")]
    public float tamXuc = 0.15f;
    [Tooltip("Lưỡi xẻng còn cách mặt đất trong bể phơi bao nhiêu mét thì đổ được. Càng lớn càng dễ")]
    public float tamDo = 0.7f;
    [Tooltip("Chờ đất lắng mất mấy giây")]
    public float giayLang = 6f;
    [Tooltip("Phơi bao nhiêu ngày")]
    public int soNgayPhoi = 4;
    [Tooltip("Mỗi ngày phơi dài mấy giây")]
    public float giayMoiNgay = 2f;
    [Tooltip("Màu nước khi đất đã lắng hết xuống đáy")]
    public Color mauNuocTrong = new Color(0.36f, 0.52f, 0.52f);
    [Tooltip("Màu đất lúc mới xúc sang, còn ướt")]
    public Color mauDatUot = new Color(0.42f, 0.29f, 0.2f);
    [Tooltip("Tick: máy bơm và vòi có sẵn cạnh bể từ đầu, người chơi tự cầm đầu vòi thả vào bể lắng thì mới bơm. Bỏ tick: vòi tự hiện như cũ")]
    public bool coVoiBom = true;
    [Tooltip("Dời máy bơm đi bao nhiêu mét (x, y, z) nếu nó bị lấp vào tường / hàng rào")]
    public Vector3 lechMayBom = Vector3.zero;
    [Tooltip("Việc sẽ làm khi phơi xong, ví dụ mở bước ủ đất")]
    public UnityEvent khiXong;

    public int SoXengDaDo { get; private set; }
    public bool DangCoDat { get; private set; }
    public bool DaXong { get; private set; }
    public BangChu Bang { get; private set; }           // dòng chữ phía sau bể phơi

    XRGrabInteractable cam;
    XucDat xucDat;                          // mượn lưỡi xẻng và cục đất trên xẻng của script này
    Transform dat;
    Transform matDatLang;                   // mặt lớp đất lắng dưới đáy bể lắng
    Material nuocLang, datUot;
    float yPhoiDay;                         // bể phơi đầy thì mặt đất cao tới đây
    float lucCam;                           // cầm xẻng lúc mấy giây
    bool daMo, dangBay, boQua;

    const float DayBeLang = 0.02f, LopDatLang = 0.27f, DayBePhoi = -0.08f;      // độ cao, tính theo mét trong scene

    // Chạy một lần lúc gắn script vào xẻng: tự tìm các món theo tên.
    void Reset()
    {
        votTapChat = FindAnyObjectByType<VotTapChat>();
        matBeDanh = Tim("SM_Mat_BeDanh");
        matBeLang = Tim("SM_Mat_BeLang");
        matBePhoi = Tim("SM_Mat_BePhoi");
        matNut = Tim("SM_Mat_BePhoi_Nut");
    }

    static Transform Tim(string ten)
    {
        GameObject vat = GameObject.Find(ten);
        return vat != null ? vat.transform : null;
    }

    void Awake()
    {
        cam = GetComponent<XRGrabInteractable>();
        xucDat = GetComponent<XucDat>();
        dat = xucDat.datTrenXeng;

        // Lúc đầu bể phơi trống: hạ mặt đất ướt xuống đáy, ẩn mặt đất nứt.
        yPhoiDay = matBePhoi.position.y;
        datUot = matBePhoi.GetComponent<Renderer>().material;           // bản riêng, không làm đổi màu tệp vật liệu gốc
        datUot.color = mauDatUot;
        DatCao(matBePhoi, DayBePhoi);
        matBePhoi.gameObject.SetActive(false);
        matNut.gameObject.SetActive(false);
        if (coVoiBom) TaoMayBom();
    }

    // ---------- Máy bơm và vòi có sẵn trong xưởng ----------
    Transform mayBom, dauVoi;
    LineRenderer voiHut, voiXa;
    Vector3 diemHut, diemXa, choDeVoi;
    bool voiTrongBe, voiDangRoi;
    XRGrabInteractable camVoi;

    /// <summary>Máy bơm đặt sẵn sau vách giữa bể lắng và bể đánh, vòi xả gác sẵn vào bể đánh, đầu vòi hút để trên đất.</summary>
    void TaoMayBom()
    {
        Bounds lang = matBeLang.GetComponent<Renderer>().bounds, danh = matBeDanh.GetComponent<Renderer>().bounds;
        float vach = (lang.min.x + danh.max.x) * 0.5f, z = lang.min.z + 0.12f;
        diemHut = new Vector3(vach + 0.3f, LopDatLang, z);
        diemXa = new Vector3(vach - 0.3f, danh.max.y + 0.22f, z);

        Vector3 choMay = MatDat(new Vector3(vach, 0f, Mathf.Min(lang.min.z, danh.min.z) - 0.45f) + lechMayBom);
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        var mau = lit != null ? new Material(lit) : new Material(matBePhoi.GetComponent<Renderer>().sharedMaterial);   // vật liệu đục, không trong như nước
        mau.color = new Color(0.18f, 0.32f, 0.22f);                     // sơn xanh rêu như máy bơm cũ
        if (mau.HasProperty("_Smoothness")) mau.SetFloat("_Smoothness", 0.35f);
        mayBom = new GameObject("MayBom").transform;
        mayBom.position = choMay;
        Khoi(PrimitiveType.Cylinder, mayBom, new Vector3(0f, 0.13f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.2f, 0.16f, 0.2f), mau);   // thân bơm nằm ngang
        Khoi(PrimitiveType.Cube, mayBom, new Vector3(0f, 0.03f, 0f), Quaternion.identity, new Vector3(0.36f, 0.06f, 0.22f), mau);              // đế
        var mauDen = new Material(mau) { color = new Color(0.1f, 0.1f, 0.11f) };
        Khoi(PrimitiveType.Cylinder, mayBom, new Vector3(0f, 0.27f, 0f), Quaternion.identity, new Vector3(0.05f, 0.05f, 0.05f), mauDen);       // cổ ống

        var mauVoi = new Material(mau) { color = new Color(0.12f, 0.13f, 0.14f) };
        voiXa = TaoDay("VoiXa", 0.04f, mauVoi);                         // vòi xả gác sẵn qua thành bể đánh
        voiXa.positionCount = 20;
        Vector3 coBom = choMay + Vector3.up * 0.3f;
        Vector3 dinhXa = new Vector3(diemXa.x, Mathf.Max(diemXa.y, coBom.y) + 0.35f, (coBom.z + diemXa.z) * 0.5f);
        for (int i = 0; i < 20; i++) voiXa.SetPosition(i, Cong(coBom, dinhXa, diemXa, i / 19f));
        voiHut = TaoDay("VoiHut", 0.045f, mauVoi);
        voiHut.positionCount = 20;

        // đầu vòi hút: khúc ống cứng nằm trên đất cạnh máy, cầm lên được
        choDeVoi = MatDat(choMay + new Vector3(0.45f, 0f, 0.05f)) + Vector3.up * 0.03f;
        dauVoi = new GameObject("DauVoiBom").transform;
        dauVoi.SetPositionAndRotation(choDeVoi, Quaternion.Euler(0f, 0f, 90f));
        Khoi(PrimitiveType.Cylinder, dauVoi, Vector3.zero, Quaternion.identity, new Vector3(0.06f, 0.09f, 0.06f), mauDen);
        var vo = dauVoi.gameObject.AddComponent<CapsuleCollider>();
        vo.radius = 0.06f; vo.height = 0.26f;                           // vỏ to hơn ống một chút cho dễ chỉ trúng
        var than = dauVoi.gameObject.AddComponent<Rigidbody>();
        than.isKinematic = true; than.useGravity = false;
        var nguoiChoi = FindAnyObjectByType<CharacterController>();
        if (nguoiChoi != null) Physics.IgnoreCollision(vo, nguoiChoi);
        camVoi = dauVoi.gameObject.AddComponent<XRGrabInteractable>();
        camVoi.throwOnDetach = false;
        camVoi.farAttachMode = InteractableFarAttachMode.Far;   // không tự bay về tay
        camVoi.selectExited.AddListener(_ => { if (!voiDangRoi) StartCoroutine(ThaVoi()); });
        camVoi.enabled = false;                                         // tới bước bơm mới cầm được
        CapNhatVoi();
    }

    Vector3 MatDat(Vector3 p)
    {
        float y = 0f;
        foreach (var h in Physics.RaycastAll(new Vector3(p.x, 4f, p.z), Vector3.down, 8f, ~0, QueryTriggerInteraction.Ignore))
            if (!(h.collider is CharacterController) && (dauVoi == null || !h.collider.transform.IsChildOf(dauVoi))) y = Mathf.Max(y, h.point.y);
        return new Vector3(p.x, y, p.z);
    }

    static void Khoi(PrimitiveType kieu, Transform cha, Vector3 cho, Quaternion xoay, Vector3 co, Material m)
    {
        var k = GameObject.CreatePrimitive(kieu);
        Destroy(k.GetComponent<Collider>());
        k.transform.SetParent(cha, false);
        k.transform.localPosition = cho;
        k.transform.localRotation = xoay;
        k.transform.localScale = co;
        k.GetComponent<Renderer>().sharedMaterial = m;
    }

    static LineRenderer TaoDay(string ten, float rong, Material m)
    {
        var day = new GameObject(ten).AddComponent<LineRenderer>();
        day.sharedMaterial = m;
        day.generateLightingData = true;
        day.widthMultiplier = rong;
        day.numCapVertices = 4;
        day.numCornerVertices = 2;
        return day;
    }

    /// <summary>Vòi hút nối từ máy bơm tới đầu vòi, võng xuống ở giữa như ống mềm.</summary>
    void CapNhatVoi()
    {
        if (voiHut == null || mayBom == null || dauVoi == null) return;
        Vector3 a = mayBom.position + new Vector3(0.12f, 0.13f, 0f), c = dauVoi.position;
        Vector3 b = (a + c) * 0.5f + Vector3.down * Mathf.Min(0.25f, Vector3.Distance(a, c) * 0.25f);
        if (c.y > a.y + 0.3f) b = new Vector3(b.x, Mathf.Max(b.y, c.y + 0.12f), b.z);    // vắt qua thành bể
        b.y = Mathf.Max(b.y, 0.02f);
        for (int i = 0; i < 20; i++) voiHut.SetPosition(i, Cong(a, b, c, i / 19f));
    }

    void LateUpdate() { if (coVoiBom) CapNhatVoi(); }

    /// <summary>Thả đầu vòi: trong bể lắng thì chìm xuống đáy (bắt đầu bơm được), chỗ khác thì rơi xuống đất.</summary>
    IEnumerator ThaVoi()
    {
        voiDangRoi = true;
        Bounds lang = matBeLang.GetComponent<Renderer>().bounds;
        Vector3 p = dauVoi.position;
        bool trongBe = p.x > lang.min.x - 0.05f && p.x < lang.max.x + 0.05f && p.z > lang.min.z - 0.05f && p.z < lang.max.z + 0.05f;
        Vector3 den = trongBe ? new Vector3(Mathf.Clamp(p.x, lang.min.x + 0.08f, lang.max.x - 0.08f), LopDatLang + 0.02f, Mathf.Clamp(p.z, lang.min.z + 0.08f, lang.max.z - 0.08f))
                              : MatDat(p) + Vector3.up * 0.03f;
        Vector3 tu = p;
        Quaternion xoayTu = dauVoi.rotation, xoayDen = trongBe ? Quaternion.identity : Quaternion.Euler(0f, dauVoi.eulerAngles.y, 90f);
        float tocDo = 0f, quang = Vector3.Distance(tu, den);
        for (float t = 0f; t < 1f; )
        {
            if (camVoi.isSelected) { voiDangRoi = false; yield break; }
            tocDo += 9.81f * Time.deltaTime;
            t = quang < 0.001f ? 1f : Mathf.Min(1f, t + tocDo * Time.deltaTime / quang);
            dauVoi.SetPositionAndRotation(Vector3.Lerp(tu, den, t), Quaternion.Slerp(xoayTu, xoayDen, t));
            yield return null;
        }
        voiTrongBe = trongBe;
        if (trongBe) diemHut = den;
        voiDangRoi = false;
    }

    // Kịch bản của cả bước, đọc từ trên xuống.
    IEnumerator Start()
    {
        while (!votTapChat.DaXong && !boQua) yield return null;         // chờ vớt sạch rễ, lá
        yield return new WaitForSeconds(2f);                            // cho người chơi kịp đọc chữ "Sạch rồi"

        yield return ChoLang();
        yield return BomNuoc();

        daMo = true;
        VietSo();
        Debug.Log("Đất lắng rồi, cầm xẻng xúc sang bể phơi");
        while (SoXengDaDo < soXengCan) yield return null;               // chờ người chơi xúc đủ

        ChuLang.Viet("");
        yield return PhoiNang();

        DaXong = true;
        Bang.Viet("Đất khô nứt mặt rồi!");
        Debug.Log("Xong bước phơi đất");
        khiXong.Invoke();
    }

    BangChu ChuLang => votTapChat.mucHo.Bang;                           // dòng chữ sẵn có phía sau bể lắng

    void VietSo()
    {
        ChuLang.Viet("Xúc đất lắng sang bể phơi: " + SoXengDaDo + "/" + soXengCan + " xẻng");
    }

    /// <summary>Đất mịn chìm dần, nước từ nâu đục chuyển sang trong.</summary>
    IEnumerator ChoLang()
    {
        ChuLang.Viet("Đất mịn lắng dần, chờ nước trong");
        nuocLang = matBeLang.GetComponent<Renderer>().material;
        Color mauDuc = nuocLang.color;
        for (float t = 0f; t < 1f; t += Time.deltaTime / giayLang)
        {
            nuocLang.color = Color.Lerp(mauDuc, mauNuocTrong, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        nuocLang.color = mauNuocTrong;
    }

    /// <summary>Bơm nước trong về bể đánh: nước bể lắng rút xuống, lộ lớp đất lắng dưới đáy.</summary>
    IEnumerator BomNuoc()
    {
        TaoLopDatLang();
        if (coVoiBom && camVoi != null)
        {
            // người chơi tự cầm đầu vòi bơm thả vào bể lắng
            camVoi.enabled = true;
            var dau = DauCho.Tao("DauChoVoiBom", choDeVoi + Vector3.up * 0.3f, 0.06f);
            ChuLang.Viet("Nước trong rồi! Cầm đầu vòi bơm (cạnh máy bơm)\nthả vào bể lắng để bơm nước về bể đánh");
            while (!voiTrongBe || camVoi.isSelected) yield return null;
            if (dau != null) Destroy(dau.gameObject);
            camVoi.enabled = false;                                     // vòi nằm yên trong bể lúc bơm
            ChuLang.Viet("Đang bơm nước trong về bể đánh");
            yield return BomQuaVoi();
            yield break;
        }
        ChuLang.Viet("Nước trong rồi, bơm về bể đánh");

        Bounds lang = matBeLang.GetComponent<Renderer>().bounds, danh = matBeDanh.GetComponent<Renderer>().bounds;
        float vach = (lang.min.x + danh.max.x) * 0.5f, z = lang.min.z + 0.12f;      // vách gạch giữa hai bể
        Vector3 hut = new Vector3(vach + 0.3f, LopDatLang, z), dinh = new Vector3(vach, 1.3f, z), xa = new Vector3(vach - 0.3f, danh.max.y + 0.22f, z);
        LineRenderer ong = TaoOng("OngBom", 0.045f, new Color(0.12f, 0.13f, 0.14f));
        ong.positionCount = 20;
        for (int i = 0; i < 20; i++) ong.SetPosition(i, Cong(hut, dinh, xa, i / 19f));
        LineRenderer nuoc = TaoOng("NuocBom", 0.03f, mauNuocTrong);
        nuoc.positionCount = 2;

        float tu = matBeLang.position.y;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 4f)
        {
            DatCao(matBeLang, Mathf.Lerp(tu, LopDatLang - 0.02f, t));
            matBeDanh.position += Vector3.up * (0.03f * Time.deltaTime / 4f);       // bể đánh đầy thêm 3 cm
            nuoc.SetPosition(0, xa);
            nuoc.SetPosition(1, Vector3.Lerp(xa, new Vector3(xa.x, matBeDanh.position.y, xa.z), t * 12f));
            yield return null;
        }
        matBeLang.gameObject.SetActive(false);                          // nước rút hết, chỉ còn đất
        Destroy(nuoc.gameObject);
        Destroy(ong.gameObject);
    }

    /// <summary>Bơm bằng vòi có sẵn: nước bể lắng rút xuống, nước trong chảy ra đầu vòi xả vào bể đánh.</summary>
    IEnumerator BomQuaVoi()
    {
        // đặt tên "OngBom" để script âm thanh (AmThanh.cs) nhận ra là đang bơm và phát tiếng máy bơm
        LineRenderer nuoc = TaoOng("OngBom", 0.03f, mauNuocTrong);
        nuoc.positionCount = 2;
        float tu = matBeLang.position.y;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 4f)
        {
            DatCao(matBeLang, Mathf.Lerp(tu, LopDatLang - 0.02f, t));
            matBeDanh.position += Vector3.up * (0.03f * Time.deltaTime / 4f);       // bể đánh đầy thêm 3 cm
            nuoc.SetPosition(0, diemXa);
            nuoc.SetPosition(1, Vector3.Lerp(diemXa, new Vector3(diemXa.x, matBeDanh.position.y, diemXa.z), t * 12f));
            yield return null;
        }
        matBeLang.gameObject.SetActive(false);                          // nước rút hết, chỉ còn đất
        Destroy(nuoc.gameObject);
        camVoi.enabled = true;                                          // bơm xong: muốn thì cầm vòi ra cất, không bắt buộc
    }

    void TaoLopDatLang()
    {
        matDatLang = new GameObject("MatDatLang").transform;
        matDatLang.SetPositionAndRotation(matBeLang.position, matBeLang.rotation);
        matDatLang.localScale = matBeLang.lossyScale;
        matDatLang.gameObject.AddComponent<MeshFilter>().sharedMesh = matBeLang.GetComponent<MeshFilter>().sharedMesh;
        matDatLang.gameObject.AddComponent<MeshRenderer>().sharedMaterial = datUot;
        DatCao(matDatLang, LopDatLang);
    }

    LineRenderer TaoOng(string ten, float rong, Color mau)
    {
        var day = new GameObject(ten).AddComponent<LineRenderer>();
        day.material = nuocLang;
        day.material.color = mau;
        day.generateLightingData = true;
        day.widthMultiplier = rong;
        day.numCapVertices = 4;
        return day;
    }

    /// <summary>Đường cong đi từ a tới c, bị kéo về phía b. t chạy từ 0 tới 1.</summary>
    static Vector3 Cong(Vector3 a, Vector3 b, Vector3 c, float t)
    {
        return Vector3.Lerp(Vector3.Lerp(a, b, t), Vector3.Lerp(b, c, t), t);
    }

    static void DatCao(Transform vat, float y)
    {
        vat.position = new Vector3(vat.position.x, y, vat.position.z);
    }

    void Update()
    {
        if (!daMo) return;
        if (!cam.isSelected)                                            // không ai cầm xẻng
        {
            lucCam = Time.time;
            if (DangCoDat) dat.gameObject.SetActive(false);             // thả tay giữa đường thì phải xúc lại
            DangCoDat = false;
            return;
        }
        if (dangBay || SoXengDaDo >= soXengCan) return;

        Vector3 luoi = xucDat.DiemLuoi();
        if (!DangCoDat && Time.time - lucCam > 0.6f && TrenBe(matDatLang, luoi, tamXuc)) Xuc(luoi);     // chờ xẻng bay về tay xong
        else if (DangCoDat && TrenBe(matBePhoi, luoi, tamDo)) StartCoroutine(Do());
    }

    /// <summary>Lưỡi xẻng có đang ở trên bể này không. Chiều ngang phải đúng bể, chiều trước sau thì dễ hơn.</summary>
    bool TrenBe(Transform matBe, Vector3 luoi, float tam)
    {
        Bounds be = matBe.GetComponent<Renderer>().bounds;
        return luoi.x > be.min.x && luoi.x < be.max.x && luoi.z > be.min.z - tam && luoi.z < be.max.z + tam && luoi.y < 1.6f;
    }

    void Xuc(Vector3 luoi)
    {
        DangCoDat = true;
        Vector3 matLuoi = transform.up;                                 // hướng vuông góc với lưỡi xẻng
        if (Vector3.Dot(matLuoi, Camera.main.transform.position - luoi) < 0f) matLuoi = -matLuoi;     // mặt xẻng quay về người chơi
        dat.GetComponent<Renderer>().sharedMaterial = datUot;
        dat.SetParent(null, true);
        dat.rotation = Quaternion.FromToRotation(dat.forward, matLuoi) * dat.rotation;
        dat.position = luoi + matLuoi * 0.005f;
        dat.SetParent(transform, true);
        dat.gameObject.SetActive(true);
        Rung(0.5f, 0.12f);
        Debug.Log("Đã xúc đất lắng, giờ đưa sang bể phơi");
    }

    IEnumerator Do()
    {
        DangCoDat = false;
        dangBay = true;
        Rung(0.3f, 0.08f);

        matBePhoi.gameObject.SetActive(true);
        Vector3 tu = dat.position, den = matBePhoi.GetComponent<Renderer>().bounds.center;
        Vector3 giua = (tu + den) * 0.5f + Vector3.up * 0.5f;           // đất bay vòng lên rồi rơi xuống
        dat.SetParent(null, true);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.5f)
        {
            dat.position = Cong(tu, giua, den, t);
            yield return null;
        }
        dat.gameObject.SetActive(false);
        dangBay = false;
        SoXengDaDo++;
        VietSo();
        Debug.Log("Đã đổ " + SoXengDaDo + "/" + soXengCan + " xẻng đất sang bể phơi");

        // Bể lắng vơi một phần, bể phơi đầy thêm một phần.
        float phan = (float)SoXengDaDo / soXengCan;
        float langTu = matDatLang.position.y, phoiTu = matBePhoi.position.y;
        for (float t = 0f; t <= 1f; t += Time.deltaTime / 0.4f)
        {
            DatCao(matDatLang, Mathf.Lerp(langTu, Mathf.Lerp(LopDatLang, DayBeLang, phan), t));
            DatCao(matBePhoi, Mathf.Lerp(phoiTu, Mathf.Lerp(DayBePhoi, yPhoiDay, phan), t));
            yield return null;
        }
    }

    /// <summary>Phơi nắng: đất ướt nhạt màu dần, tới nửa chừng thì nứt mặt.</summary>
    IEnumerator PhoiNang()
    {
        yield return new WaitForSeconds(0.6f);                          // chờ xẻng cuối đổ xong
        Bang = BangChu.Tao("ChuBePhoi", matBePhoi.GetComponent<Renderer>().bounds.center + new Vector3(0f, 1.05f, -0.35f));
        Material datNut = matNut.GetComponent<Renderer>().material;
        Color mauNut = datNut.color;
        for (float t = 0f; t < 1f; t += Time.deltaTime / (soNgayPhoi * giayMoiNgay))
        {
            Bang.Viet("Phơi nắng: ngày thứ " + (1 + Mathf.FloorToInt(t * soNgayPhoi)) + "/" + soNgayPhoi);
            datUot.color = Color.Lerp(mauDatUot, mauDatUot * 1.7f, t * 2f);
            matNut.gameObject.SetActive(t > 0.5f);
            datNut.color = Color.Lerp(mauNut * 0.55f, mauNut, t * 2f - 1f);
            yield return null;
        }
        datNut.color = mauNut;
    }

    void Rung(float manh, float giay)
    {
        if (cam.firstInteractorSelecting is XRBaseInputInteractor tayCam) tayCam.SendHapticImpulse(manh, giay);
    }

    /// <summary>Để thử nhanh lúc đang Play: bấm chuột phải vào tên script, chọn dòng này.</summary>
    [ContextMenu("Thử nhanh: coi như đã vớt sạch")]
    void BoQua()
    {
        xucDat.soXengCan = 0;                                           // khỏi xúc đất thô nữa
        votTapChat.StopAllCoroutines();
        votTapChat.sang.gameObject.SetActive(false);
        foreach (Transform mon in votTapChat.monNoi) mon.gameObject.SetActive(false);
        matBeLang.GetComponent<Renderer>().material.color = mauDatUot * 1.3f;
        boQua = true;
    }
}
