using UnityEngine;

public class ThuNghiem : MonoBehaviour
{
    void Start()
    {
        float chieuCao = 1.8f;      // biến kiểu số thực
        bool laNguoiLon = true;     // biến đúng/sai

        if (chieuCao > 1.5f)
            Debug.Log("Cao");
        else
            Debug.Log("Thấp");

        Debug.Log("Người lớn? " + laNguoiLon);
    }
}