using System.Collections;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Attachment;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Bể đánh: đổ đất vào -> ngâm 3 tháng (tua nhanh) -> cầm que khuấy cho đất tan, nước chuyển dần sang màu hồ đất.
/// Gắn lên SM_QueKhuay. Có xẻng đất nào trong bể thì khuấy tan xẻng đó, đủ hết các xẻng thì xong.
/// Lúc cầm, chân que luôn nằm trong bể, tay đưa vòng tròn thì que khuấy theo. Thả tay thì que tự về chỗ cũ.
/// </summary>
[RequireComponent(typeof(XRGrabInteractable))]
public class KhuayDat : MonoBehaviour
{
    [Header("Các món liên quan")]
    [Tooltip("Cái xẻng có script Xuc Dat, để biết đã đổ mấy xẻng đất: SM_Xeng")]
    public XucDat xucDat;
    [Tooltip("Mặt nước bể đánh: SM_Mat_BeDanh")]
    public Transform matBe;

    [Header("Luật chơi")]
    [Tooltip("Ngâm đất mất mấy giây (tua nhanh cho 3 tháng)")]
    public float giayNgam = 3f;
    [Tooltip("Khuấy bao nhiêu mét thì tan một cục đất. Càng nhỏ càng dễ")]
    public float metMoiCuc = 1.2f;
    [Tooltip("Tay đưa 1 mét thì chân que đi mấy mét. Càng lớn càng nhạy")]
    public float doNhay = 2f;
    [Tooltip("Vòng khuấy rộng bao nhiêu mét, tính từ giữa ra")]
    public float banKinh = 0.2f;
    [Tooltip("Dời tâm vòng khuấy (ngang, dọc) để que không đụng cái gáo")]
    public Vector2 lechTam = new Vector2(0.18f, 0f);
    [Tooltip("Màu nước lúc chưa có đất")]
    public Color mauNuocTrong = new Color(0.36f, 0.52f, 0.52f);
    [Tooltip("Màu nước khi đất đã tan hết")]
    public Color mauNuocDat = new Color(0.47f, 0.33f, 0.22f);
    [Tooltip("Việc sẽ làm khi khuấy xong, ví dụ mở bước múc hồ")]
    public UnityEvent khiXong;

    [Header("Hai đầu que (tự điền)")]
    public Vector3 chanQue;
    public Vector3 dinhQue;

    public int SoXengDaNgam { get; private set; }
    public bool DaXong { get; private set; }

    XRGrabInteractable cam;
    IXRSelectInteractor tay;
    Vector3 chanGoc, huongGoc;              // chỗ chân que và hướng que lúc chưa ai cầm
    Quaternion gocXoayGoc;
    Vector3 chan, huong, tocDoChan;         // chỗ chân que và hướng que lúc này
    Vector3 tayLucCam, chanLucCam;
    float quang, quangRung;                 // đã khuấy bao nhiêu mét
    float dongNuoc;                         // nước đang xoáy nhanh cỡ nào
    Material nuoc;
    float doDuc;                            // nước đục tới đâu: 0 = trong, 1 = thành hồ đất
    Transform[] cuc;                        // các cục đất nổi trong bể
    float[] coCuc, gocCuc;
    Vector3 coGoc;
    int soDaTan;
    TextMeshPro chu;

    // Chạy một lần lúc gắn script vào que: tự chỉnh các ô, tự tìm các món, tự đo hai đầu que.
    void Reset()
    {
        var than = GetComponent<Rigidbody>();
        than.isKinematic = true;
        than.useGravity = false;

        var grab = GetComponent<XRGrabInteractable>();
        grab.useDynamicAttach = true;
        grab.throwOnDetach = false;
        grab.farAttachMode = InteractableFarAttachMode.Far;     // que ở nguyên trong bể, không bay về tay
        grab.trackPosition = false;         // script này tự di chuyển que
        grab.trackRotation = false;
        grab.trackScale = false;

        var vo = GetComponent<MeshCollider>();
        if (vo == null) vo = gameObject.AddComponent<MeshCollider>();
        vo.convex = true;

        xucDat = FindAnyObjectByType<XucDat>();
        GameObject mat = GameObject.Find("SM_Mat_BeDanh");
        if (mat != null) matBe = mat.transform;

        Vector3[] dinh = GetComponent<MeshFilter>().sharedMesh.vertices;
        float thap = dinh.Min(v => transform.TransformPoint(v).y);
        float cao = dinh.Max(v => transform.TransformPoint(v).y);
        chanQue = TrungBinh(dinh.Where(v => transform.TransformPoint(v).y < thap + 0.05f).ToArray());
        dinhQue = TrungBinh(dinh.Where(v => transform.TransformPoint(v).y > cao - 0.05f).ToArray());
    }

    static Vector3 TrungBinh(Vector3[] v)
    {
        Vector3 tong = Vector3.zero;
        foreach (Vector3 p in v) tong += p;
        return tong / v.Length;
    }

