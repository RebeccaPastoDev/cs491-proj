using UnityEngine;
using UnityEngine.UI;
using TMPro;
public class RoverStatusUI : MonoBehaviour
{
    public MissionController controller;
    public TMP_Text roverStatus;
    public Image statusDot;
    public Button resumeButton, pauseButton;
    void LateUpdate()
    {
        if (controller == null) return;
        bool running = controller.State == MissionController.MissionState.Running;
        Color color = running ? new Color32(119, 201, 154, 255) : new Color32(242, 200, 121, 255);
        if (roverStatus != null) { roverStatus.text = running ? "Online" : "Standby"; roverStatus.color = color; }
        if (statusDot != null) statusDot.color = color;
        if (resumeButton != null) resumeButton.interactable = controller.State == MissionController.MissionState.Paused;
        if (pauseButton != null) pauseButton.interactable = running;
    }
    public void StartMission() => ResumeMission();
    public void ResumeMission() => controller?.ResumeLocalMission();
    public void PauseMission() => controller?.PauseLocalMission();
    public void ResetMission() => controller?.ResetLocalMission();
}
