using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Bảng thành tích hiện ra khi người chơi làm xong chiếc bình (sau khi nung).
/// Khung tối viền vàng, tiêu đề lớn, 3 ngôi sao, từng dòng thành tích và danh hiệu; hiện dần lên có hiệu ứng.
/// Bảng nổi trước mặt người chơi, vẽ đè lên mọi thứ, quay đầu đi xa thì bảng nhẹ nhàng trôi theo.
/// Dùng: BangThanhTich.Hien(tieuDe, phuDe, soSao, cacDong, danhHieu)
/// </summary>
public class BangThanhTich : MonoBehaviour
{
    public struct Dong { public string nhan, giaTri; public Color mau; }

    static readonly Color Vang = new Color(0.93f, 0.76f, 0.38f);
    static readonly Color VangNhat = new Color(1f, 0.9f, 0.62f);
    static readonly Color Kem = new Color(0.96f, 0.93f, 0.86f);
    static readonly Color Nau = new Color(0.07f, 0.05f, 0.04f, 0.98f);
    static readonly Color NenDong = new Color(0.17f, 0.125f, 0.095f, 1f);
    static readonly Color ChuNhan = new Color(0.84f, 0.78f, 0.68f, 1f);

    const float Rong = 0.9f, Cao = 1.04f;      // cỡ bảng (mét), đặt cách mắt khoảng 1 m
    public float cachMat = 1.05f;

    readonly List<Transform> sao = new List<Transform>();
    int soSao;
    float hienLuc;
    Transform khung;

    public static BangThanhTich Hien(string tieuDe, string phuDe, int soSao, Dong[] dong, string danhHieu)
    {
        foreach (var cu in FindObjectsByType<BangThanhTich>(FindObjectsSortMode.None)) Destroy(cu.gameObject);
        var go = new GameObject("BangThanhTich");
        var b = go.AddComponent<BangThanhTich>();
        b.Dung(tieuDe, phuDe, Mathf.Clamp(soSao, 0, 3), dong, danhHieu);
        return b;
    }

