using System.Collections.Generic;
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

    class Chu { public TextMeshPro tmp; public Vector3 coGoc; }
    readonly List<Chu> dsChu = new List<Chu>();
    readonly HashSet<TextMeshPro> daCo = new HashSet<TextMeshPro>();
    float lanTimSau;

    /// <summary>Chữ đậm + viền đen dày + bóng đen mờ phía sau.</summary>
    public static void LamDep(TMP_Text chu)
    {
        if (chu == null) return;
        chu.fontStyle |= FontStyles.Bold;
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
        if (Time.time >= lanTimSau) { TimChuMoi(); if (anChuTayCam) AnChuTayCam(); lanTimSau = Time.time + 0.5f; }
        AnTenChum();

        Camera mat = Camera.main;
        if (mat == null) return;
        Vector3 viTriMat = mat.transform.position;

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
            LamDep(tmp);
            if (chiLamDep.Contains(tmp)) continue;
            tmp.fontSize *= phongTo;
            tmp.rectTransform.sizeDelta *= phongTo;   // khung rộng theo, để chữ không bị xuống dòng nhiều hơn
            dsChu.Add(new Chu { tmp = tmp, coGoc = tmp.transform.localScale });
        }
    }
}
