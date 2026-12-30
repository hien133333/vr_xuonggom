using System.Collections.Generic;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;

/// <summary>
/// Làm cho MỌI dòng chữ nổi trong xưởng (chữ 3D TextMeshPro) dễ đọc khi đeo kính:
///  - chữ đậm, viền đen dày, có bóng đen phía sau: đọc được trên nền trời sáng, tường gạch, sàn;
///  - chữ to hơn;
///  - đứng xa thì chữ tự phóng to, đứng gần thì thu lại, nên nhìn lúc nào cũng vừa mắt;
///  - luôn quay thẳng về phía mắt (cả khi ngồi cúi nhìn xuống hay ngẩng lên).
/// Không cần gắn tay: NoiLuong tự thêm script này khi bắt đầu chơi.
/// Không làm thay đổi chữ trên Canvas (nút bấm) vì đó là chữ giao diện, không phải chữ 3D.
/// </summary>
[DefaultExecutionOrder(1000)]   // chạy sau các script khác, để hướng quay của chữ do script này quyết định
public class ChuDeDoc : MonoBehaviour
{
    [Tooltip("Phóng to cỡ chữ so với lúc tạo")]
    public float phongTo = 1f;
    [Tooltip("Đứng cách chữ bao nhiêu mét thì chữ giữ đúng cỡ. Xa hơn thì phóng to, gần hơn thì thu nhỏ: mọi dòng chữ nhìn cùng một cỡ")]
    public float khoangCachChuan = 4f;
    [Tooltip("Nhỏ nhất / lớn nhất bao nhiêu lần so với cỡ chuẩn")]
    public Vector2 gioiHanCo = new Vector2(0.15f, 2f);

    /// <summary>Chữ mà script khác tự lo vị trí và cỡ (ví dụ bảng điểm cạnh bàn xoay). Chỉ làm đẹp, không đổi cỡ, không xoay.</summary>
    public static readonly HashSet<TMP_Text> chiLamDep = new HashSet<TMP_Text>();
    /// <summary>Chữ tự lo màu riêng (bảng thành tích): không ép về màu trắng.</summary>
    public static readonly HashSet<TMP_Text> giuMau = new HashSet<TMP_Text>();
    /// <summary>Chữ không xét chồng chéo (hướng dẫn dưới chân).</summary>
    public static readonly HashSet<TMP_Text> boQuaChongCheo = new HashSet<TMP_Text>();
    /// <summary>Chữ luôn ưu tiên hiện khi chồng lên chữ khác (bảng thành tích).</summary>
    public static readonly HashSet<TMP_Text> uuTien = new HashSet<TMP_Text>();

    [Tooltip("Ép mọi dòng chữ về một màu trắng (giữ nguyên màu xanh / đỏ / cam của chữ báo ĐẠT, QUÁ NÓNG...)")]
    public bool motMauTrang = true;
    [Tooltip("Hai bảng chữ chồng lên nhau trong tầm nhìn thì chỉ hiện bảng gần hơn")]
    public bool chongChongCheo = true;

    // ---------- font chữ đẹp: Be Vietnam Pro (Assets/Resources/Font) ----------
    static TMP_FontAsset fontThuong, fontDam;
    static bool daNapFont;
    /// <summary>Font Be Vietnam Pro (dam = ExtraBold cho tiêu đề). Không có tệp font thì trả về null (giữ font cũ).</summary>
    public static TMP_FontAsset FontDep(bool dam = false)
    {
        if (!daNapFont)
        {
            daNapFont = true;
            fontThuong = TaoFont("Font/BeVietnamPro-SemiBold");
            fontDam = TaoFont("Font/BeVietnamPro-ExtraBold");
            if (fontThuong == null) Debug.LogWarning("[Chữ] Không thấy font Be Vietnam Pro trong Assets/Resources/Font, dùng font mặc định");
        }
        return dam && fontDam != null ? fontDam : fontThuong;
    }

