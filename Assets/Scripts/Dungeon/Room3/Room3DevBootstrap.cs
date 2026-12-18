using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// DEV ONLY: lives in Room3_Dev.unity, never in Room3.prefab. Stands in for the intro and room 2: dungeon fog and
/// ambient light, Leviosa + Incendio already learned, the main task shown.
/// Editor keys: 1 burn the webs, 2 light the braziers, 3 put the correct orbs into the lock sockets, 4 melt the lock,
/// 5 open the book, 6 put a wrong orb into a socket, 0 run the whole flow. The same steps are public for tests.
/// </summary>
public class Room3DevBootstrap : MonoBehaviour
{
    [SerializeField] private BurningWeb entranceWebs;
    [SerializeField] private Brazier[] braziers;
    [SerializeField] private ProphecyOrb[] orbs;
    [SerializeField] private OrbSocket[] sockets;
    [SerializeField] private ProphecyDoorLock doorLock;
    [SerializeField] private SpellBook book;
    [SerializeField] private string[] unlockSpells = { "leviosa", "incendio" };
    [SerializeField] private string activeSpell = "incendio";

    [Header("Dungeon atmosphere (values of IntroSequence in EscapeRoom_Main)")]
    [SerializeField] private Color ambient = new Color(0.32f, 0.27f, 0.22f);
    [SerializeField] private Color fogColor = new Color(0.012f, 0.01f, 0.009f);
    [SerializeField] private float fogDensity = 0.04f;

    IEnumerator Start()
    {
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogColor = fogColor;
        RenderSettings.fogDensity = fogDensity;
        DarkForest.SetAmbient(ambient);
        var cam = Camera.main;
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = fogColor;
        }
        // Wait for the wand to collect its spells (its Awake) and the HUD to build itself.
        yield return null;
        var wand = Wand.Instance;
        if (wand != null)
        {
            wand.SetInputEnabled(true);
            // Silently (no select sound / sparkle): at start the wand may still be hidden, e.g. hands or no headset.
            foreach (var id in unlockSpells)
            {
                var spell = wand.FindSpell(id);
                if (spell == null)
                    continue;
                spell.Unlocked = true;
                if (id == activeSpell)
                    wand.SetActive(IndexOf(wand, spell));
            }
        }
        else
            Debug.LogWarning("[Room3Dev] No Wand in the scene: spells cannot be unlocked.");
        if (GameHUD.Instance != null)
            GameHUD.Instance.AddObjective("main_escape", "מצאו דרך לצאת מהמרתף", GameHUD.PriorityMain, false);
        Debug.Log("[Room3Dev] Ready. Keys: 1 webs, 2 braziers, 3 correct orbs, 4 melt lock, 5 book, 6 wrong orb, 0 whole flow.");
    }

#if UNITY_EDITOR
    void Update()
    {
        var k = Keyboard.current;
        if (k == null)
            return;
        if (k.digit1Key.wasPressedThisFrame) BurnWebs();
        if (k.digit2Key.wasPressedThisFrame) LightBraziers();
        if (k.digit3Key.wasPressedThisFrame) PlaceCorrectOrbs();
        if (k.digit4Key.wasPressedThisFrame) MeltLock();
        if (k.digit5Key.wasPressedThisFrame) OpenBook();
        if (k.digit6Key.wasPressedThisFrame) PutWrongOrb();
        if (k.digit0Key.wasPressedThisFrame) StartCoroutine(WholeFlow());
    }
#endif

    public void BurnWebs()
    {
        if (entranceWebs != null)
            entranceWebs.BurnNow();
    }

    public void LightBraziers()
    {
        if (braziers != null)
            foreach (var b in braziers)
                if (b != null)
                    b.SetLit(true);
    }

    /// <summary>Each correct orb into a free socket that aims at the lock.</summary>
    public void PlaceCorrectOrbs()
    {
        if (orbs == null || sockets == null)
            return;
        foreach (var orb in orbs)
        {
            if (orb == null || !orb.IsCorrect || orb.Socket != null)
                continue;
            foreach (var s in sockets)
                if (s != null && s.IsFree && s.AimsAtLock)
                {
                    s.Accept(orb);
                    break;
                }
        }
    }

    public void PutWrongOrb()
    {
        if (orbs == null || sockets == null)
            return;
        foreach (var orb in orbs)
            if (orb != null && !orb.IsCorrect && orb.IsHome)
            {
                foreach (var s in sockets)
                    if (s != null && s.IsFree)
                    {
                        s.Accept(orb);
                        return;
                    }
            }
    }

    public void MeltLock()
    {
        if (doorLock != null)
            doorLock.Solve();
    }

    public void OpenBook()
    {
        if (book != null)
            book.Open();
    }

    public IEnumerator WholeFlow()
    {
        BurnWebs();
        yield return new WaitForSeconds(2.5f);
        LightBraziers();
        yield return new WaitForSeconds(0.5f);
        PutWrongOrb();
        yield return new WaitForSeconds(1.5f);
        PlaceCorrectOrbs();
    }

    static int IndexOf(Wand wand, Spell spell)
    {
        var spells = wand.Spells;
        for (int i = 0; i < spells.Count; i++)
            if (spells[i] == spell)
                return i;
        return -1;
    }
}
