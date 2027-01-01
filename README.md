# EscapeRoom

A VR escape room for Meta Quest 2 (Unity 6000.6, URP, OpenXR, XR Interaction Toolkit).

## Before you open the project: import the Asset Store packs

Some models come from free Unity Asset Store packs. Their license does not allow
redistribution, so they are **not in this repository** (see `.gitignore`).
Without them the dungeon's cupboard and potions show up empty or missing.
Each of you has to add them once, from your own Unity account:

1. In Unity open **Window → Package Manager → My Assets** (sign in with your Unity ID).
   If a pack is not in *My Assets* yet, open its Asset Store page and click **Add to My Assets** (free).
2. Download and **Import** each pack below.
3. **Keep the default folder.** Do not rename or move the imported folders: our prefabs
   find the models by the asset IDs Unity stores next to them, and those stay the same
   only if the pack is imported as is.

| Pack on the Asset Store | Folder it creates | What we use from it |
|---|---|---|
| **Stylized Magic Potion** | `Assets/StylizedMagicPotion/` | Models + the 2K albedo and emissive textures (potions on the shelves) |
| **Alchemy Lab Props** (from the *Multistory Dungeons* series) | `Assets/Multistory Dungeons 2/` | Furniture and alchemy props (the cupboard in room 1) |
| **Magic Energy Seamless Textures Free Pack** (G-spot Lab) | `Assets/G-spot_Lab/` | The slime in the cauldron (room 1), spell effects in later rooms |

**Alchemy Lab Props** downloads as a folder with four `.unitypackage` files.
Import **only** `AlchemyLabProps_URP_2019.4.unitypackage` (double-click it, or
*Assets → Import Package → Custom Package*), then delete the four files: they are no longer needed.

Everything else in the import dialogs (demo scenes, 4K textures) is optional:
we do not use it, and it is safe to leave it out.

### Then add our downloaded models

The door, the sorcerer's desk and the skull with candles are free CGTrader models. Their license
lets us use them in the game but not publish the files, so they are not in the repository either.
Ask Aleksandr for `EscapeRoom_models.zip`, close Unity and unzip it into the project folder
(the one that contains `Assets/`). Keep the `.meta` files: the prefabs find the models by them.

### Check that it worked

Open `Assets/Prefabs/Dungeon/Props/Cupboard_WithPotions.prefab`: you should see a
wooden cupboard with glowing potions on three shelves. If it is empty or pink,
a pack is missing or was imported into another folder.
Then open `Assets/Prefabs/Dungeon/Puzzle/SerpentDoor.prefab`: two iron door leaves, each with a serpent.
If there are serpents but no door, `EscapeRoom_models.zip` is not unpacked.

## Our own content

| Folder | What is inside |
|---|---|
| `Assets/Scenes/` | `EscapeRoom_Main`, the only scene of the game |
| `Assets/Prefabs/Dungeon/` | Rooms, with `Props/` (furniture, decoration) and `Puzzle/` (doors, crystals, the spell book) |
| `Assets/Materials/Dungeon/` | Walls, floor and ceiling at the top; the rest by object: `Door`, `Book`, `Crystal`, `Plants`, `Props`, `Chute`... They all use our own shaders, so the props are lit by the wand (Lumos). The dungeon has no other lights. |
| `Assets/Art/` | Textures and meshes: `Dungeon`, `Forest`, `Hands`, `Slides` |
| `Assets/Audio/` | `Music`, `Dungeon`, `Nature` |
| `Assets/Scripts/` | Gameplay code: `Intro`, `Dungeon`, `Wand`, `Player`, `UI`; `Editor` holds our own tools |
| `Assets/Samples/`, `Assets/VRTemplateAssets/` | Only the parts of the Unity samples that the player rig uses |

Put new content into the same folders. Some props (shelves, jars, books, table) are not placed anywhere yet: they are there for the next rooms.
Move and rename assets only inside Unity, otherwise the references break.

## Working with Claude Code

To connect Claude Code in VS Code to the Unity Editor (MCP for Unity), follow [Docs/MCP_Setup.md](Docs/MCP_Setup.md).

## Credits

- *Sorcerer's desk* by **mariecoppieters**, CGTrader.
- Whisper sound (`Assets/Audio/Dungeon/SFX_DoorWhisper.wav`, trimmed) by **u_5hx6qi66bg**, Pixabay.
- Door opening sound (`SFX_GateSwing.wav`, `SFX_GateSlam.wav`, edited): Pixabay.
- *First Person hands rigged* by **DavidFischer**, Sketchfab, CC BY 4.0.
- Music (`Assets/Audio/Music/`), all from Pixabay, some edited: *Total War, epic action cinematic trailer*
  by **audioatlant** (room 3 battle); *Horror ambient* and *Walk to dungeon* by **freesound_community**
  (after the battle, footsteps); the room 1 part 2 and room 2 tracks: Pixabay.
