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

    private bool autonomousMode = false;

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

         if (autonomousMode)
    {
        return;
    }


        speed = 0f;
        strafe = 0f;
        turn = 0f;

        // forward/backward
        if (Input.GetKey(KeyCode.W)) speed += 1f;
        if (Input.GetKey(KeyCode.S)) speed -= 1f;

        // sideways movement
        if (Input.GetKey(KeyCode.D)) strafe += 1f;
        if (Input.GetKey(KeyCode.A)) strafe -= 1f;

        // rotation in place
        if (Input.GetKey(KeyCode.E)) turn += 1f;
        if (Input.GetKey(KeyCode.Q)) turn -= 1f;

        // normalize diagonal movement
        Vector2 input = Vector2.ClampMagnitude(
            new Vector2(strafe, speed), 1f
        );

        strafe = input.x;
        speed = input.y;

        CalculateWheelSpeeds();
    }


public void SetAutonomousInput(float forward, float sideways, float rotation)
{
    autonomousMode = true;

    speed = Mathf.Clamp(forward, -1f, 1f);
    strafe = Mathf.Clamp(sideways, -1f, 1f);
    turn = Mathf.Clamp(rotation, -1f, 1f);

    CalculateWheelSpeeds();
}


public void StopAutonomous()
    {
        autonomousMode = true;

        speed = 0f;
        strafe =0f;
        turn = 0f;

        CalculateWheelSpeeds();
    }


public void ResumeManualControl()
{
    StopAutonomous();
    autonomousMode = false;
}



    void CalculateWheelSpeeds()
    {
        // Method 1: Direct mecanum wheel mixing

        frontLeftSpeed = speed + strafe + turn;
        frontRightSpeed = speed - strafe - turn;

        rearLeftSpeed = speed - strafe + turn;
        rearRightSpeed = speed + strafe - turn;

        // normalize wheel commands
        float max = Mathf.Max(
            1f,
            Mathf.Abs(frontLeftSpeed),
            Mathf.Abs(frontRightSpeed),
            Mathf.Abs(rearLeftSpeed),
            Mathf.Abs(rearRightSpeed)
        );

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
        SpinWheel(frontLeft, frontLeftSpeed);
        SpinWheel(frontRight, frontRightSpeed);
        SpinWheel(rearLeft, rearLeftSpeed);
        SpinWheel(rearRight, rearRightSpeed);
    }

    void SpinWheel(Transform wheel, float wheelSpeed)
    {
        if (wheel == null)
            return;

        float radius = Mathf.Max(wheelRadius, 0.001f);

        float angle =
            (wheelSpeed * moveSpeed / radius) *
            Mathf.Rad2Deg *
            Time.fixedDeltaTime *
            wheelAnimationMultiplier;

        wheel.Rotate(
            transform.right,
            angle,
            Space.World
        );
    }
}
