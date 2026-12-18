using UnityEngine;

/// <summary>Something that reacts to Incendio (the spell finds it with GetComponentInParent on the collider it hits).</summary>
public interface IIncendioTarget
{
    void OnIncendio(Vector3 point, Vector3 direction);
}

/// <summary>Something that reacts to Aguamenti (water puts fire out).</summary>
public interface IAguamentiTarget
{
    void OnAguamenti(Vector3 point, Vector3 direction);
}

/// <summary>Something that moves and that a ball of Incendio, once aimed near it, steers towards in flight
/// (room 3's dark spirits never sit still).</summary>
public interface IIncendioHoming
{
    Vector3 HomingPoint { get; }
    /// <summary>How close to <see cref="HomingPoint"/> the ball must come to count as a hit.</summary>
    float HomingRadius { get; }
    bool Homeable { get; }
}

/// <summary>All <see cref="IIncendioHoming"/> things that are enabled.</summary>
public static class IncendioHoming
{
    public static readonly System.Collections.Generic.List<IIncendioHoming> All = new System.Collections.Generic.List<IIncendioHoming>();
}
