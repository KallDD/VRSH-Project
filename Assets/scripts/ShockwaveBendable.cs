using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Put this on any plant / bush / dead tree that should be pushed over by the shockwave.
/// NuclearExplosionController finds every enabled instance automatically.
///
/// The object rotates around its own pivot, so the pivot should sit at the base of the plant.
/// The plant bends away from ground zero, holds (with a little flutter) while the explosion
/// is happening, then springs back upright with a bit of overshoot.
/// </summary>
public class ShockwaveBendable : MonoBehaviour
{
    public static readonly List<ShockwaveBendable> All = new List<ShockwaveBendable>();

    [Header("Hit Box")]
    [Tooltip("The shockwave is detected through colliders. If this plant (or its children) has none, a trigger capsule is added automatically.")]
    [SerializeField] private bool addColliderIfMissing = true;
    [SerializeField] private float autoColliderRadius = 0.4f;
    [SerializeField] private float autoColliderHeight = 1.5f;

    [Header("Bend")]
    [SerializeField] private float maxBendAngle = 60f;
    [Tooltip("Random +/- variation of the bend angle, so plants don't all look identical.")]
    [Range(0f, 0.9f)] [SerializeField] private float angleVariation = 0.25f;

    [Header("Spring")]
    [Tooltip("Higher = snappier.")]
    [SerializeField] private float stiffness = 90f;
    [Tooltip("Lower = more wobble. Critical damping is 2 * sqrt(stiffness).")]
    [SerializeField] private float damping = 8f;

    [Header("While Bent")]
    [SerializeField] private float flutterAngle = 3f;
    [SerializeField] private float flutterSpeed = 10f;

    [Header("Recovery")]
    [Tooltip("Random delay before each plant starts standing back up.")]
    [SerializeField] private Vector2 releaseDelayRange = new Vector2(0f, 0.6f);

    private Quaternion restRotation;
    private Vector3 axis = Vector3.right;
    private float angle, velocity, target, flutterAmount, flutterPhase;
    private float releaseTimer = -1f;
    private bool held, moving;

    private void Awake()
    {
        restRotation = transform.rotation;
        flutterPhase = Random.value * Mathf.PI * 2f;

        if (addColliderIfMissing && GetComponentInChildren<Collider>() == null)
        {
            var capsule = gameObject.AddComponent<CapsuleCollider>();
            capsule.isTrigger = true; // never blocks the player or physics objects
            capsule.radius = autoColliderRadius;
            capsule.height = Mathf.Max(autoColliderHeight, autoColliderRadius * 2f);
            capsule.center = new Vector3(0f, capsule.height * 0.5f, 0f);
        }
    }

    private void OnEnable() => All.Add(this);
    private void OnDisable() => All.Remove(this);

    /// <summary>Called by the controller when the wavefront reaches this plant.</summary>
    public void Bend(Vector3 horizontalDirection, float strength)
    {
        axis = Vector3.Cross(Vector3.up, horizontalDirection).normalized;
        target = maxBendAngle * Mathf.Clamp01(strength) * (1f + Random.Range(-angleVariation, angleVariation));
        held = true;
        moving = true;
        releaseTimer = -1f;
    }

    /// <summary>Called by the controller when the explosion is over.</summary>
    public void Release()
    {
        if (!moving) return;
        releaseTimer = Random.Range(releaseDelayRange.x, releaseDelayRange.y);
    }

    public void ResetImmediate()
    {
        angle = velocity = target = flutterAmount = 0f;
        held = moving = false;
        releaseTimer = -1f;
        transform.rotation = restRotation;
    }

    private void Update()
    {
        if (!moving) return;

        float dt = Mathf.Min(Time.deltaTime, 0.1f);

        if (releaseTimer >= 0f)
        {
            releaseTimer -= dt;
            if (releaseTimer <= 0f)
            {
                releaseTimer = -1f;
                held = false;
                target = 0f;
            }
        }

        // Damped spring toward the target angle
        // Substepped so the motion keeps real-time speed (and stays stable) even at low frame rates
        float remaining = dt;
        while (remaining > 0.00001f)
        {
            float h = Mathf.Min(remaining, 1f / 60f);
            remaining -= h;
            float accel = stiffness * (target - angle) - damping * velocity;
            velocity += accel * h;
            angle += velocity * h;
        }

        flutterAmount = Mathf.MoveTowards(flutterAmount, held ? 1f : 0f, dt * 2f);
        float flutter = Mathf.Sin(Time.time * flutterSpeed + flutterPhase) * flutterAngle * flutterAmount;

        transform.rotation = Quaternion.AngleAxis(angle + flutter, axis) * restRotation;

        if (!held && Mathf.Abs(angle) < 0.05f && Mathf.Abs(velocity) < 0.05f && flutterAmount <= 0.001f)
        {
            ResetImmediate();
        }
    }
}