    void Awake()
    {
        cam = GetComponent<XRGrabInteractable>();
        gocXoayGoc = transform.rotation;
        chan = chanGoc = transform.TransformPoint(chanQue);
        huong = huongGoc = (transform.TransformPoint(dinhQue) - chanGoc).normalized;

        nuoc = matBe.GetComponent<Renderer>().material;     // bản riêng, không làm đổi màu tệp vật liệu gốc
        nuoc.color = mauNuocTrong;
        TaoCucDat();
        TaoChu();
    }

    void TaoCucDat()
    {
        Transform mau = xucDat.datTrenXeng;
        int n = xucDat.soXengCan;
        cuc = new Transform[n];
        coCuc = new float[n];
        gocCuc = new float[n];
        coGoc = mau.lossyScale;
        for (int i = 0; i < n; i++)
        {
            var vat = new GameObject("CucDat_" + (i + 1));
            vat.AddComponent<MeshFilter>().sharedMesh = mau.GetComponent<MeshFilter>().sharedMesh;
            vat.AddComponent<MeshRenderer>().sharedMaterial = mau.GetComponent<Renderer>().sharedMaterial;
            vat.transform.rotation = Quaternion.Euler(0f, i * 75f, 0f) * mau.rotation;
            vat.SetActive(false);
            cuc[i] = vat.transform;
            gocCuc[i] = i * Mathf.PI * 2f / n;
        }
    }

    void TaoChu()
    {
        chu = new GameObject("ChuBeDanh").AddComponent<TextMeshPro>();
        chu.rectTransform.sizeDelta = new Vector2(1.8f, 0.4f);
        chu.transform.position = matBe.GetComponent<Renderer>().bounds.center + new Vector3(0f, 0.58f, -0.35f);    // phía sau bể, ngang tầm mắt
        chu.fontSize = 1.1f;
        chu.alignment = TextAlignmentOptions.Center;
        chu.text = "";
        BangChu.VienDen(chu);
    }

    void OnEnable()
    {
        cam.selectEntered.AddListener(KhiCam);
        cam.selectExited.AddListener(KhiTha);
        StartCoroutine(NgamDat());
    }

    void OnDisable()
    {
        cam.selectEntered.RemoveListener(KhiCam);
        cam.selectExited.RemoveListener(KhiTha);
    }

    void KhiCam(SelectEnterEventArgs args)
    {
        tay = args.interactorObject;
        tayLucCam = tay.GetAttachTransform(cam).position;
        chanLucCam = chan;
        Debug.Log("Đã cầm que khuấy");
        if (xucDat.SoXengDaDo == 0 && SoXengDaNgam == 0) chu.text = "Bể chưa có đất, xúc đất vào trước";
    }

    /// <summary>Script khác nhờ hiện chữ ở bể đánh, ví dụ nhắc khuấy trước khi múc.</summary>
    public void Nhac(string noiDung)
    {
        chu.text = noiDung;
    }

    void KhiTha(SelectExitEventArgs args)
    {
        tay = null;
    }

    IEnumerator NgamDat()
    {
        while (SoXengDaNgam < cuc.Length)
        {
            while (xucDat.SoXengDaDo <= SoXengDaNgam) yield return null;        // chờ có thêm đất trong bể
            yield return new WaitForSeconds(0.8f);
            int soXeng = xucDat.SoXengDaDo;
            for (float t = 0f; t < giayNgam; t += Time.deltaTime)
            {
                chu.text = "Ngâm đất trong nước: tháng thứ " + (1 + Mathf.FloorToInt(t / giayNgam * 3f));
                yield return null;
            }
            SoXengDaNgam = Mathf.Min(soXeng, cuc.Length);
            chu.text = "Đất đã chín, cầm que khuấy cho tan";
            Debug.Log("Ngâm xong, giờ cầm que khuấy");
        }
    }

    /// <summary>Để thử nhanh lúc đang Play: bấm chuột phải vào tên script, chọn dòng này.</summary>
    [ContextMenu("Thử nhanh: bỏ qua xúc đất và ngâm")]
    void BoQuaNgam()
    {
        StopAllCoroutines();
        SoXengDaNgam = cuc.Length;
        chu.text = "Đất đã chín, cầm que khuấy cho tan";
    }

    void LateUpdate()
    {
        DiChuyenQue();
        CapNhatCucDat();
        CapNhatMauNuoc();
        Camera mat = Camera.main;
        if (mat != null)
        {
            Vector3 nhin = chu.transform.position - mat.transform.position;     // chữ luôn quay mặt về người chơi
            nhin.y = 0f;
            if (nhin.sqrMagnitude > 0.01f) chu.transform.rotation = Quaternion.LookRotation(nhin);
        }
    }

