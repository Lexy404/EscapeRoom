using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;

/// <summary>
/// Footsteps in the dungeon (not in the forest) while the player walks with the stick: a loop of steps that fades in
/// when they set off and out when they stop, are stopped by a wall, are carried (a fall, a ride) or the stick is used
/// for something else (locomotion off: a menu, the orb picker).
/// </summary>
public class PlayerFootsteps : MonoBehaviour
{
    [SerializeField] private IntroSequence intro;
    [SerializeField] private AudioClip steps;
    [SerializeField, Range(0f, 1f)] private float volume = 0.85f;
    [Tooltip("Slower than this (m/s, along the floor) counts as standing.")]
    [SerializeField] private float minSpeed = 0.35f;
    [Tooltip("Dull and low: stone underfoot, heard through the boots.")]
    [SerializeField] private float pitch = 0.82f;
    [SerializeField] private float cutoff = 900f;

    AudioSource m_Source;
    InputAction m_Stick;
    ContinuousMoveProvider m_Move;
    CharacterController m_Body;
    Vector3 m_Last;
    bool m_HasLast;
    float m_Speed;

    void Awake()
    {
        // On its own object: the filter works on every source of the object it is on.
        var go = new GameObject("Footsteps");
        go.transform.SetParent(transform, false);
        m_Source = go.AddComponent<AudioSource>();
        var filter = go.AddComponent<AudioLowPassFilter>();
        filter.cutoffFrequency = cutoff;
        filter.lowpassResonanceQ = 1f;
        m_Source.playOnAwake = false;
        m_Source.loop = true;
        m_Source.clip = steps;
        m_Source.spatialBlend = 0f;
        m_Source.volume = 0f;
        m_Source.pitch = pitch;
    }

    void OnEnable()
    {
        m_Stick = new InputAction("Footsteps", InputActionType.Value);
        m_Stick.AddBinding("<XRController>{LeftHand}/{Primary2DAxis}");
        m_Stick.AddCompositeBinding("2DVector")
            .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
            .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
        m_Stick.Enable();
    }

    void OnDisable()
    {
        if (m_Stick != null)
        {
            m_Stick.Disable();
            m_Stick.Dispose();
            m_Stick = null;
        }
        if (m_Source != null)
            m_Source.Stop();
    }

    void Update()
    {
        if (steps == null || intro == null || intro.XROrigin == null)
            return;
        var origin = intro.XROrigin.transform;
        if (m_Move == null)
            m_Move = origin.GetComponentInChildren<ContinuousMoveProvider>(true);
        if (m_Body == null)
            m_Body = origin.GetComponent<CharacterController>();

        // How fast the rig goes along the floor (the stick moves the rig; a teleport or a skip is a jump, not a walk).
        var pos = origin.position;
        float dt = Mathf.Max(Time.deltaTime, 1e-4f);
        float speed = 0f;
        if (m_HasLast)
        {
            var d = pos - m_Last;
            d.y = 0f;
            speed = d.magnitude < 0.5f ? d.magnitude / dt : 0f;
        }
        m_Last = pos;
        m_HasLast = true;
        m_Speed = Mathf.Lerp(m_Speed, speed, 1f - Mathf.Exp(-12f * dt));

        bool walking = intro.InDungeon
            && m_Move != null && m_Move.isActiveAndEnabled
            && m_Body != null && m_Body.enabled
            && m_Stick != null && m_Stick.ReadValue<Vector2>().magnitude > 0.2f
            && m_Speed > minSpeed;

        float target = walking ? volume : 0f;
        m_Source.volume = Mathf.MoveTowards(m_Source.volume, target, dt * (walking ? 4f : 3f));
        if (m_Source.volume > 0f && !m_Source.isPlaying)
        {
            m_Source.time = Random.Range(0f, steps.length * 0.9f); // not the same step every time they set off
            m_Source.Play();
        }
        else if (m_Source.volume <= 0f && m_Source.isPlaying)
            m_Source.Stop();
    }
}
