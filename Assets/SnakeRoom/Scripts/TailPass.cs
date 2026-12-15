using System.Collections;
using UnityEngine;

/// <summary>
/// The huge tail that slides across the back of the room (with a hiss) and vanishes into the wall.
/// It never slides through the player: if the player stands on its path it does not start (the room tries again soon),
/// and if the player steps onto its path while it moves, it slows down and slides back the way it came.
/// </summary>
public class TailPass : MonoBehaviour
{
    public Transform tail;
    [Tooltip("Start and end of the path, relative to this object.")]
    public Vector3 fromLocal = new Vector3(-11f, 0.5f, 5f);
    public Vector3 toLocal = new Vector3(11f, 0.5f, 5f);
    public float speed = 3f;
    [Tooltip("The tail keeps at least this far (metres, measured flat) from the player's head.")]
    public float personalSpace = 1.5f;

    bool m_Playing;

    /// <summary>Starts a pass. False = not now (already moving, or the player stands on the path).</summary>
    public bool Play()
    {
        if (m_Playing)
            return false;
        Vector3 from = transform.TransformPoint(fromLocal);
        Vector3 to = transform.TransformPoint(toLocal);
        if (FlatDistanceToSegment(PlayerHead(), from, to) < personalSpace + 0.5f)
            return false;
        StartCoroutine(Run(from, to));
        return true;
    }

    IEnumerator Run(Vector3 from, Vector3 to)
    {
        m_Playing = true;
        float pathLength = Vector3.Distance(from, to);
        Vector3 along = (to - from) / Mathf.Max(0.01f, pathLength);
        float u = 0f;              // metres travelled along the path
        float velocity = speed;    // + forwards, - backwards (it slows down and turns, no sudden stop)
        float direction = 1f;
        tail.gameObject.SetActive(true);
        tail.rotation = Quaternion.LookRotation(along, Vector3.up) * Quaternion.Euler(0f, -90f, 0f);   // parts lie along local -X
        SnakeRoomSound.Play(Vector3.Lerp(from, to, 0.4f), 0.8f);
        while (u >= 0f && u <= pathLength)
        {
            Vector3 tip = from + along * u;
            // The player stepped onto the path just ahead of the tip?
            if (direction > 0f && FlatDistanceToSegment(PlayerHead(), tip, tip + along * (personalSpace + 1f)) < personalSpace)
                direction = -1f;
            velocity = Mathf.MoveTowards(velocity, speed * direction, speed * 2f * Time.deltaTime);
            u += velocity * Time.deltaTime;
            tail.position = from + along * u;
            yield return null;
        }
        tail.gameObject.SetActive(false);
        m_Playing = false;
    }

    public void Stop()
    {
        StopAllCoroutines();
        m_Playing = false;
        tail.gameObject.SetActive(false);
    }

    static Vector3 PlayerHead() => SnakeRoomUtil.PlayerHead();

    static float FlatDistanceToSegment(Vector3 point, Vector3 a, Vector3 b)
    {
        point.y = a.y = b.y = 0f;
        Vector3 ab = b - a;
        float t = ab.sqrMagnitude > 0.0001f ? Mathf.Clamp01(Vector3.Dot(point - a, ab) / ab.sqrMagnitude) : 0f;
        return Vector3.Distance(point, a + ab * t);
    }
}