    static TMP_FontAsset TaoFont(string duongDan)
    {
        var f = Resources.Load<Font>(duongDan);
        if (f == null) return null;
        var fa = TMP_FontAsset.CreateFontAsset(f);
        if (fa == null) return null;
        var macDinh = TMP_Settings.defaultFontAsset;                         // ký hiệu font mới không có (→ ✓ ...) thì mượn font mặc định
        if (macDinh != null)
        {
            if (fa.fallbackFontAssetTable == null) fa.fallbackFontAssetTable = new List<TMP_FontAsset>();
            fa.fallbackFontAssetTable.Add(macDinh);
        }
        return fa;
    }

    /// <summary>Đổi sang font đẹp, giữ nguyên chế độ vẽ đè (overlay).</summary>
    public static void DoiFont(TMP_Text chu, bool dam = false)
    {
        var f = FontDep(dam);
        if (chu == null || f == null || chu.font == f) return;
        bool veDe = chu.isOverlay;
        chu.font = f;
        chu.isOverlay = veDe;
    }

    // ---------- một màu trắng, giữ màu chữ trạng thái ----------
    static readonly HashSet<string> MauTrangThai = new HashSet<string> { "7CF08A", "FF8080", "F0A030", "FF6060", "FF9A5A", "5BE36B", "E04848" };
    static readonly Regex TheMau = new Regex(@"<color=#([0-9A-Fa-f]{6})(?:[0-9A-Fa-f]{2})?>(.*?)</color>", RegexOptions.Singleline);

    /// <summary>Bỏ các thẻ màu trang trí (xám, vàng...), chỉ giữ màu xanh / đỏ / cam báo trạng thái.</summary>
    public static string BoMauTrangTri(string s)
    {
        if (string.IsNullOrEmpty(s) || s.IndexOf("<color", System.StringComparison.Ordinal) < 0) return s;
        return TheMau.Replace(s, m => MauTrangThai.Contains(m.Groups[1].Value.ToUpperInvariant()) ? m.Value : m.Groups[2].Value);
    }

    class Chu { public TextMeshPro tmp; public Vector3 coGoc; }
    readonly List<Chu> dsChu = new List<Chu>();
    readonly List<TextMeshPro> tatCa = new List<TextMeshPro>();                // mọi chữ 3D, kể cả bảng tự lo vị trí
    readonly HashSet<TextMeshPro> daCo = new HashSet<TextMeshPro>();
    float lanTimSau;

    /// <summary>Chữ đậm + viền đen dày + bóng đen mờ phía sau.</summary>
    public static void LamDep(TMP_Text chu)
    {
        if (chu == null) return;
        DoiFont(chu);
        if (FontDep() != null) chu.fontStyle &= ~FontStyles.Bold;     // Be Vietnam SemiBold đã đậm sẵn
        else chu.fontStyle |= FontStyles.Bold;
        Material son = chu.fontMaterial;          // vật liệu riêng của dòng chữ này
        son.EnableKeyword("OUTLINE_ON");
        son.SetColor("_OutlineColor", Color.black);
        son.SetFloat("_OutlineWidth", 0.3f);
        son.SetFloat("_FaceDilate", 0.25f);
        son.EnableKeyword("UNDERLAY_ON");
        son.SetColor("_UnderlayColor", new Color(0f, 0f, 0f, 0.85f));
        son.SetFloat("_UnderlayDilate", 0.6f);
        son.SetFloat("_UnderlaySoftness", 0.6f);
        son.SetFloat("_UnderlayOffsetX", 0f);
        son.SetFloat("_UnderlayOffsetY", 0f);
    }

    [Tooltip("Ẩn các chữ chú thích nút trên tay cầm (Move, Grab, UI Press, Turn...)")]
    public bool anChuTayCam = true;
    static readonly HashSet<string> ChuTayCam = new HashSet<string> { "Move", "Grab", "UI Press", "Turn", "Blink", "Teleport", "Select", "Activate", "Snap Turn", "Menu", "Poke", "UI Scroll" };

    /// <summary>Tự chạy khi vào game, kể cả khi chưa có NoiLuong: chỉ cần có file này trong project.</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void TuBatDau()
    {
        if (FindAnyObjectByType<ChuDeDoc>() == null) new GameObject("ChuDeDoc").AddComponent<ChuDeDoc>();
    }

