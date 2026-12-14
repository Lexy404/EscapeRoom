using System.Collections;
using UnityEngine;

/// <summary>The huge tail that slides across the back of the room (with a hiss) and vanishes into the wall.</summary>
public class TailPass : MonoBehaviour
{
    public Transform tail;
    [Tooltip("Start and end of the path, relative to this object.")]
    public Vector3 fromLocal = new Vector3(-11f, 0.5f, 5f);
    public Vector3 toLocal = new Vector3(11f, 0.5f, 5f);
    public float speed = 3f;

    bool m_Playing;

    public void Play()
    {
        if (!m_Playing)
            StartCoroutine(Run());
    }

    IEnumerator Run()
    {
        m_Playing = true;
        Vector3 from = transform.TransformPoint(fromLocal);
        Vector3 to = transform.TransformPoint(toLocal);
        float duration = Vector3.Distance(from, to) / speed;
        tail.gameObject.SetActive(true);
        SnakeRoomSound.Play(Vector3.Lerp(from, to, 0.4f), 0.8f);
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            tail.position = Vector3.Lerp(from, to, t / duration);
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
}