    // ---------- dựng bảng ----------
    void Dung(string tieuDe, string phuDe, int nSao, Dong[] dong, string danhHieu)
    {
        soSao = nSao;
        khung = new GameObject("Khung").transform;
        khung.SetParent(transform, false);

        Tam("Nen", Vector3.zero, new Vector2(Rong, Cao), Nau, 3990);
        // viền vàng đôi
        Vien(Rong, Cao, 0.008f, Vang, 0f);
        Vien(Rong - 0.04f, Cao - 0.04f, 0.003f, new Color(Vang.r, Vang.g, Vang.b, 0.6f), 0f);
        // dải trang trí dưới tiêu đề
        float y = Cao / 2f - 0.1f;
        Chu("TieuDe", tieuDe, new Vector3(0f, y, 0f), 0.08f, VangNhat, true, Rong - 0.1f);
        y -= 0.08f;
        var phu = Chu("PhuDe", phuDe, new Vector3(0f, y, 0f), 0.026f, Kem, false, Rong - 0.14f);
        phu.rectTransform.sizeDelta = new Vector2(Rong - 0.14f, 0.026f * 3.4f);           // tên hiện vật dài: cho xuống 2 dòng
        y -= 0.065f;
        Tam("GachVang", new Vector3(0f, y, 0f), new Vector2(Rong * 0.5f, 0.004f), Vang, 3991);
        Tam("ThoiTrai", new Vector3(-Rong * 0.25f - 0.012f, y, 0f), new Vector2(0.012f, 0.012f), Vang, 3991, 45f);
        Tam("ThoiPhai", new Vector3(Rong * 0.25f + 0.012f, y, 0f), new Vector2(0.012f, 0.012f), Vang, 3991, 45f);

        // 3 ngôi sao
        y -= 0.085f;
        for (int i = 0; i < 3; i++)
        {
            var s = Sao(new Vector3((i - 1) * 0.12f, y + (i == 1 ? 0.012f : 0f), 0f), i == 1 ? 0.05f : 0.042f, i < nSao);
            sao.Add(s);
            s.localScale = Vector3.zero;
        }

        // các dòng thành tích: nền nâu đặc, nhãn bên trái, giá trị bên phải
        y -= 0.105f;
        float rongDong = Rong - 0.12f;
        foreach (var d in dong)
        {
            Tam("DongNen", new Vector3(0f, y, 0f), new Vector2(rongDong, 0.058f), NenDong, 3991);
            var nhan = Chu("Nhan", d.nhan, new Vector3(-rongDong / 2f + 0.025f, y, 0f), 0.03f, ChuNhan, false, 0.3f);
            nhan.rectTransform.pivot = new Vector2(0f, 0.5f);
            nhan.alignment = TextAlignmentOptions.MidlineLeft;
            var gt = Chu("GiaTri", d.giaTri, new Vector3(rongDong / 2f - 0.025f, y, 0f), 0.034f, d.mau.a > 0f ? d.mau : Color.white, false, 0.46f);
            gt.rectTransform.pivot = new Vector2(1f, 0.5f);
            gt.alignment = TextAlignmentOptions.MidlineRight;
            gt.textWrappingMode = TextWrappingModes.NoWrap;
            gt.enableAutoSizing = true; gt.fontSizeMax = 0.34f; gt.fontSizeMin = 0.2f;     // giá trị dài thì tự thu nhỏ, không tràn khung
            y -= 0.07f;
        }

        // danh hiệu
        y -= 0.02f;
        Chu("NhanDanhHieu", "DANH HIỆU", new Vector3(0f, y, 0f), 0.024f, ChuNhan, false, 0.5f).characterSpacing = 12f;
        y -= 0.065f;
        Tam("NenDanhHieu", new Vector3(0f, y, 0f), new Vector2(0.54f, 0.09f), new Color(0.3f, 0.22f, 0.1f, 1f), 3991);
        Vien(0.54f, 0.09f, 0.003f, Vang, y);
        var dh = Chu("DanhHieu", danhHieu, new Vector3(0f, y, 0f), 0.052f, VangNhat, true, 0.52f);
        dh.characterSpacing = 4f;
        dh.textWrappingMode = TextWrappingModes.NoWrap;

        Chu("Cuoi", "Cảm ơn bạn đã trải nghiệm xưởng gốm Bát Tràng", new Vector3(0f, -Cao / 2f + 0.045f, 0f), 0.021f, ChuNhan, false, Rong - 0.1f);

        Camera mat = Camera.main;
        if (mat != null) { transform.position = Dich(mat); transform.rotation = Quaternion.LookRotation(transform.position - mat.transform.position); }
        khung.localScale = Vector3.one * 0.6f;
        hienLuc = Time.time;
        StartCoroutine(HienDan());
    }

