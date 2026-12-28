using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit.Attachment;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Bể ủ: đất phơi xong nứt thành từng tảng. Bốc từng tảng bỏ sang bể ủ, đậy nắp cho kín,
/// ủ một thời gian thì đất dẻo, mịn. Gắn lên SM_BeU hay SM_Mat_BeU đều được.
/// </summary>
public class UDat : MonoBehaviour
{
    [Header("Các món liên quan")]
    [Tooltip("Cái xẻng có script Phoi Dat, để biết đã phơi xong chưa: SM_Xeng")]
    public PhoiDat phoiDat;
    [Tooltip("Mặt đất trong bể ủ, hiện ra khi ủ xong: SM_Mat_BeU")]
    public Transform matBeU;

    [Header("Luật chơi")]
    [Tooltip("Đất khô nứt thành mấy tảng, bỏ hết sang thì mới đậy nắp")]
    public int soTang = 4;
    [Tooltip("Thả tay cách bể phơi, bể ủ bao nhiêu mét thì tảng đất vẫn vào bể ủ. Càng lớn càng dễ")]
    public float tamTha = 1f;
    [Tooltip("Ủ mất mấy giây")]
    public float giayU = 6f;
    [Tooltip("Màu đất sau khi ủ: sẫm và ẩm hơn")]
    public Color mauDatU = new Color(0.43f, 0.31f, 0.23f);
    [Tooltip("Việc sẽ làm khi ủ xong, ví dụ mở bước nhồi đất")]
    public UnityEvent khiXong;

    public int SoTangDaBo { get; private set; }
    public bool DaXong { get; private set; }
    public BangChu Bang { get; private set; }           // dòng chữ phía sau bể ủ

    Transform[] tang;                       // các tảng đất khô
    Bounds longBeU, vienBeU;                // lòng bể ủ và viền ngoài của bể
    Bounds vungTha;                         // thả tảng đất trong vùng này thì nó bay vào bể ủ
    Renderer datBeU;                        // chỉ ẩn hình mặt đất, không tắt cả vật, để script gắn trên nó vẫn chạy
    Vector3 coTang;                         // cỡ của mỗi tảng
    Vector3[] choCu;                        // chỗ mỗi tảng nằm trong bể phơi
    Transform nap;                          // nắp gỗ đậy bể ủ
    Vector3 napNgoai, napTrenBe;            // chỗ dựng nắp phía sau bể, chỗ nắp đậy trên miệng bể
    Quaternion gocNapNgoai;
    bool daBamNap, boQua;

    const float DayTang = 0.09f;            // mỗi tảng dày 9 cm

    // Chạy một lần lúc gắn script vào bể: tự tìm các món.
    void Reset()
    {
        phoiDat = FindAnyObjectByType<PhoiDat>();
        GameObject mat = GameObject.Find("SM_Mat_BeU");
        if (mat != null) matBeU = mat.transform;
    }

    void Awake()
    {
        datBeU = matBeU.GetComponent<Renderer>();
        datBeU.enabled = false;                         // lúc đầu bể ủ trống
        longBeU = datBeU.bounds;
        GameObject be = GameObject.Find("SM_BeU");
        vienBeU = be != null ? be.GetComponent<Renderer>().bounds : longBeU;
        TaoNap();
    }

    // Kịch bản của cả bước, đọc từ trên xuống.
    IEnumerator Start()
    {
        while (!phoiDat.DaXong && !boQua) yield return null;            // chờ phơi xong
        yield return new WaitForSeconds(2f);                            // cho người chơi kịp đọc chữ "Đất khô nứt mặt rồi"

        if (phoiDat.Bang != null) phoiDat.Bang.Viet("");
        Bang = BangChu.Tao("ChuBeU", longBeU.center + new Vector3(0f, 1.05f, -0.35f));
        TaoTangDat();
        VietSo();
        Debug.Log("Đất khô thành tảng rồi, bốc bỏ sang bể ủ");
        while (SoTangDaBo < soTang) yield return null;                  // chờ người chơi bốc hết

        phoiDat.matBePhoi.gameObject.SetActive(false);
        Bang.Viet("Chỉ vào nắp gỗ, bấm để đậy bể");
        while (!daBamNap) yield return null;                            // chờ người chơi bấm vào nắp
        yield return DuaNap(napNgoai, gocNapNgoai, napTrenBe, Quaternion.identity);
        Debug.Log("Đã đậy nắp bể ủ");

        foreach (Transform t in tang) t.gameObject.SetActive(false);    // dưới nắp kín, các tảng quyện lại thành một khối
        datBeU.enabled = true;
        datBeU.material.color = mauDatU;
        matBeU.position += Vector3.up * 0.08f;
        for (float t = 0f; t < 1f; t += Time.deltaTime / giayU)
        {
            Bang.Viet("Ủ kín cho đất dẻo: " + Mathf.RoundToInt(t * 100f) + "%");
            yield return null;
        }

        yield return DuaNap(napTrenBe, Quaternion.identity, napNgoai, gocNapNgoai);
        DaXong = true;
        Bang.Viet("Đất dẻo rồi, đem đi nhồi thôi!");
        Debug.Log("Xong bước ủ đất");
        khiXong.Invoke();
    }

