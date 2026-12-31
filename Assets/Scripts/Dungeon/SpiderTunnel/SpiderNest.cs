using System.Collections;
using UnityEngine;

/// <summary>
/// The queen's nest: once the player is well inside it, its chosen eggs burst two at a time, a pair every few seconds
/// (spiderlings come out of them: SpiderEgg.Hatched). The other eggs only breathe. Area in this object's space.
/// </summary>
public class SpiderNest : MonoBehaviour
{
    [Tooltip("In bursting order; taken two at a time.")]
    [SerializeField] private SpiderEgg[] eggs;
    [Tooltip("The nest (this object's space): an ellipse on the ground, centre and radii.")]
    [SerializeField] private Vector2 center = new Vector2(-7f, 107.5f);
    [SerializeField] private Vector2 radii = new Vector2(7.5f, 8.6f);
    [Tooltip("Starts once the player is this deep inside the ellipse (1 = its rim, 0 = the middle).")]
    [SerializeField] private float trigger = 0.6f;
    [SerializeField] private int perWave = 2;
    [SerializeField] private float interval = 5f;

    bool m_Started;

    public bool Started => m_Started;

    /// <summary>No more eggs burst while set (the player fainted; SpiderSwarm lets it go when they come back in).</summary>
    public bool Paused { get; set; }

    /// <summary>Every chosen egg has burst.</summary>
    public bool Finished { get; private set; }

    public void Setup(SpiderEgg[] order, Vector2 middle, Vector2 size)
    {
        eggs = order;
        center = middle;
        radii = size;
    }

    void Update()
    {
        if (m_Started || (Time.frameCount & 7) != 0)
            return;
        var cam = Camera.main;
        if (cam == null)
            return;
        var head = transform.InverseTransformPoint(cam.transform.position);
        var e = new Vector2((head.x - center.x) / radii.x, (head.z - center.y) / radii.y);
        if (e.magnitude < trigger)
            Begin();
    }

    /// <summary>Skipping the cave: every chosen egg lies burst already, none hatches.</summary>
    public void SkipNow()
    {
        m_Started = true;
        StopAllCoroutines();
        foreach (var e in eggs)
            if (e != null)
                e.Spent();
        Finished = true;
    }

    /// <summary>Starts the hatching now (also for tests).</summary>
    public void Begin()
    {
        if (m_Started)
            return;
        m_Started = true;
        StartCoroutine(Hatch());
    }

    IEnumerator Hatch()
    {
        for (int i = 0; i < eggs.Length; i += perWave)
        {
            while (Paused)
                yield return null;
            for (int k = i; k < i + perWave && k < eggs.Length; k++)
                if (eggs[k] != null && !eggs[k].IsBurst)
                {
                    while (Paused)
                        yield return null;
                    eggs[k].Burst();
                    yield return new WaitForSeconds(Random.Range(0.15f, 0.5f)); // not quite together
                }
            if (i + perWave < eggs.Length)
                yield return new WaitForSeconds(interval);
        }
        Finished = true;
    }
}
