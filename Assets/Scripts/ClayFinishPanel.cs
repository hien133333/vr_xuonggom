using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Bảng điều khiển trạm vuốt gốm: nút "Hoàn thành" và "Làm lại".
/// - "Hoàn thành" chỉ bấm được khi độ giống đạt (>= Pass Percent của ClayShapeGuide).
///   Bấm: khoá dáng bình, tắt bàn xoay, báo cho trạm sau (sự kiện On Finished).
/// - "Làm lại": đưa khối đất về núm đất ban đầu.
/// Thử trên máy tính: phím Enter = Hoàn thành, Backspace = Làm lại.
/// Gắn lên Canvas chứa 2 nút.
/// </summary>
public class ClayFinishPanel : MonoBehaviour
{
    [Header("Kéo các object vào đây")]
    public ClayLathe clay;
    public ClayShapeGuide guide;
    public WheelSpin wheel;

    [Header("Nút trên Canvas")]
    public Button finishButton;
    public TMP_Text finishLabel;     // chữ trên nút Hoàn thành
    public Button resetButton;

    [Header("Phím thử trên máy tính")]
    public Key finishKey = Key.Enter;
    public Key resetKey = Key.Backspace;
    public Key phimCat = Key.K;   // C trùng phím của XR Simulator

    [Header("Cắt đất thừa")]
    [Tooltip("Nút trên Canvas (tùy chọn) để cắt đất thừa")]
    public Button cutButton;
    [Tooltip("Tấm bạt, chỗ ném cục đất thừa ra. Để trống thì tự tìm SM_TamBat")]
    public Transform tamBat;
    [Tooltip("Giữ tối đa bao nhiêu cục đất văng trên tấm bạt (cục cũ nhất tự biến mất)")]
    public int toiDaCucVang = 25;
    readonly System.Collections.Generic.Queue<GameObject> cucVang = new System.Collections.Generic.Queue<GameObject>();
    const float CoCucVang = 1.8e-6f;    // lượng đất của một cục văng (bán kính khoảng 1,1 cm)

    [Header("Khi bấm Hoàn thành (dùng để mở trạm vẽ men sau này)")]
    public UnityEvent onFinished;

    /// <summary>true sau khi đã bấm Hoàn thành.</summary>
    public bool Finished { get; private set; }

    void Start()
    {
        if (finishButton != null) finishButton.onClick.AddListener(Finish);
        if (resetButton != null) resetButton.onClick.AddListener(ResetClay);
        if (cutButton != null) cutButton.onClick.AddListener(CatDatThua);
        // chữ trên nút to hết cỡ nút, đậm: đọc được khi ngồi
        ChuNutTo(finishLabel);
        if (resetButton != null) ChuNutTo(resetButton.GetComponentInChildren<TMP_Text>());
        if (cutButton != null) ChuNutTo(cutButton.GetComponentInChildren<TMP_Text>());
        if (tamBat == null)
        {
            var boc = FindAnyObjectByType<BocDat>();
            if (boc != null) tamBat = boc.tamBat;
            if (tamBat == null) { var go = GameObject.Find("SM_TamBat"); if (go != null) tamBat = go.transform; }
        }
    }

    Canvas[] bangNut;          // các bảng nút (Hoàn thành / Làm lại / Cắt đất thừa)

    /// <summary>Bảng nút chỉ hiện lúc đang vuốt: đất nằm trên bàn xoay, đã chọn phiếu, chưa hoàn thành.</summary>
    void HienBangNut()
    {
        if (bangNut == null)
        {
            var ds = new System.Collections.Generic.List<Canvas>();
            foreach (var nut in new Component[] { finishButton, resetButton, cutButton, finishLabel })
            {
                if (nut == null) continue;
                var cv = nut.GetComponentInParent<Canvas>();
                if (cv != null && !ds.Contains(cv)) ds.Add(cv);
            }
            bangNut = ds.ToArray();
        }
        bool dangVuot = !Finished && !clay.locked && guide.DaChonPhieu
                        && (wheel == null || wheel.CurrentClay == clay);
        foreach (var cv in bangNut)
            if (cv != null && cv.enabled != dangVuot) cv.enabled = dangVuot;   // tắt Canvas (không tắt object) để script vẫn chạy
    }

