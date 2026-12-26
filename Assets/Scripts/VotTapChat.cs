using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit.Attachment;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Bể lắng: múc đủ hồ rồi thì cất sàng, sỏi nặng chìm xuống đáy, rễ và lá nhẹ nổi lên.
/// Cầm từng món rễ, lá rồi thả gần rổ là nó rơi vào rổ. Vớt hết thì xong. Gắn lên SM_RoTapChat.
/// </summary>
public class VotTapChat : MonoBehaviour
{
    [Header("Các món liên quan")]
    [Tooltip("Cái gáo có script Muc Ho, để biết đã múc đủ chưa: SM_GaoMucHo")]
    public MucHo mucHo;
    [Tooltip("Cái sàng, cất đi khi múc xong: SM_SangTre")]
    public Transform sang;
    [Tooltip("Mặt nước bể lắng: SM_Mat_BeLang")]
    public Transform matBeLang;
    [Tooltip("Món nhẹ, nổi lên để vớt: rễ và lá")]
    public Transform[] monNoi;
    [Tooltip("Món nặng, chìm xuống đáy: sỏi")]
    public Transform[] monChim;

    [Header("Luật chơi")]
    [Tooltip("Thả tay cách rổ bao nhiêu mét thì vẫn vào rổ. Càng lớn càng dễ")]
    public float tamRo = 0.9f;
    [Tooltip("Rễ, lá to gấp mấy lần cho dễ nhìn, dễ cầm")]
    public float phongTo = 1.8f;
    [Tooltip("Màu lá, chọn màu khác hẳn màu nước cho dễ thấy")]
    public Color mauLa = new Color(0.80f, 0.68f, 0.22f);
    [Tooltip("Màu rễ")]
    public Color mauRe = new Color(0.13f, 0.08f, 0.05f);
    [Tooltip("Việc sẽ làm khi vớt hết, ví dụ mở bước chờ lắng")]
    public UnityEvent khiXong;

    public int SoDaVot { get; private set; }
    public bool DaXong { get; private set; }

    // Mỗi món rễ, lá đang ở đâu
    enum O { Chim, Noi, TrenTay, BayVaoRo, TrongRo }
    O[] o;
    Vector3[] choNoi;                       // chỗ mỗi món nổi trên mặt nước, tính từ giữa bể
    static readonly Vector2[] ViTriNoi =
    {
        new Vector2(-0.3f, -0.12f), new Vector2(-0.08f, -0.07f), new Vector2(0.3f, -0.1f),
        new Vector2(-0.12f, -0.23f), new Vector2(0.1f, -0.2f), new Vector2(0.08f, -0.05f), new Vector2(0.3f, -0.24f),
    };

    // Chạy một lần lúc gắn script vào rổ: tự tìm các món theo tên.
    void Reset()
    {
        mucHo = FindAnyObjectByType<MucHo>();
        sang = Tim("SM_SangTre");
        matBeLang = Tim("SM_Mat_BeLang");
        var noi = new List<Transform>();
        var chim = new List<Transform>();
        foreach (Transform mon in transform.parent)
        {
            if (!mon.name.StartsWith("SM_TapChat_")) continue;
            if (mon.name.Contains("Soi")) chim.Add(mon);
            else noi.Add(mon);
        }
        monNoi = noi.ToArray();
        monChim = chim.ToArray();
    }

    static Transform Tim(string ten)
    {
        GameObject vat = GameObject.Find(ten);
        return vat != null ? vat.transform : null;
    }

    IEnumerator Start()
    {
        o = new O[monNoi.Length];
        choNoi = new Vector3[monNoi.Length];
        for (int i = 0; i < monNoi.Length; i++)
        {
            Vector2 v = ViTriNoi[i % ViTriNoi.Length];
            choNoi[i] = new Vector3(v.x, 0.012f, v.y);
        }

        while (!mucHo.DaXong) yield return null;            // chờ bước múc hồ xong
        yield return new WaitForSeconds(1.5f);              // cho người chơi kịp đọc chữ "Đủ rồi"

        mucHo.Bang.Viet("Sỏi, cát nặng thì chìm xuống đáy");
        yield return CatSang();
        yield return new WaitForSeconds(1.2f);

        for (int i = 0; i < monNoi.Length; i++)
        {
            ChuanBi(i);
            o[i] = O.Noi;
        }
        VietSo();
        Debug.Log("Rễ, lá nổi lên rồi, vớt bỏ vào rổ");
    }

