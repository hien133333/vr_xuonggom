using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Biết người chơi đang dùng gì: KÍNH VR thật hay TRÌNH MÔ PHỎNG trên máy tính.
///  - Trình mô phỏng XR Interaction Simulator tạo kính / tay cầm giả, tên có chữ "XRSimulated".
///  - Đeo kính thật (Quest Link hoặc chạy thẳng trên kính) thì có kính thật (XRHMD) mà không có thiết bị giả.
/// Các bảng hướng dẫn dùng ThietBi.HienPhim để quyết định ghi tên PHÍM hay tên NÚT TAY CẦM.
/// Không cần gắn vào đâu.
/// </summary>
public static class ThietBi
{
    static float lanKiemSau = -1f;
    static bool deoKinh, coMoPhong, daBao;
    static string baoCu = "";

    /// <summary>Đang đeo kính VR thật.</summary>
    public static bool DeoKinh { get { KiemTra(); return deoKinh; } }

    /// <summary>Nên ghi hướng dẫn theo phím bàn phím (không đeo kính).</summary>
    public static bool HienPhim => !DeoKinh;

    static void KiemTra()
    {
        if (Time.unscaledTime < lanKiemSau) return;
        lanKiemSau = Time.unscaledTime + 1f;
        bool gia = false, kinh = false;
        foreach (var t in InputSystem.devices)           // danh sách thiết bị (kiểu ReadOnlyArray, không bao giờ null)
            {
                if (t == null) continue;
                string ten = (t.name ?? "") + " " + (t.layout ?? "");
                if (ten.Contains("XRSimulated") || ten.Contains("Simulated")) gia = true;
                else if (t is UnityEngine.InputSystem.XR.XRHMD) kinh = true;
            }
        coMoPhong = gia;
        deoKinh = kinh && !gia;
        string bao = deoKinh ? "KÍNH VR" : gia ? "TRÌNH MÔ PHỎNG" : "MÁY TÍNH (chưa thấy kính)";
        if (!daBao || bao != baoCu)
        {
            daBao = true; baoCu = bao;
            Debug.Log("[Hướng dẫn] Đang chạy bằng: " + bao + (deoKinh ? " → chữ hướng dẫn ghi nút tay cầm" : " → chữ hướng dẫn ghi phím"));
        }
    }
}
