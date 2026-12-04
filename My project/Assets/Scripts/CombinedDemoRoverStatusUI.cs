
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class CombinedDemoRoverStatusUI : MonoBehaviour
{
    [Header("Desktop UI References")]
    public TMP_Text roverStatus;
    public TMP_Text roverPosition;
    public TMP_Text roverSpeed;
    public TMP_Text roverHeading;
    public Image statusDot;
    public TMP_Text missionProgress;

    [Header("VR UI References")]
    public TMP_Text vrRoverStatus;
    public TMP_Text vrRoverPosition;
    public TMP_Text vrRoverSpeed;
    public TMP_Text vrRoverHeading;
    public Image vrStatusDot;
    public TMP_Text vrMissionProgress;

    [Header("Rover References")]
    public Transform rover;
    public Rigidbody roverRigidbody;
    public MecanumRoverController roverController;

    private Vector3 startingPosition;
    private Quaternion startingRotation;
    private bool startingPositionSaved;

    void Start()
    {
        if (roverRigidbody != null)
        {
            startingPosition = roverRigidbody.position;
            startingRotation = roverRigidbody.rotation;
            startingPositionSaved = true;
        }
        else if (rover != null)
        {
            startingPosition = rover.position;
            startingRotation = rover.rotation;
            startingPositionSaved = true;
        }

        SetStatus(false);
        SetProgress("Not started");
    }

    void Update()
    {
        if (rover != null && (roverPosition != null || vrRoverPosition != null))
        {
            Vector3 position = rover.position;
            SetText(roverPosition, vrRoverPosition, $"X: {position.x:F2}  Y: {position.y:F2}  Z: {position.z:F2}");
        }

        if (rover != null && (roverHeading != null || vrRoverHeading != null))
            SetText(roverHeading, vrRoverHeading, $"{rover.eulerAngles.y:F1}°");

        if (roverRigidbody != null && (roverSpeed != null || vrRoverSpeed != null))
            SetText(roverSpeed, vrRoverSpeed, $"{roverRigidbody.linearVelocity.magnitude:F2} m/s");
    }

    void SetText(TMP_Text desktop, TMP_Text vr, string value)
    {
        if (desktop != null)
            desktop.text = value;

        if (vr != null)
            vr.text = value;
    }

    void SetStatus(bool online)
    {
        Color color = online
            ? new Color32(119, 201, 154, 255)
            : new Color32(242, 200, 121, 255);

        string status = online ? "Online" : "Standby";

        SetText(roverStatus, vrRoverStatus, status);

        if (roverStatus != null)
            roverStatus.color = color;

        if (vrRoverStatus != null)
            vrRoverStatus.color = color;

        if (statusDot != null)
            statusDot.color = color;

        if (vrStatusDot != null)
            vrStatusDot.color = color;
    }

    public void SetProgress(string value)
    {
        SetText(missionProgress, vrMissionProgress, value);
    }

    public void StartMission()
    {
        var demo = FindFirstObjectByType<LunarGraphAStarDemo>();
        if (demo != null) { demo.ResumePlayback(); return; }
        SetStatus(true);
        SetProgress("In progress");
    }

    public void PauseMission()
    {
        var demo = FindFirstObjectByType<LunarGraphAStarDemo>();
        if (demo != null) { demo.PausePlayback(); return; }
        SetStatus(false);
        SetProgress("Paused");
    }

    public void ResetMission()
    {
        var demo = FindFirstObjectByType<LunarGraphAStarDemo>();
        if (demo != null) { demo.ResetPlayback(); return; }
        if (roverRigidbody != null)
        {
            roverRigidbody.linearVelocity = Vector3.zero;
            roverRigidbody.angularVelocity = Vector3.zero;
        }

        if (startingPositionSaved)
        {
            if (roverRigidbody != null)
            {
                roverRigidbody.position = startingPosition;
                roverRigidbody.rotation = startingRotation;
            }
            else if (rover != null)
            {
                rover.SetPositionAndRotation(
                    startingPosition,
                    startingRotation
                );
            }
        }

        SetStatus(false);
        SetProgress("Not started");
    }
}