    /// <summary>Sàng nghiêng cho sỏi rơi xuống nước, rồi dựng sang phía sau bể phơi cho khỏi che mặt nước.</summary>
    IEnumerator CatSang()
    {
        Vector3 tamSang = sang.GetComponent<Renderer>().bounds.center;
        Bounds be = matBeLang.GetComponent<Renderer>().bounds;
        Vector3 choCat = new Vector3(tamSang.x + 0.95f, tamSang.y + 0.02f, be.min.z - 0.1f);
        Quaternion gocDau = sang.rotation;
        Vector3 lech = sang.position - tamSang;             // gốc của model không nằm đúng giữa sàng
        GameObject thanhDo = GameObject.Find("SM_GiaDoSang");
        if (thanhDo != null) foreach (Collider vo in thanhDo.GetComponents<Collider>()) vo.enabled = false;   // khỏi chắn tay lúc vớt
        foreach (Transform vien in monChim) StartCoroutine(ChimXuong(vien, Random.Range(0.1f, 0.5f)));
        for (float t = 0f; t < 1f; t += Time.deltaTime / 1.2f)
        {
            float k = Mathf.SmoothStep(0f, 1f, t);
            Quaternion xoay = Quaternion.AngleAxis(78f * k, Vector3.right);
            sang.rotation = xoay * gocDau;
            sang.position = Vector3.Lerp(tamSang, choCat, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.15f + xoay * lech;
            yield return null;
        }
    }

    IEnumerator ChimXuong(Transform vien, float cho)
    {
        yield return new WaitForSeconds(cho);
        float day = matBeLang.position.y - 0.06f, tocDo = 0f;
        while (vien.position.y > day)
        {
            tocDo += 9.81f * Time.deltaTime;
            vien.position += Vector3.down * tocDo * Time.deltaTime;
            yield return null;
        }
        vien.gameObject.SetActive(false);                   // chìm khỏi mặt nước thì không thấy nữa
    }

    /// <summary>Làm cho món rễ, lá thứ i cầm được.</summary>
    void ChuanBi(int i)
    {
        Transform mon = monNoi[i];
        mon.localScale *= phongTo;
        bool laLa = mon.name.Contains("_La_");
        Material son = mon.GetComponent<Renderer>().material;
        son.color = laLa ? mauLa : mauRe;
        son.SetFloat("_Cull", 0f);          // model lá chỉ có một mặt: vẽ cả hai mặt
        if (laLa) mon.rotation = Quaternion.AngleAxis(180f, Vector3.forward) * mon.rotation;    // và lật mặt lá lên trên
        mon.position = GiuaNuoc() + choNoi[i] + Vector3.down * 0.08f;       // bắt đầu từ dưới nước rồi nổi lên

        var vo = mon.gameObject.AddComponent<SphereCollider>();             // vỏ to hơn món thật để dễ chỉ trúng
        vo.center = mon.InverseTransformPoint(mon.GetComponent<Renderer>().bounds.center);
        vo.radius = 0.07f / mon.lossyScale.x;
        var nguoiChoi = FindAnyObjectByType<CharacterController>();
        if (nguoiChoi != null) Physics.IgnoreCollision(vo, nguoiChoi);      // không cản bước chân

        var than = mon.gameObject.AddComponent<Rigidbody>();
        than.isKinematic = true;
        than.useGravity = false;
        var grab = mon.gameObject.AddComponent<XRGrabInteractable>();
        grab.throwOnDetach = false;
        grab.farAttachMode = InteractableFarAttachMode.Near;                // chỉ từ xa thì món bay về tay
        grab.selectEntered.AddListener(_ => o[i] = O.TrenTay);
        grab.selectExited.AddListener(_ => KhiTha(i));
        mon.gameObject.SetActive(true);
    }

    Vector3 GiuaNuoc()
    {
        return matBeLang.GetComponent<Renderer>().bounds.center;
    }

    void KhiTha(int i)
    {
        Vector3 cach = monNoi[i].position - transform.position;
        cach.y = 0f;
        if (cach.magnitude > tamRo)
        {
            o[i] = O.Noi;                   // thả xa rổ thì món tự về mặt nước
            return;
        }
        o[i] = O.BayVaoRo;
        monNoi[i].GetComponent<XRGrabInteractable>().enabled = false;       // vào rổ rồi thì không cầm lại
        monNoi[i].GetComponent<Collider>().enabled = false;
        StartCoroutine(VaoRo(i));
    }

    IEnumerator VaoRo(int i)
    {
        Transform mon = monNoi[i];
        Bounds ro = GetComponent<Renderer>().bounds;
        Vector2 le = Random.insideUnitCircle * 0.06f;
        Vector3 tu = mon.position;
        Vector3 den = new Vector3(ro.center.x + le.x, ro.min.y + 0.04f + SoDaVot * 0.012f, ro.center.z + le.y);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.45f)
        {
            mon.position = Vector3.Lerp(tu, den, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.2f;
            yield return null;
        }
        mon.position = den;
        o[i] = O.TrongRo;
        SoDaVot++;
        Debug.Log("Đã vớt " + SoDaVot + "/" + monNoi.Length + " món vào rổ");
        VietSo();
        if (SoDaVot < monNoi.Length) yield break;

        DaXong = true;
        mucHo.Bang.Viet("Sạch rồi! Giờ chờ đất lắng xuống đáy");
        Debug.Log("Xong bước vớt tạp chất");
        khiXong.Invoke();
    }

    void VietSo()
    {
        mucHo.Bang.Viet("Rễ, lá nổi lên: vớt vào rổ " + SoDaVot + "/" + monNoi.Length);
    }

    void LateUpdate()
    {
        if (o == null) return;
        Vector3 giua = GiuaNuoc();
        for (int i = 0; i < monNoi.Length; i++)
        {
            if (o[i] != O.Noi) continue;
            Vector3 nhapNho = Vector3.up * Mathf.Sin(Time.time * 1.6f + i * 1.7f) * 0.005f;
            monNoi[i].position = Vector3.Lerp(monNoi[i].position, giua + choNoi[i] + nhapNho, 1f - Mathf.Exp(-4f * Time.deltaTime));
        }
    }
}
