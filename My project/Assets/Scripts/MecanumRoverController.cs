using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class MecanumRoverController : MonoBehaviour
{
    [Header("Movement Settings")]
    public float moveSpeed = 5f;
    public float acceleration = 4f;
    public float rotationSpeed = 45f;

    [Header("Wheel Meshes")]
    public Transform frontLeft;
    public Transform frontRight;
    public Transform rearLeft;
    public Transform rearRight;

    [Header("Wheel Animation")]
    public bool animateWheels = true;
    public float wheelRadius = 1.19f;
    public float wheelAnimationMultiplier = 1f;

    private Rigidbody rb;

    private float speed;
    private float strafe;
    private float turn;

    private bool autonomousMode;

    private float frontLeftSpeed;
    private float frontRightSpeed;
    private float rearLeftSpeed;
    private float rearRightSpeed;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
    }

    void Update()
    {
        if (autonomousMode) return;

        float forward = (Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.S) ? 1f : 0f);
        float sideways = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);
        float rotation = (Input.GetKey(KeyCode.E) ? 1f : 0f) - (Input.GetKey(KeyCode.Q) ? 1f : 0f);
        var movement = Vector2.ClampMagnitude(new Vector2(sideways, forward), 1f);
        ApplyInput(movement.y, movement.x, rotation);
    }

    public void SetAutonomousInput(float forward, float sideways, float rotation)
    {
        autonomousMode = true;
        ApplyInput(Mathf.Clamp(forward, -1f, 1f), Mathf.Clamp(sideways, -1f, 1f),
            Mathf.Clamp(rotation, -1f, 1f));
    }

    public void StopAutonomous()
    {
        autonomousMode = true;
        ApplyInput(0f, 0f, 0f);
    }

    public void ResumeManualControl()
    {
        StopAutonomous();
        autonomousMode = false;
    }

    void ApplyInput(float forward, float sideways, float rotation)
    {
        if (speed == forward && strafe == sideways && turn == rotation) return;
        speed = forward;
        strafe = sideways;
        turn = rotation;
        CalculateWheelSpeeds();
    }

    void CalculateWheelSpeeds()
    {
        // Method 1: Direct mecanum wheel mixing

        frontLeftSpeed = speed + strafe + turn;
        frontRightSpeed = speed - strafe - turn;

        rearLeftSpeed = speed - strafe + turn;
        rearRightSpeed = speed + strafe - turn;

        // normalize wheel commands
        float frontMax = Mathf.Max(Mathf.Abs(frontLeftSpeed), Mathf.Abs(frontRightSpeed));
        float rearMax = Mathf.Max(Mathf.Abs(rearLeftSpeed), Mathf.Abs(rearRightSpeed));
        float max = Mathf.Max(1f, Mathf.Max(frontMax, rearMax));

        frontLeftSpeed /= max;
        frontRightSpeed /= max;
        rearLeftSpeed /= max;
        rearRightSpeed /= max;
    }

    void FixedUpdate()
    {
        MoveRover();
        RotateRover();

        if (animateWheels)
            AnimateWheels();
    }

    void MoveRover()
    {
        Vector3 direction =
            transform.forward * speed +
            transform.right * strafe;

        Vector3 targetVelocity = direction * moveSpeed;

        Vector3 currentVelocity = rb.linearVelocity;

        // preserve lunar gravity
        Vector3 verticalVelocity =
            Vector3.Project(currentVelocity, Vector3.up);

        Vector3 horizontalVelocity =
            currentVelocity - verticalVelocity;

        Vector3 newHorizontalVelocity = Vector3.MoveTowards(
            horizontalVelocity,
            targetVelocity,
            acceleration * Time.fixedDeltaTime
        );

        rb.linearVelocity =
            newHorizontalVelocity + verticalVelocity;
    }

    void RotateRover()
    {
        if (Mathf.Abs(turn) < 0.01f)
            return;

        float angle =
            turn * rotationSpeed * Time.fixedDeltaTime;

        Quaternion newRotation =
            Quaternion.AngleAxis(angle, Vector3.up)
            * rb.rotation;

        rb.MoveRotation(newRotation);
    }

    void AnimateWheels()
    {
        float maxTravel = moveSpeed * Time.fixedDeltaTime;
        SpinWheel(frontLeft, frontLeftSpeed * maxTravel);
        SpinWheel(frontRight, frontRightSpeed * maxTravel);
        SpinWheel(rearLeft, rearLeftSpeed * maxTravel);
        SpinWheel(rearRight, rearRightSpeed * maxTravel);
    }

    // Kinematic path playback can roll the meshes while the drive controller is disabled.
    public void RollWheelMeshes(float distanceMeters)
    {
        if (!animateWheels || distanceMeters == 0f)
            return;

        SpinWheel(frontLeft, distanceMeters);
        SpinWheel(frontRight, distanceMeters);
        SpinWheel(rearLeft, distanceMeters);
        SpinWheel(rearRight, distanceMeters);
    }

    void SpinWheel(Transform wheel, float distanceMeters)
    {
        if (wheel == null)
            return;

        float radius = Mathf.Max(wheelRadius, 0.001f);

        float angle = distanceMeters / radius * Mathf.Rad2Deg * wheelAnimationMultiplier;

        wheel.Rotate(
            transform.right,
            angle,
            Space.World
        );
    }
}
