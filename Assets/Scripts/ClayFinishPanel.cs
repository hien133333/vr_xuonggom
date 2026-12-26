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

    [Header("Khi bấm Hoàn thành (dùng để mở trạm vẽ men sau này)")]
    public UnityEvent onFinished;

    /// <summary>true sau khi đã bấm Hoàn thành.</summary>
    public bool Finished { get; private set; }

    void Start()
    {
        if (finishButton != null) finishButton.onClick.AddListener(Finish);
        if (resetButton != null) resetButton.onClick.AddListener(ResetClay);
    }

    void Update()
    {
        if (clay == null || guide == null) return;

        bool canFinish = guide.Passed && !clay.locked;

        // Nút sáng / mờ và chữ trên nút đổi theo trạng thái
        if (finishButton != null) finishButton.interactable = canFinish;
        if (finishLabel != null)
        {
            if (clay.locked) finishLabel.text = "Đã xong";
            else if (canFinish) finishLabel.text = "Hoàn thành";
            else finishLabel.text = $"Cần đạt {Mathf.RoundToInt(guide.passPercent)}%";
        }

        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb[finishKey].wasPressedThisFrame && canFinish) Finish();
            if (kb[resetKey].wasPressedThisFrame) ResetClay();
        }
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

    public void ResetClay()
    {
        clay.ResetShape();
        Finished = false;
    }
}