    void Update()
    {
        if (clay == null || guide == null) return;
        HienBangNut();

        // Đất văng khi ấn mạnh: gom đủ thì ném một cục ra tấm bạt
        while (clay.datChoNem >= CoCucVang)
        {
            clay.datChoNem -= CoCucVang;
            float goc = Random.Range(0f, Mathf.PI * 2f);
            float cao = clay.height * Random.Range(0.4f, 0.9f);
            float r = clay.RadiusAtLocalY(cao) + 0.03f;                // ngay ngoài mặt đất
            Vector3 tu = clay.transform.TransformPoint(new Vector3(Mathf.Cos(goc) * r, cao, Mathf.Sin(goc) * r));
            NemDatThua(tu, CoCucVang);
        }

        bool canFinish = guide.Passed && !clay.locked;

        // Nút sáng / mờ và chữ trên nút đổi theo trạng thái
        if (finishButton != null) finishButton.interactable = canFinish;
        if (finishLabel != null)
        {
            if (clay.locked) finishLabel.text = "Đã xong";
            else if (canFinish) finishLabel.text = "Hoàn thành";
            else if (!guide.DaMoLong) finishLabel.text = "Chưa mở lòng";
            else if (guide.DatThua) finishLabel.text = "Còn đất thừa";
            else if (!guide.CaoKhop) finishLabel.text = "Sai chiều cao";
            else finishLabel.text = $"Cần đạt {Mathf.RoundToInt(guide.passPercent)}%";
        }

        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb[finishKey].wasPressedThisFrame && canFinish) Finish();
            if (kb[resetKey].wasPressedThisFrame) ResetClay();
            if (kb[phimCat].wasPressedThisFrame) CatDatThua();
        }
    }

    static void ChuNutTo(TMP_Text chu)
    {
        if (chu == null) return;
        chu.enableAutoSizing = true;
        chu.fontSizeMin = 24f;
        chu.fontSizeMax = 80f;
        chu.fontStyle |= FontStyles.Bold;
    }

    public void Finish()
    {
        if (clay.locked || !guide.Passed) return;   // phòng bấm khi chưa đạt
        clay.Lock();                                 // khoá dáng: không vuốt được nữa
        if (wheel != null) wheel.SetOn(false);       // tắt bàn xoay
        Finished = true;
        Debug.Log($"[Vuốt gốm] Hoàn thành phiếu {guide.OrderName} với độ giống {Mathf.RoundToInt(guide.Percent)}%");
        onFinished.Invoke();
    }

    /// <summary>
    /// Cắt phần đất dư trên đỉnh như thợ dùng dây cắt, ném cục đất thừa ra tấm bạt.
    /// Dáng đang vuốt giữ nguyên, bình chỉ thấp xuống.
    /// </summary>
    public void CatDatThua()
    {
        if (clay == null || guide == null || clay.locked || !guide.DatThua) return;
        if (wheel != null && wheel.CurrentClay != clay) return;        // đất phải đang trên bàn xoay

        float du = clay.TheTich - guide.TheTichMau;
        Vector3 dinh = clay.transform.TransformPoint(new Vector3(0f, clay.height, 0f));
        clay.CatBot(guide.TheTichMau);
        NemDatThua(dinh + Vector3.up * 0.06f, du);
        Debug.Log("[Vuốt gốm] Đã cắt đất thừa ra tấm bạt");
    }

    /// <summary>Tạo một cục đất méo, cùng vật liệu, bay ra rơi xuống tấm bạt.</summary>
    void NemDatThua(Vector3 tu, float du)
    {
        var cuc = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        cuc.name = "DatThua";
        var loc = cuc.GetComponent<MeshFilter>();
        Mesh luoi = Instantiate(loc.sharedMesh);                        // làm méo quả cầu cho giống cục đất
        var dinhLuoi = luoi.vertices;
        float p1 = Random.value * 10f, p2 = Random.value * 10f;
        for (int i = 0; i < dinhLuoi.Length; i++)
        {
            Vector3 v = dinhLuoi[i];
            float m = 1f + 0.18f * Mathf.Sin(v.x * 7f + p1) * Mathf.Cos(v.z * 6f + p2) + 0.1f * Mathf.Sin(v.y * 9f + p2);
            dinhLuoi[i] = new Vector3(v.x * m, v.y * m * 0.7f, v.z * m);  // dẹt xuống một chút
        }
        luoi.vertices = dinhLuoi;
        luoi.RecalculateNormals();
        luoi.RecalculateBounds();
        loc.sharedMesh = luoi;
        Destroy(cuc.GetComponent<Collider>());
        cuc.AddComponent<MeshCollider>().convex = true;

        // cỡ cục đất theo lượng đất cắt ra (thể tích ≈ π·du)
        float r = Mathf.Clamp(Mathf.Pow(du * 0.75f, 1f / 3f), 0.008f, 0.06f);
        cuc.transform.localScale = Vector3.one * r * 2f;
        cuc.transform.position = tu;
        var ve = cuc.GetComponent<Renderer>();
        var veDat = clay.GetComponent<Renderer>();
        if (veDat != null) ve.sharedMaterial = veDat.sharedMaterial;

        cucVang.Enqueue(cuc);
        while (cucVang.Count > toiDaCucVang) { var cu = cucVang.Dequeue(); if (cu != null) Destroy(cu); }

        var than = cuc.AddComponent<Rigidbody>();
        cuc.AddComponent<GiuKhongMat>();                                // trượt khỏi bạt thì nằm lại trên sàn
        than.mass = 0.5f;
        if (tamBat != null)
        {
            // ném theo đường vòng cung, rơi đúng giữa tấm bạt sau 0,8 giây
            var veBat = tamBat.GetComponent<Renderer>();
            Vector3 den = veBat != null ? veBat.bounds.center + Vector3.up * (veBat.bounds.extents.y + r)
                                        : tamBat.position + Vector3.up * r;
            den += new Vector3(Random.Range(-0.1f, 0.1f), 0f, Random.Range(-0.1f, 0.1f));
            float tg = 0.8f;
            than.linearVelocity = (den - cuc.transform.position) / tg - 0.5f * Physics.gravity * tg;
        }
    }

    public void ResetClay()
    {
        if (Finished) return;   // đã hoàn thành (đem đi phơi, tráng men, nung) thì không làm lại được nữa
        clay.ResetShape();
        if (guide != null) guide.MoKhoaCao();
        while (cucVang.Count > 0) { var cu = cucVang.Dequeue(); if (cu != null) Destroy(cu); }   // dọn đất văng
        Finished = false;
    }
}