    void VietSo()
    {
        Bang.Viet("Bốc đất khô bỏ sang bể ủ: " + SoTangDaBo + "/" + soTang + " tảng");
    }

    /// <summary>Mặt đất nứt trong bể phơi tách thành các tảng cầm được.</summary>
    void TaoTangDat()
    {
        Bounds be = phoiDat.matNut.GetComponent<Renderer>().bounds;
        Material datNut = phoiDat.matNut.GetComponent<Renderer>().sharedMaterial;
        phoiDat.matNut.gameObject.SetActive(false);
        vungTha = vienBeU;
        vungTha.Encapsulate(be);                                        // đứng trước bể phơi hay bể ủ đều thả được
        vungTha.Expand(new Vector3(tamTha * 2f, 10f, tamTha * 2f));     // chỉ xét chiều ngang, tay cao thấp gì cũng được
        phoiDat.matBePhoi.position += Vector3.down * 0.05f;             // các tảng nhô lên khỏi lớp đất bên dưới

        coTang = new Vector3(be.size.x / SoCot * 0.92f, DayTang, be.size.z * 0.32f);
        tang = new Transform[soTang];
        choCu = new Vector3[soTang];
        var nguoiChoi = FindAnyObjectByType<CharacterController>();
        for (int i = 0; i < soTang; i++)
        {
            Vector2 o = OThu(i);
            GameObject khoi = GameObject.CreatePrimitive(PrimitiveType.Cube);
            khoi.name = "TangDat_" + (i + 1);
            tang[i] = khoi.transform;
            tang[i].localScale = coTang;
            choCu[i] = new Vector3(Mathf.Lerp(be.min.x, be.max.x, o.x), be.center.y, Mathf.Lerp(be.min.z, be.max.z, o.y));
            tang[i].SetPositionAndRotation(choCu[i], GocNam(i));

            khoi.GetComponent<Renderer>().sharedMaterial = datNut;
            Material son = khoi.GetComponent<Renderer>().material;      // mỗi tảng mang một phần hình vết nứt
            son.mainTextureScale = new Vector2(1f / SoCot, 0.5f);
            son.mainTextureOffset = new Vector2(o.x - 0.5f / SoCot, o.y - 0.25f);

            var vo = khoi.GetComponent<BoxCollider>();                  // vỏ cao gấp đôi tảng đất, đứng hơi xa vẫn chỉ trúng
            vo.size = new Vector3(1f, 2f, 1f);
            vo.center = new Vector3(0f, 0.5f, 0f);
            if (nguoiChoi != null) Physics.IgnoreCollision(vo, nguoiChoi);                 // không cản bước chân
            var than = khoi.AddComponent<Rigidbody>();
            than.isKinematic = true;
            than.useGravity = false;
            var grab = khoi.AddComponent<XRGrabInteractable>();
            grab.throwOnDetach = false;
            grab.trackScale = false;
            grab.farAttachMode = InteractableFarAttachMode.Near;        // chỉ từ xa thì tảng đất bay về tay
            int thu = i;
            grab.selectEntered.AddListener(_ => tang[thu].localScale = coTang * 0.55f);     // cầm trên tay thì nhỏ lại cho khỏi che mắt
            grab.selectExited.AddListener(_ => KhiTha(thu));
        }
    }

    int SoCot => (soTang + 1) / 2;                                      // các tảng xếp thành 2 hàng

    /// <summary>Ô của tảng thứ i trong bể, mỗi chiều tính từ 0 tới 1. Lùi vào phía sau để thành bể không che.</summary>
    Vector2 OThu(int i)
    {
        return new Vector2((i % SoCot + 0.5f) / SoCot, i < SoCot ? 0.16f : 0.5f);
    }

    static Quaternion GocNam(int i)
    {
        return Quaternion.Euler(0f, i % 2 == 0 ? 3f : -4f, 0f);         // lệch chút cho tự nhiên
    }

    void KhiTha(int i)
    {
        if (!isActiveAndEnabled) return;
        StartCoroutine(Bay(i, vungTha.Contains(tang[i].position)));
    }