    void DiChuyenQue()
    {
        Vector3 chanMoi = chanGoc, huongMoi = huongGoc;
        Vector3 tam = matBe.GetComponent<Renderer>().bounds.center + new Vector3(lechTam.x, 0f, lechTam.y);
        tam.y = chanGoc.y;
        if (tay != null)
        {
            Vector3 g = tay.GetAttachTransform(cam).position;
            Vector3 di = g - tayLucCam;
            di.y = 0f;
            chanMoi = tam + Vector3.ClampMagnitude(chanLucCam + di * doNhay - tam, banKinh);     // chân que không ra khỏi vòng khuấy
            huongMoi = g - chan;
            huongMoi.y = Mathf.Max(huongMoi.y, 0.4f);
            huongMoi = Vector3.RotateTowards(Vector3.up, huongMoi.normalized, 30f * Mathf.Deg2Rad, 0f);   // nghiêng nhiều nhất 30 độ
        }

        Vector3 chanTruoc = chan;
        chan = Vector3.SmoothDamp(chan, chanMoi, ref tocDoChan, 0.1f);          // nước cản nên que đi êm
        huong = Vector3.Slerp(huong, huongMoi, 1f - Mathf.Exp(-10f * Time.deltaTime));
        transform.rotation = Quaternion.FromToRotation(huongGoc, huong) * gocXoayGoc;
        transform.position += chan - transform.TransformPoint(chanQue);

        if (tay == null || Time.deltaTime <= 0f)
        {
            dongNuoc = Mathf.Lerp(dongNuoc, 0f, Time.deltaTime);
            return;
        }
        Vector3 buoc = chan - chanTruoc;
        float chieu = Mathf.Sign(Vector3.Cross(chan - tam, buoc).y);            // đang khuấy theo chiều nào
        dongNuoc = Mathf.Lerp(dongNuoc, -chieu * buoc.magnitude / Time.deltaTime * 2f, 2f * Time.deltaTime);
        if (SoXengDaNgam > 0 && !DaXong) Khuay(buoc.magnitude);
    }

    void Khuay(float met)
    {
        quang += met;
        quangRung += met;
        if (quangRung > 0.2f)
        {
            quangRung = 0f;
            if (tay is XRBaseInputInteractor tayCam) tayCam.SendHapticImpulse(0.2f, 0.06f);
        }

        quang = Mathf.Min(quang, metMoiCuc * SoXengDaNgam);                     // chỉ tan được phần đất đã ngâm
        float k = Mathf.Clamp01(quang / (metMoiCuc * cuc.Length));
        int tan = Mathf.FloorToInt(quang / metMoiCuc + 0.001f);
        chu.text = tan >= SoXengDaNgam && tan < cuc.Length
            ? "Đã tan hết, xúc thêm đất (" + tan + "/" + cuc.Length + ")"
            : "Khuấy cho đất tan: " + Mathf.RoundToInt(k * 100f) + "%";
        if (tan > soDaTan && tan <= cuc.Length)
        {
            soDaTan = tan;
            Debug.Log("Đã khuấy tan " + tan + "/" + cuc.Length + " cục đất");
        }
        if (tan >= cuc.Length)
        {
            DaXong = true;
            chu.text = "";                  // chữ chuyển sang bể lắng: bước múc hồ
            Debug.Log("Xong bước khuấy, giờ lấy gáo múc hồ đất");
            khiXong.Invoke();
        }
    }

    void CapNhatMauNuoc()
    {
        float ngam = 0.12f * SoXengDaNgam / cuc.Length;                         // ngâm thì nước hơi đục
        float khuay = Mathf.Pow(Mathf.Clamp01(quang / (metMoiCuc * cuc.Length)), 0.6f);     // mới khuấy đã thấy đổi màu
        doDuc = Mathf.MoveTowards(doDuc, Mathf.Max(ngam, khuay), 0.5f * Time.deltaTime);
        nuoc.color = Color.Lerp(mauNuocTrong, mauNuocDat, doDuc);
    }

    void CapNhatCucDat()
    {
        Bounds b = matBe.GetComponent<Renderer>().bounds;
        for (int i = 0; i < cuc.Length; i++)
        {
            bool coDat = i < Mathf.Max(xucDat.SoXengDaDo, SoXengDaNgam);
            float con = 1f - Mathf.Clamp01(quang / metMoiCuc - i);              // cục đất còn lại bao nhiêu
            coCuc[i] = Mathf.MoveTowards(coCuc[i], coDat ? con : 0f, Time.deltaTime);
            cuc[i].gameObject.SetActive(coCuc[i] > 0.02f);
            cuc[i].localScale = coGoc * coCuc[i];
            gocCuc[i] += dongNuoc * Time.deltaTime;                             // trôi vòng theo dòng nước
            cuc[i].position = new Vector3(b.center.x + Mathf.Cos(gocCuc[i]) * b.extents.x * 0.5f,
                                          b.center.y - 0.01f + Mathf.Sin(Time.time * 1.5f + i * 2f) * 0.004f,
                                          b.center.z + Mathf.Sin(gocCuc[i]) * b.extents.z * 0.5f);
        }
    }
}
