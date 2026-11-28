using System;
using UnityEngine;

/// <summary>
/// Added automatically to the shockwave sphere by NuclearExplosionController.
/// Forwards the sphere's trigger-enter events to the controller. You never need to add this yourself.
/// </summary>
public class ShockwaveTriggerRelay : MonoBehaviour
{
    public Action<Collider> Entered;

    private void OnTriggerEnter(Collider other)
    {
        Entered?.Invoke(other);
    }
}