    /// <summary>Tảng đất bay vào bể ủ, hoặc bay về chỗ cũ nếu thả xa quá.</summary>
    IEnumerator Bay(int i, bool vaoBe)
    {
        var grab = tang[i].GetComponent<XRGrabInteractable>();
        grab.enabled = false;                                           // đang bay thì không cầm
        Vector2 o = OThu(i);
        Vector3 tu = tang[i].position, den = choCu[i];
        if (vaoBe) den = new Vector3(Mathf.Lerp(longBeU.min.x, longBeU.max.x, o.x), longBeU.center.y, Mathf.Lerp(longBeU.min.z, longBeU.max.z, o.y));
        Quaternion gocTu = tang[i].rotation;
        Vector3 coTu = tang[i].localScale;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.45f)
        {
            tang[i].SetPositionAndRotation(Vector3.Lerp(tu, den, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.2f, Quaternion.Slerp(gocTu, GocNam(i), t));
            tang[i].localScale = Vector3.Lerp(coTu, coTang, t);
            yield return null;
        }
        tang[i].SetPositionAndRotation(den, GocNam(i));
        tang[i].localScale = coTang;
        if (!vaoBe)
        {
            grab.enabled = true;
            yield break;
        }
        SoTangDaBo++;
        VietSo();
        Debug.Log("Đã bỏ " + SoTangDaBo + "/" + soTang + " tảng đất vào bể ủ");
    }

    /// <summary>Không có model nắp bể, nên ghép từ các tấm ván, dùng luôn màu gỗ của cán xẻng.</summary>
    void TaoNap()
    {
        nap = new GameObject("NapBeU").transform;
        Material go = phoiDat.GetComponent<Renderer>().sharedMaterials[0];
        for (int i = 0; i < 5; i++) GhepVan(go, new Vector3((i - 2) * 0.192f, 0f, 0f), new Vector3(0.185f, 0.025f, 0.9f));
        GhepVan(go, new Vector3(0f, 0.024f, 0.28f), new Vector3(0.94f, 0.024f, 0.07f));
        GhepVan(go, new Vector3(0f, 0.024f, -0.28f), new Vector3(0.94f, 0.024f, 0.07f));

        napTrenBe = new Vector3(vienBeU.center.x, vienBeU.max.y + 0.014f, vienBeU.center.z);
        napNgoai = new Vector3(vienBeU.center.x, vienBeU.min.y + 0.45f, vienBeU.min.z - 0.02f);        // dựng phía sau, tựa vào thành bể
        gocNapNgoai = Quaternion.Euler(98f, 0f, 0f);
        nap.SetPositionAndRotation(napNgoai, gocNapNgoai);

        nap.gameObject.AddComponent<BoxCollider>().size = new Vector3(0.96f, 0.06f, 0.9f);
        var nut = nap.gameObject.AddComponent<XRSimpleInteractable>();                  // chỉ cần bấm, không phải bê
        nut.selectEntered.AddListener(_ => daBamNap = tang != null && SoTangDaBo >= soTang);
    }

    void GhepVan(Material go, Vector3 cho, Vector3 co)
    {
        GameObject van = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(van.GetComponent<Collider>());
        van.GetComponent<Renderer>().sharedMaterial = go;
        van.transform.SetParent(nap, false);
        van.transform.localPosition = cho;
        van.transform.localScale = co;
    }

    IEnumerator DuaNap(Vector3 tu, Quaternion gocTu, Vector3 den, Quaternion gocDen)
    {
        for (float t = 0f; t < 1f; t += Time.deltaTime / 1.2f)
        {
            float k = Mathf.SmoothStep(0f, 1f, t);
            nap.SetPositionAndRotation(Vector3.Lerp(tu, den, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.4f, Quaternion.Slerp(gocTu, gocDen, k));
            yield return null;
        }
        nap.SetPositionAndRotation(den, gocDen);
    }

    /// <summary>Để thử nhanh lúc đang Play: bấm chuột phải vào tên script, chọn dòng này.</summary>
    [ContextMenu("Thử nhanh: coi như đã phơi xong")]
    void BoQua()
    {
        phoiDat.StopAllCoroutines();
        phoiDat.GetComponent<XucDat>().soXengCan = 0;                   // khỏi xúc đất thô nữa
        phoiDat.matBePhoi.gameObject.SetActive(true);
        phoiDat.matBePhoi.position = new Vector3(phoiDat.matBePhoi.position.x, 0.15f, phoiDat.matBePhoi.position.z);
        boQua = true;
    }
}