    void LateUpdate()
    {
        if (Time.time >= lanTimSau) { TimChuMoi(); DoiFontNut(); if (anChuTayCam) AnChuTayCam(); lanTimSau = Time.time + 0.5f; }
        LamTrang();
        AnTenChum();

        Camera mat = Camera.main;
        if (mat == null) return;
        Vector3 viTriMat = mat.transform.position;

        if (chongChongCheo) ChongChongCheo(mat);
        for (int i = dsChu.Count - 1; i >= 0; i--)
        {
            var c = dsChu[i];
            if (c.tmp == null) { dsChu.RemoveAt(i); continue; }
            if (!c.tmp.isActiveAndEnabled || chiLamDep.Contains(c.tmp)) continue;

            Transform t = c.tmp.transform;
            Vector3 nhin = t.position - viTriMat;
            float xa = nhin.magnitude;
            if (xa < 0.05f) continue;
            float he = Mathf.Clamp(xa / khoangCachChuan, gioiHanCo.x, gioiHanCo.y);
            t.localScale = c.coGoc * he;
            t.rotation = Quaternion.LookRotation(nhin);
        }
    }

    readonly HashSet<TMP_Text> daDoiFontNut = new HashSet<TMP_Text>();
    /// <summary>Chữ trên nút bấm (Hoàn thành, Làm lại...) cũng dùng font đẹp.</summary>
    void DoiFontNut()
    {
        if (FontDep() == null) return;
        foreach (var t in FindObjectsByType<TextMeshProUGUI>(FindObjectsSortMode.None))
            if (t != null && daDoiFontNut.Add(t)) { DoiFont(t); t.fontStyle &= ~FontStyles.Bold; }
    }

    void LamTrang()
    {
        if (!motMauTrang) return;
        for (int i = tatCa.Count - 1; i >= 0; i--)
        {
            var t = tatCa[i];
            if (t == null) { tatCa.RemoveAt(i); continue; }
            if (giuMau.Contains(t)) continue;
            if (t.text != null && t.text.Length <= 3) continue;                    // số vòng 1..8: giữ màu đỏ / xanh / trắng của vòng
            if (t.color != Color.white) t.color = Color.white;
            string sach = BoMauTrangTri(t.text);
            if (!ReferenceEquals(sach, t.text) && sach != t.text) t.text = sach;
        }
    }

    // ---------- không cho các bảng chữ chồng lên nhau ----------
    readonly List<Renderer> daAn = new List<Renderer>();
    readonly List<Rect> daNhan = new List<Rect>();
    readonly List<TextMeshPro> ungVien = new List<TextMeshPro>();

    static void BatTat(TextMeshPro t, bool hien, List<Renderer> ghi)
    {
        foreach (var r in t.GetComponentsInChildren<Renderer>())
        {
            if (r.transform != t.transform && !r.name.StartsWith("Nen")) continue;   // chỉ chữ và nền của chính bảng đó
            if (r.enabled == hien) continue;
            r.enabled = hien;
            if (!hien) ghi.Add(r);
        }
    }

    void ChongChongCheo(Camera mat)
    {
        foreach (var r in daAn) if (r != null) r.enabled = true;                // khung hình trước ẩn gì thì bật lại rồi xét lại từ đầu
        daAn.Clear();
        ungVien.Clear();
        foreach (var t in tatCa)
        {
            if (t == null || !t.isActiveAndEnabled || boQuaChongCheo.Contains(t)) continue;
            if (string.IsNullOrEmpty(t.text) || t.text.Length <= 3) continue;       // số vòng, nhãn ngắn: bỏ qua
            ungVien.Add(t);
        }
        Vector3 m = mat.transform.position;
        ungVien.Sort((a, b) =>
        {
            int ua = (uuTien.Contains(a) ? 2 : 0) + (a.isOverlay ? 1 : 0), ub = (uuTien.Contains(b) ? 2 : 0) + (b.isOverlay ? 1 : 0);
            if (ua != ub) return ub.CompareTo(ua);
            return (a.transform.position - m).sqrMagnitude.CompareTo((b.transform.position - m).sqrMagnitude);
        });
        daNhan.Clear();
        foreach (var t in ungVien)
        {
            if (!KhungTrenManHinh(t, mat, out Rect k)) continue;
            if (uuTien.Contains(t)) { daNhan.Add(k); continue; }                 // bảng ưu tiên: luôn hiện, các chữ khác nhường
            bool chong = false;
            foreach (var d in daNhan)
            {
                float rong = Mathf.Min(k.xMax, d.xMax) - Mathf.Max(k.xMin, d.xMin);
                float cao = Mathf.Min(k.yMax, d.yMax) - Mathf.Max(k.yMin, d.yMin);
                if (rong > 0f && cao > 0f && rong * cao > 0.15f * Mathf.Min(k.width * k.height, d.width * d.height)) { chong = true; break; }
            }
            if (chong) BatTat(t, false, daAn);
            else daNhan.Add(k);
        }
    }