- Fonts, SIL Open Font License (license texts next to each font in `Assets/Fonts/`): PT Sans and PT Serif
  (ParaType), Marck Script, Bad Script, Ruslan Display, Great Vibes, Kaushan Script, Pirata One.

### Room 4 (the Basilisk's lair, in progress)

Room 4 was started by **semich8** (the Basilisk room in `Assets/SnakeRoom/`). Its code is switched off
for now (`SnakeRoom.asmdef` needs the define `SNAKE_ROOM_ON`) until it is joined to the main scene.

- Slytherin statue (*The Stone Oracle*): generated with Meshy AI, CC BY 4.0 (`Assets/SnakeRoom/Models/SlytherinStatue/CREDITS.txt`).
- Font Creepster, SIL Open Font License (`Assets/SnakeRoom/Resources/SnakeRoomFonts/OFL-Creepster.txt`).

### The spider tunnel (between rooms 3 and 4)

- Spider model with its animations (`Assets/Art/Dungeon/Spider/`): found online, author unknown.
- Cocoons with a body (`Assets/Art/Dungeon/Models/CocoonCorpse/`): generated with Meshy AI, CC BY 4.0.
- Egg burst (`Assets/Audio/Dungeon/SpiderTunnel/SFX_EggBurst.wav`): cut and mixed from two Pixabay sound effects.
- Spider sounds (`Assets/Audio/Dungeon/SpiderTunnel/`), all from Pixabay, cut: *Giant spider walking* by
  **dragon-studio** (`SFX_SpiderWalk.wav`); *Spider attack 1* and *Spider attack 8* by **yodguard**
  (`SFX_SpiderAttack_1.wav`, `SFX_SpiderAttack_2.wav`, `SFX_SpiderScreech.wav`); the web hit (`SFX_WebHit.wav`)
  is the slime pop of the egg burst.
- The queen's appearance (`SFX_QueenAppear.wav`): a downloaded sound effect, author unknown.
- Glacius's cast (`Assets/Audio/Dungeon/SFX_GlaciusCast.wav`): *Ice spell impact* by **dragon-studio**, Pixabay, cut.
- Cave music (`Assets/Audio/Music/Music_Cave_*.mp3`), all from Pixabay: *Dungeon air* and *Lightning tiger god
  loop* by **freesound_community** (the cave's air, the queen's fight); *Mystical dark soundscape* by
  **universfield** (entering the cave).
- The reliefs on the gate to room 4 (`Assets/Art/Dungeon/Textures/Room4Gate/T_GateRelief_*`): made from a photo of the
  Gigantomachy frieze of the Pergamon Altar, found online, photographer unknown.
- The cobras on the gate come from a model whose author and license are unknown to us, so their files are not in the
  repository: in a fresh clone the gate has no cobras.
- Everything else in the tunnel (rock, webs, eggs, stalactites, fungi, glow, the queen's chitter before a charge)
  is made by its builder and scripts; the textures are painted by scripts, some of them in `tools/spider/`.

### Room 3 (the hall of spirits)

Room 3 was started by **Hadas** (the prophecy puzzle, the orbs and the first layout) and rebuilt by Aleksandr.

This is a student project for a university course, not a commercial game. Some room 3 content was
found online and its author or license is not known to us. If you are the author of any of it and
want it credited differently or removed, please open an issue.

- Crow, owl and dragon spirits (`Assets/Art/Dungeon/Meshes/Room3/Spirit_*.asset`): reworked from
  free Sketchfab models; the original authors and licenses are unknown to us.
- Night sky (`T_NebulaSky.jpg`) and the hall's empire chandelier: found online, author unknown.
- Spirit sounds (`Assets/Audio/Dungeon/Room3/`): cut and mixed from downloaded sound effects, author unknown.
- Orb visions (`Assets/Materials/Dungeon/Room3/Textures/Visions/`):
  - the staircase and the door (knock): Freepik, free with attribution;
  - the Dementor, the vampire, the Mirror of Erised, the ghoul, the spider and the basilisk:
    Harry Potter concept art, film stills and fan art. They belong to their authors and to the
    Wizarding World rights holders and are used here only as small, blurred visions in a student project.
