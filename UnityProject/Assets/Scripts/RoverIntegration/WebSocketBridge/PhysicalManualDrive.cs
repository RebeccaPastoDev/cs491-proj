using UnityEngine;
using System;
using System.Threading.Tasks;

public class PhysicalManualDrive : MonoBehaviour
{
    public UnityBridgeClient bridge;

    [Range(0.01f, 0.05f)]
    public float linearSpeed = 0.05f;

    [Range(0.01f, 0.15f)]
    public float angularSpeed = 0.15f;

    public bool authorized = false;
    public string controlStatus = "Disarmed";

    private float nextSendTime;
    private bool sending;
    private bool authorizationPending;
    private float authorizationDeadline;
    private bool stopPending;
    private bool resetPending;
    private bool disarmPending;

    [Serializable]
    private class ControlMessage
    {
        public string type;
        public string action;
        public float linear;
        public float angular;
    }

    [Serializable]
    private class ControlAck
    {
        public string type;
        public string action;
        public bool accepted;
        public string message;
        public string error;
    }

    private void OnEnable()
    {
        authorized = false;

        if (bridge != null)
            bridge.OnControlAcknowledgment += HandleAck;
    }

    private void OnDisable()
    {
        authorized = false;
        authorizationPending = false;

        if (bridge != null)
        {
            bridge.OnControlAcknowledgment -= HandleAck;
            _ = SendAction("disarm");
        }
    }

    private void HandleAck(string json)
    {
        ControlAck ack = JsonUtility.FromJson<ControlAck>(json);

        if (ack.action == "authorize_manual")
        {
            authorized = authorizationPending && ack.accepted
                && Application.isFocused && !stopPending
                && !disarmPending;

            authorizationPending = false;

            if (!authorized && ack.accepted)
                disarmPending = true;

            controlStatus = authorized ? "Authorized" : "Disarmed";
        }
        else if (!ack.accepted)
        {
            authorized = false;
            controlStatus = "Rejected: " + ack.error;
        }
        else if (ack.action == "stop")
        {
            authorized = false;
            controlStatus = "STOP LATCHED";
        }
        else if (ack.action == "reset_stop" ||
                 ack.action == "disarm")
        {
            authorized = false;
            controlStatus = "Disarmed";
        }
    }

    private async void Update()
    {
        if (bridge == null || !bridge.isConnected ||
            !bridge.TelemetryActive)
        {
            authorized = false;
            authorizationPending = false;
            disarmPending = true;
            controlStatus = "Connection or telemetry unavailable";
            return;
        }

        if (Input.GetKeyDown(KeyCode.Space))
        {
            authorized = false;
            authorizationPending = false;
            stopPending = true;
        }

        if (Input.GetKeyDown(KeyCode.T))
        {
            authorized = false;
            authorizationPending = false;
            disarmPending = true;
        }

        if (Input.GetKeyDown(KeyCode.R))
        {
            authorized = false;
            authorizationPending = false;
            resetPending = true;
        }

        if (authorizationPending &&
            Time.unscaledTime > authorizationDeadline)
        {
            authorizationPending = false;
            authorized = false;
            disarmPending = true;
        }

        if (sending)
            return;

        if (stopPending)
        {
            stopPending = false;
            resetPending = false;
            await SendAction("stop");
            return;
        }

        if (disarmPending)
        {
            disarmPending = false;
            await SendAction("disarm");
            return;
        }

        if (!Application.isFocused)
            return;

        if (resetPending)
        {
            resetPending = false;
            await SendAction("reset_stop");
            return;
        }

        if (Input.GetKeyDown(KeyCode.F) &&
            !authorized && !authorizationPending)
        {
            authorizationPending = true;
            authorizationDeadline = Time.unscaledTime + 3f;
            await SendAction("authorize_manual");
            return;
        }

        if (!authorized || Time.unscaledTime < nextSendTime)
            return;

        nextSendTime = Time.unscaledTime + 0.1f;

        float linear = 0f;
        float angular = 0f;

        if (Input.GetKey(KeyCode.W)) linear += linearSpeed;
        if (Input.GetKey(KeyCode.S)) linear -= linearSpeed;
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.Q)) angular += angularSpeed;
        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.E)) angular -= angularSpeed;

        await Send(new ControlMessage
        {
            type = "manual_control",
            linear = linear,
            angular = angular
        });
    }

    private Task SendAction(string action)
    {
        return Send(new ControlMessage
        {
            type = "control_action",
            action = action
        });
    }

    private async Task Send(ControlMessage message)
    {
        if (sending || bridge == null || !bridge.isConnected)
            return;

        sending = true;

        try
        {
            await bridge.SendMessageToBridge(
                JsonUtility.ToJson(message));
        }
        catch (Exception error)
        {
            authorized = false;
            authorizationPending = false;
            disarmPending = true;
            controlStatus = error.Message;
        }
        finally
        {
            sending = false;
        }
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused)
        {
            authorized = false;
            authorizationPending = false;
            disarmPending = true;
        }
    }
}


