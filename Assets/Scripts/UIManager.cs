using TMPro;
using UnityEngine;

public class UIManager : MonoBehaviour
{
    [Header("Finished UI")]
    public GameObject FinishedPanel;
    public TextMeshProUGUI lapTime;


    public void OpenFinishedPanel(string laptime)
    {
        FinishedPanel.SetActive(true);
        lapTime.text = "LapTime : " + laptime;
    }
    public void CloseFinishedPanel()
    {
        FinishedPanel.SetActive(false);
    }
    

}