    IEnumerator HienDan()
    {
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.45f)
        {
            float k = 1f - Mathf.Pow(1f - t, 3f);
            khung.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, k);
            yield return null;
        }
        khung.localScale = Vector3.one;
        for (int i = 0; i < sao.Count; i++)
        {
            yield return new WaitForSeconds(0.22f);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.28f)
            {
                float k = t < 0.7f ? t / 0.7f * 1.25f : Mathf.Lerp(1.25f, 1f, (t - 0.7f) / 0.3f);   // nảy nhẹ
                sao[i].localScale = Vector3.one * k;
                yield return null;
            }
            sao[i].localScale = Vector3.one;
        }
    }

    Vector3 Dich(Camera mat)
    {
        Vector3 truoc = mat.transform.forward; truoc.y = 0f;
        if (truoc.sqrMagnitude < 0.01f) truoc = mat.transform.up;
        truoc.Normalize();
        return mat.transform.position + truoc * cachMat + Vector3.down * 0.08f;
    }

    void LateUpdate()
    {
        Camera mat = Camera.main;
        if (mat == null) return;
        Vector3 den = Dich(mat);
        Vector3 toi = transform.position - mat.transform.position, moi = den - mat.transform.position;
        toi.y = moi.y = 0f;
        if (Vector3.Angle(toi, moi) > 30f || Mathf.Abs(toi.magnitude - cachMat) > 0.5f)          // quay đầu đi xa thì bảng trôi theo
            transform.position = Vector3.Lerp(transform.position, den, 1f - Mathf.Exp(-3f * Time.deltaTime));
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(transform.position - mat.transform.position), 1f - Mathf.Exp(-8f * Time.deltaTime));
        if (sao.Count == 3)                                                                          // sao sáng lấp lánh nhẹ
            for (int i = 0; i < soSao; i++)
                sao[i].localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin((Time.time - hienLuc) * 1.6f + i) * 6f);
    }

    // ---------- các mảnh ghép ----------
    static Material VatLieu(Color mau, int hang)
    {
        var sh = Shader.Find("UI/Default");
        if (sh == null) sh = Shader.Find("Universal Render Pipeline/Unlit");
        var m = new Material(sh);
        m.SetFloat("unity_GUIZTestMode", (float)UnityEngine.Rendering.CompareFunction.Always);      // vẽ đè lên mọi vật
        m.color = mau;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", mau);
        m.renderQueue = hang;
        return m;
    }

    Transform Tam(string ten, Vector3 cho, Vector2 co, Color mau, int hang, float xoay = 0f)
    {
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        q.name = ten;
        Destroy(q.GetComponent<Collider>());
        var r = q.GetComponent<Renderer>();
        r.sharedMaterial = VatLieu(mau, hang);
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        q.transform.SetParent(khung, false);
        q.transform.localPosition = cho + new Vector3(0f, 0f, 0.004f - (hang - 3990) * 0.001f);
        q.transform.localRotation = Quaternion.Euler(0f, 0f, xoay);
        q.transform.localScale = new Vector3(co.x, co.y, 1f);
        return q.transform;
    }

    void Vien(float rong, float cao, float day, Color mau, float y)
    {
        Tam("Vien", new Vector3(0f, y + cao / 2f, 0f), new Vector2(rong, day), mau, 3992);
        Tam("Vien", new Vector3(0f, y - cao / 2f, 0f), new Vector2(rong, day), mau, 3992);
        Tam("Vien", new Vector3(-rong / 2f, y, 0f), new Vector2(day, cao), mau, 3992);
        Tam("Vien", new Vector3(rong / 2f, y, 0f), new Vector2(day, cao), mau, 3992);
    }

    TextMeshPro Chu(string ten, string noiDung, Vector3 cho, float co, Color mau, bool dam, float rong)
    {
        var go = new GameObject(ten);
        go.transform.SetParent(khung, false);
        go.transform.localPosition = cho;
        var t = go.AddComponent<TextMeshPro>();
        ChuDeDoc.chiLamDep.Add(t); ChuDeDoc.giuMau.Add(t); ChuDeDoc.uuTien.Add(t);
        ChuDeDoc.DoiFont(t, dam);
        t.fontStyle = ChuDeDoc.FontDep() == null && dam ? FontStyles.Bold : FontStyles.Normal;
        t.text = noiDung;
        t.fontSize = co * 10f;                      // TextMeshPro: cỡ 1 ≈ 0,1 m
        t.color = mau;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.rectTransform.sizeDelta = new Vector2(rong, co * 2.4f);
        t.isOverlay = true;
        Material son = t.fontMaterial;                                                             // viền mảnh cho chữ nét, không nhòe
        son.EnableKeyword("OUTLINE_ON");
        son.SetColor("_OutlineColor", new Color(0f, 0f, 0f, 0.9f));
        son.SetFloat("_OutlineWidth", 0.12f);
        return t;
    }

    /// <summary>Ngôi sao 5 cánh dựng bằng lưới tam giác: sáng vàng nếu đạt, xám mờ nếu chưa.</summary>
    Transform Sao(Vector3 cho, float banKinh, bool sang)
    {
        var go = new GameObject("Sao");
        go.transform.SetParent(khung, false);
        go.transform.localPosition = cho + new Vector3(0f, 0f, -0.004f);
        var v = new Vector3[11]; var tri = new int[30];
        v[0] = Vector3.zero;
        for (int i = 0; i < 10; i++)
        {
            float a = Mathf.PI / 2f + i * Mathf.PI / 5f, r = i % 2 == 0 ? banKinh : banKinh * 0.42f;
            v[i + 1] = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f);
        }
        for (int i = 0; i < 10; i++) { tri[i * 3] = 0; tri[i * 3 + 1] = 1 + (i + 1) % 10; tri[i * 3 + 2] = 1 + i; }
        var m = new Mesh { vertices = v, triangles = tri };
        m.RecalculateBounds();
        go.AddComponent<MeshFilter>().sharedMesh = m;
        var r2 = go.AddComponent<MeshRenderer>();
        r2.sharedMaterial = VatLieu(sang ? new Color(1f, 0.8f, 0.3f) : new Color(1f, 1f, 1f, 0.14f), 3993);
        r2.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go.transform;
    }
}
