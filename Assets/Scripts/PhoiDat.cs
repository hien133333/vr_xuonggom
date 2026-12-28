using System.Collections;
using UnityEngine;
using UnityEngine.Events;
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
        ChuLang.Viet("Nước trong rồi, bơm về bể đánh");
        TaoLopDatLang();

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
