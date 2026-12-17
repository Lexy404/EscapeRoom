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
