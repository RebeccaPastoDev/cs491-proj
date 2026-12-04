using CesiumForUnity;
using UnityEngine;

// Grounded Rigidbody locomotion. Lunar gravity and acceleration are simulation assumptions,
// not a calibrated model of wheel traction, suspension or regolith.
public class LunarGroundedDrive : MonoBehaviour
{
    Rigidbody body;
    public bool HasGround { get; private set; }
    public float Speed => body == null ? 0 : Vector3.ProjectOnPlane(body.linearVelocity, Vector3.up).magnitude;
    public float DistanceDriven { get; private set; }
    Vector3 previous;
    MecanumRoverController wheels;
    public void Initialize(Rigidbody target, MecanumRoverController wheelMeshes)
    {
        body = target; wheels = wheelMeshes;
        body.isKinematic = false; body.useGravity = false;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.linearVelocity = body.angularVelocity = Vector3.zero;
        previous = body.position;
    }
    public bool Drive(Vector3 target, float speed, float expectedGroundY)
    {
        HasGround = false;
        float nearest = float.PositiveInfinity;
        foreach (var hit in Physics.RaycastAll(body.position + Vector3.up * 12, Vector3.down, 35, ~0, QueryTriggerInteraction.Ignore))
            if (hit.collider.GetComponentInParent<Cesium3DTileset>() != null || hit.collider is TerrainCollider)
            {
                float error = Mathf.Abs(hit.point.y - expectedGroundY);
                if (error < nearest && error < 3) { nearest = error; HasGround = true; }
            }
        if (!HasGround) { Hold(); return false; }
        float displacement = Vector3.ProjectOnPlane(body.position - previous, Vector3.up).magnitude;
        if (displacement < 5) DistanceDriven += displacement;
        previous = body.position;
        Vector3 offset = Vector3.ProjectOnPlane(target - body.position, Vector3.up);
        Vector3 desired = offset.normalized * Mathf.Min(speed, Mathf.Sqrt(Mathf.Max(0, 2 * 2.5f * offset.magnitude)));
        Vector3 current = Vector3.ProjectOnPlane(body.linearVelocity, Vector3.up);
        body.AddForce(Vector3.ClampMagnitude((desired - current) * 3, 2.5f), ForceMode.Acceleration);
        body.AddForce(Vector3.down * 1.62f, ForceMode.Acceleration);
        if (offset.sqrMagnitude > 0.05f)
            body.MoveRotation(Quaternion.RotateTowards(body.rotation, Quaternion.LookRotation(offset), 65 * Time.fixedDeltaTime));
        if (wheels != null && wheels.animateWheels)
            foreach (var wheel in new[] { wheels.frontLeft, wheels.frontRight, wheels.rearLeft, wheels.rearRight })
                if (wheel != null) wheel.Rotate(transform.right, Speed / Mathf.Max(.01f, wheels.wheelRadius) * Mathf.Rad2Deg * Time.fixedDeltaTime, Space.World);
        return true;
    }
    public void Hold()
    {
        if (body != null) body.linearVelocity = body.angularVelocity = Vector3.zero;
        if (body != null) previous = body.position;
    }
}
