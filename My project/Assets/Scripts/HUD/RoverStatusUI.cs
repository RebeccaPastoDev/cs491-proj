using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class RoverStatusUI : MonoBehaviour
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

    public MissionPlanningUI missionPlanningUI;

    [Header("Optional Mission Buttons")]
    public Button resumeButton;
    public Button pauseButton;
    public Button vrResumeButton;
    public Button vrPauseButton;

    private Vector3 startingPosition;
    private Quaternion startingRotation;
    private bool startingPositionSaved;
    private RoverTelemetryMotion telemetryMotion;
    private bool playbackHeldByReset;

    void FixedUpdate()
    {
        // Capture the terrain-adjusted spawn before the first physics step.
        if (!startingPositionSaved && roverRigidbody != null && !roverRigidbody.isKinematic)
        {
            startingPosition = roverRigidbody.position;
            startingRotation = roverRigidbody.rotation;
            startingPositionSaved = true;
        }
    }

    void Start()
    {
        if (roverRigidbody != null && !roverRigidbody.isKinematic)
        {
            startingPosition = roverRigidbody.position;
            startingRotation = roverRigidbody.rotation;
            startingPositionSaved = true;
        }
        else if (roverRigidbody == null && rover != null)
        {
            startingPosition = rover.position;
            startingRotation = rover.rotation;
            startingPositionSaved = true;
        }

        if (roverRigidbody != null) telemetryMotion = roverRigidbody.GetComponent<RoverTelemetryMotion>();
        SetStatus(false);
        SetProgress("Not started");
    }

    void Update()
    {
        if (missionPlanningUI != null)
        {
            var state = missionPlanningUI.State;
            if (playbackHeldByReset && state == MissionPlanningUI.MissionState.Running)
            {
                if (telemetryMotion != null) telemetryMotion.ReleaseResetHold();
                playbackHeldByReset = false;
            }
            SetStatus(state == MissionPlanningUI.MissionState.Running);
            if (resumeButton != null) resumeButton.interactable = state == MissionPlanningUI.MissionState.Paused;
            if (pauseButton != null) pauseButton.interactable = state == MissionPlanningUI.MissionState.Running;
            if (vrResumeButton != null) vrResumeButton.interactable = state == MissionPlanningUI.MissionState.Paused;
            if (vrPauseButton != null) vrPauseButton.interactable = state == MissionPlanningUI.MissionState.Running;
            SetProgress(state == MissionPlanningUI.MissionState.Standby ? "Not started" : state.ToString());
        }
        if (rover != null)
        {
            Vector3 position = rover.position;
            string positionText =
                $"X: {position.x:F2}  Y: {position.y:F2}  Z: {position.z:F2}";
            string headingText = $"{rover.eulerAngles.y:F1}°";

            SetText(roverPosition, vrRoverPosition, positionText);
            SetText(roverHeading, vrRoverHeading, headingText);
        }

        if (roverRigidbody != null)
        {
            string speedText =
                $"{roverRigidbody.linearVelocity.magnitude:F2} m/s";

            SetText(roverSpeed, vrRoverSpeed, speedText);
        }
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

    // Retain existing Inspector OnClick bindings.
    public void StartMission() => ResumeMission();

    public void ResumeMission()
    {
        if (missionPlanningUI != null) missionPlanningUI.ResumeLocalMission();
    }

    public void PauseMission()
    {
        if (missionPlanningUI != null) missionPlanningUI.PauseLocalMission();
    }

    public void ResetMission()
    {
        if (missionPlanningUI != null) missionPlanningUI.ResetLocalMission();
        else Debug.LogWarning("[RoverStatusUI] Mission Planning UI reference missing.");

        if (telemetryMotion != null && telemetryMotion.movementMode == RoverTelemetryMotion.MovementMode.RecordedPlayback)
        {
            telemetryMotion.HoldAfterReset();
            playbackHeldByReset = true;
        }
        if (startingPositionSaved)
        {
            if (roverRigidbody != null)
            {
                if (!roverRigidbody.isKinematic)
                {
                    roverRigidbody.linearVelocity = Vector3.zero;
                    roverRigidbody.angularVelocity = Vector3.zero;
                }
                roverRigidbody.position = startingPosition;
                roverRigidbody.rotation = startingRotation;
                Physics.SyncTransforms();
            }
            else if (rover != null) rover.SetPositionAndRotation(startingPosition, startingRotation);
        }
        else Debug.LogWarning("[RoverStatusUI] Spawn not ready; position reset skipped.");
        SetStatus(false);
        SetProgress("Not started");
    }
}
