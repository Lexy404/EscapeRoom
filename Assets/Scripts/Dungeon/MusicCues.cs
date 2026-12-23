using UnityEngine;

/// <summary>
/// When the game's pieces of music start (<see cref="MusicDirector"/>): room 2's as soon as the stones have come down
/// at its entrance; the battle music when the last summoning circle of room 3 lights and the spirits are called up;
/// the quiet after it once the last spirit has burnt. (Room 1's own two pieces: <see cref="Room1Ambience"/>.)
/// </summary>
public class MusicCues : MonoBehaviour
{
    [SerializeField] private CeilingCollapse collapse;
    [SerializeField] private HallSpirits spirits;

    [SerializeField] private AudioClip room2Music;
    [SerializeField, Range(0f, 1f)] private float room2Volume = 0.6f;
    [SerializeField] private AudioClip battleMusic;
    [SerializeField, Range(0f, 1f)] private float battleVolume = 0.45f;
    [SerializeField] private AudioClip afterBattleMusic;
    [SerializeField, Range(0f, 1f)] private float afterBattleVolume = 1f;

    void OnEnable()
    {
        if (collapse != null)
            collapse.Fallen += OnFallen;
        if (spirits != null)
        {
            spirits.Summoning += OnSummoning;
            spirits.Cleared += OnCleared;
        }
    }

    void OnDisable()
    {
        if (collapse != null)
            collapse.Fallen -= OnFallen;
        if (spirits != null)
        {
            spirits.Summoning -= OnSummoning;
            spirits.Cleared -= OnCleared;
        }
    }

    void OnFallen() => MusicDirector.Instance.Play("room2", room2Music, room2Volume);

    // After a faint the fight starts over: the battle music goes on if it still plays, else it starts again.
    void OnSummoning() => MusicDirector.Instance.Play("battle", battleMusic, battleVolume);

    void OnCleared() => MusicDirector.Instance.Play("afterBattle", afterBattleMusic, afterBattleVolume);
}
