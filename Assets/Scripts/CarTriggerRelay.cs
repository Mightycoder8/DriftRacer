using System;
using UnityEngine;

/// <summary>
/// Attached to the Player Car so trigger events (Checkpoints / Finish) can be
/// forwarded to RaceManager without duplicating RaceManager onto the car.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class CarTriggerRelay : MonoBehaviour
{
    public event Action<Collider2D> TriggerEntered;

    void OnTriggerEnter2D(Collider2D other)
    {
        TriggerEntered?.Invoke(other);
    }
}