    /// <summary>Khung chữ trên màn hình (0..1). Sai nếu chữ ở sau lưng người chơi.</summary>
    static bool KhungTrenManHinh(TextMeshPro t, Camera mat, out Rect k)
    {
        k = default;
        Bounds b = t.textBounds;
        if (b.size.sqrMagnitude < 1e-8f) return false;
        Vector2 nho = new Vector2(float.MaxValue, float.MaxValue), lon = new Vector2(float.MinValue, float.MinValue);
        for (int i = 0; i < 4; i++)
        {
            Vector3 g = new Vector3(i % 2 == 0 ? b.min.x : b.max.x, i < 2 ? b.min.y : b.max.y, b.center.z);
            Vector3 v = mat.WorldToViewportPoint(t.transform.TransformPoint(g));
            if (v.z <= 0.05f) return false;
            nho = Vector2.Min(nho, v); lon = Vector2.Max(lon, v);
        }
        k = Rect.MinMaxRect(nho.x, nho.y, lon.x, lon.y);
        return k.xMax > 0f && k.xMin < 1f && k.yMax > 0f && k.yMin < 1f;
    }

    /// <summary>Tắt các chú thích nút trên tay cầm: tìm dòng chữ đúng tên nút, tắt cả khung chú thích chứa nó.</summary>
    static void AnChuTayCam()
    {
        foreach (var chu in FindObjectsByType<TMP_Text>(FindObjectsSortMode.None))
        {
            if (chu == null || !ChuTayCam.Contains(chu.text.Trim())) continue;
            Transform khung = chu.transform;
            var canvas = chu.GetComponentInParent<Canvas>();
            if (canvas != null) khung = canvas.transform;
            for (Transform t = khung; t != null; t = t.parent)              // khung chú thích (Callout / Tooltip) nếu có
                if (t.name.Contains("Callout") || t.name.Contains("Tooltip")) { khung = t; break; }
            khung.gameObject.SetActive(false);
        }
    }

    /// <summary>Tên 3 chum men (Men trắng / ngọc / nâu) chỉ hiện khi tới bước tráng men, đỡ chồng chữ lúc khác.</summary>
    void AnTenChum()
    {
        bool denBuocMen = GameObject.Find("ChuChumMen") != null;
        foreach (var c in dsChu)
            if (c.tmp != null && c.tmp.name.StartsWith("TenChum") && c.tmp.gameObject.activeSelf != denBuocMen)
                c.tmp.gameObject.SetActive(denBuocMen);
    }

    void TimChuMoi()
    {
        foreach (var tmp in FindObjectsByType<TextMeshPro>(FindObjectsSortMode.None))
        {
            if (daCo.Contains(tmp)) continue;
            daCo.Add(tmp);
            tatCa.Add(tmp);
            if (!giuMau.Contains(tmp)) LamDep(tmp);
            if (chiLamDep.Contains(tmp)) continue;
            tmp.fontSize *= phongTo;
            tmp.rectTransform.sizeDelta *= phongTo;   // khung rộng theo, để chữ không bị xuống dòng nhiều hơn
            dsChu.Add(new Chu { tmp = tmp, coGoc = tmp.transform.localScale });
        }
    }
}
