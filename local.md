# Состояние работы (передача в новую сессию, 2026-12-13)

Проект: Unity 6000.6.7f1, URP, OpenXR, XRI 3.6.1, Quest 2. Учебный VR escape room по мотивам Гарри Поттера.
Сцена: `Assets/Scenes/EscapeRoom_Main.unity` (единственная включённая в билд).
Git: публичный репозиторий https://github.com/Lexy404/EscapeRoom, ветка `main`, без LFS. Email коммитов — GitHub noreply
(`git config --local`). Вне git по `.gitignore`: `Assets/_Recovery/`, `.mcp.json`, `Archive/` (`hand_example.jpg`, исходный звук ворот).
Пользователь пишет по-русски, отвечать по-русски.

## Итог: руки игрока готовы
- **Правая кисть** держит палочку «указкой», как на `Archive/HandSources/hand_example.jpg`:
  - указательный палец вытянут сверху вдоль палочки;
  - большой палец кончиком на её боку;
  - средний, безымянный и мизинец свободно согнуты под ней;
  - тыльная сторона вверх.
  Пользователь: «правая рука выглядит отлично».
- **Левая кисть** открытая, полусогнутая (этап 15):
  - большой палец лежит горизонтально, длина фаланг как у правой;
  - четыре пальца сведены, первые фаланги чуть согнуты к ладони, следующие согнуты сильнее.
- Обе кисти собраны из модели `Assets/Art/Hands/fps-hands.fbx`.
- 2026-12-09 17:35 сцена сохранена с этими руками, `Builds/Build.apk` собран после этого (17:37).
- 2026-12-13 пользователь написал «Отлично!» и попросил записать итог.

**Атрибуция обязательна:** модель «First Person hands rigged», автор DavidFischer (Sketchfab), лицензия CC-BY-4.0.
Текст лежит в `Assets/Art/Hands/fps-hands_CREDITS.txt`, автор указан в summary класса `PlayerHands`. Если в игре или в
README проекта появятся титры, автора нужно указать и там.

## Пожелания пользователя (действуют дальше)
- Делать ровно ту правку, о которой просили, без попутных исправлений. После каждой правки рук:
  1. снять рендеры;
  2. прислать **полные абсолютные пути к PNG**;
  3. ждать команды.
  Для левой кисти пользователь просит ещё «внутренний» ракурс (`HandLab.RenderLeftInside`).
  Нумерация этапов продолжается с `16_`.
- Скриншоты и временные файлы хранить в scratchpad своей сессии, не в проекте.
- Чёрный фон на скриншотах из шлема — это подземелье, так и задумано.
- Положение кистей не сдвигать: они должны совпадать с реальными контроллерами.

## Значения PlayerHands в сохранённой сцене
Сериализованное значение в сцене перекрывает значение по умолчанию в коде. Сейчас код и сцена совпадают:
- rightHandModel = leftHandModel = `Assets/Art/Hands/fps-hands.fbx`, handLength 0.18;
- gripPoint (0,-0.025,-0.06), wandEuler (8,0,0), wandRoll -90;
- правая: indexBend (34,-8,-2), indexPadAlong 0.08, indexPadSide 35, wandYaw 8, thumbTipBack 0.02, thumbTipAngle 30;
- левая:
  - leftHandPosition (-0.001,-0.016,-0.049), leftHandEuler (-17,-1.7,83.8);
  - leftFingerBend (12,25,15), leftFingerSpread 0.35;
  - leftThumbAim (0.16,0.17,1), leftThumbSwing 27 (палец отведён к ладони по фото руки пользователя), leftThumbLength (1,1) — длина как у правой, с 2026-12-16;
  - leftThumbBaseSlim 0.0055: снимает до 5,5 мм с наружной стороны основания левого большого пальца (запястье → первый сустав), чтобы край ладони шёл ровно; кости не двигаются;
- кожа рук: шейдер Assets/Shaders/Skin.shader, материал M_Skin, карта Assets/Art/Hands/Textures/T_HandSkin.png (RG — наклоны рельефа, B — розовость: 0 бледно, 0.4 основной цвет, 1 розово; A — затемнение складок; линейная, не sRGB);
  - карта нарисована процедурно по фото руки (самих фото в ней нет), ложится по месту кожи на раскрытой ладони: UV0 = поперёк, вдоль, «лицом к тыльной стороне» (PlayerHands), UV1 = то же для большого пальца + вес (ThumbShape); одна на обе руки;
  - крутить в M_Skin: _PinkColor, _PaleColor, _CreaseColor (темнота складок), _Relief;
- рукава:
  - shoulderDrop 0.22, shoulderWidth 0.17, shoulderBack 0.06, shoulderGap 0.08, sleeveWiden 1.3;
  - upperArmLength 0.28, forearmLength 0.26, elbowHint (0.6,-1,-0.3), elbowBend 0.06, maxWristBend 35;
  - cuffRadius 0.044, cuffForward 0.018, rightWristBend (-10,-25,0), leftWristBend (-10,25,0);
- `playSlideshow = 1` (у IntroSlideshow, не менять).

## Как сохранять сцену (важно)
- `HandLab.Rebuild()` и рендеры «пачкают» сцену:
  - кладут под контроллеры `RightHandRig`/`LeftHandRig`;
  - выключают объекты из `hideObjects`;
  - выключают подсказки XRI.
  Если сохранить такую сцену, руки при запуске создадутся второй раз. **После рендеров не сохранять.**
  Сначала переоткрыть сцену с диска: `EditorSceneManager.OpenScene("Assets/Scenes/EscapeRoom_Main.unity")` из кода
  молча отбрасывает изменения. Потом выставить значения и сохранить.
- Значения переносить только явным списком полей (`SerializedObject.FindProperty("имя")`).
  **Не копировать обходом `Next(true)`:** он заходит в `m_FileID`/`m_PathID` ссылок. Их запись испортила ссылки
  на удалённые объекты, и следующий `OpenScene` уронил Unity (2026-12-09).
- Итоговые значения записывать и как значения по умолчанию в коде, и в сцену.

## Где что лежит
- **Компонент:** `PlayerHands` на объекте `Complete XR Origin Set Up Variant/PlayerWand`, рядом `Wand`.
- **Код:**
  - [Assets/Scripts/Wand/PlayerHands.cs](Assets/Scripts/Wand/PlayerHands.cs) — руки, хват, рукава;
  - [Assets/Scripts/Wand/WandMeshes.cs](Assets/Scripts/Wand/WandMeshes.cs) — палочка, профиль, рукава.
    Профиль палочки берётся из `Profile(length)`; `Radius(z, length)` даёт радиус палочки в точке z.
- **Модель кистей:** `Assets/Art/Hands/fps-hands.fbx`.
  - Это Blender-риг: один SkinnedMesh на обе руки (4600 вершин, 50 костей), размер около 0.65 от реального.
  - Кости: `hand.R`, `palm_index.R`, `f_index.01..03.R(_end)`, `thumb.01..03.R(_end)`, `f_pinky...`.
  - Локальная Y идёт вдоль кости, сгиб вокруг локальной X, положительный угол — сгибание.
  - Старые модели XR Hands код тоже понимает, но из проекта они удалены 2026-12-16.
- **Большой палец** обеих рук: `ThumbShape.cs` уплотняет его сетку и придаёт форму по фото руки пользователя (профили
  ширины, спинки и подушечки в мм от сустава). Кости, длина и поза не меняются. `PressOnWand` приминает подушечку о палочку.
- **Ногти:** `NailMeshes.cs`, места берутся из второго материала модели, ноготь большого пальца — из `ThumbShape`.
  Текстура `T_Nail.png`: левая половина для четырёх пальцев, правая для большого. Материал `M_Nails`.
- **Материалы:** `Assets/Materials/Wand/` — M_Skin, M_Robe, M_RobeLining, M_WandWood.
  Все на шейдере `EscapeRoom/ForestLit` с `_SelfLight` (самоподсветка, чтобы руки было видно в темноте).
- **Свет:** на Quest в URP дополнительные источники выключены. Свет палочки сделан глобальными uniform-ами
  `_WandLight`, `_WandLightColor`, `_WandBeam` из `Assets/Shaders/WandLight.hlsl` (их используют ForestLit и Mist).
  Управление: `WandLighting.Set/Off/SetBeam`.
- **Уже сделано и одобрено раньше**, не трогать:
  - звуки животных и летучие мыши стартуют после первого шага, сверчки звучат с самого начала;
  - дальний луч Люмоса (`beamReach 24`);
  - луна видна без Люмоса;
  - модель контроллера скрыта, подсказки XRI выключены.

## Как устроены руки (`PlayerHands.Build`, вызывается в `Awake`)
1. `BuildHand(model, left, parent, name, ref grip, out wrist)` ставит модель в «пространство кисти»:
   - запястье в (0,0,-0.08), пальцы по +Z, ладонь смотрит в -Y;
   - большой палец по -X у правой и по +X у левой;
   - масштаб по `handLength` (запястье → кончик среднего по костям).
   Кости ищет `JointName`. Радиусы фаланг меряет по мешу `MeasureRadii`.
2. Позу ставит один раз, затем `BakeMesh` переводит её в статичный меш. `CutHand` обрезает меш до кисти и 3 см предплечья.
3. **Правая (`Grip.Pointer`):**
   1. указательный ставится углами `indexBend`;
   2. `FitWand` подводит палочку под подушечку пальца, со сдвигом `indexPadSide` к большому пальцу. Затем наклоняет её,
      пока рукоять не упрётся в ладонь (зазор `PalmClearance` 2 мм);
   3. `HangFinger` опускает и подгибает средний, безымянный и мизинец до касания палочки или ладони;
   4. `PressThumb` ставит кончик большого пальца на бок палочки (`thumbTipBack`, `thumbTipAngle`).
   Итог: наклон палочки около 14°, пересечений рука/палочка больше 1 мм нет.
   Поворот кисти: `LookRotation(wandDir, backOfHandWanted) * Inverse(LookRotation(alongHand, backOfHand))`.
4. **Левая (`Grip.Open`):**
   - `BendFinger` задаёт абсолютные углы суставов `leftFingerBend`. Каждый угол отсчитывается от предыдущей кости,
     угол костяшки — от пястной кости.
   - Разведение пальцев: остаётся доля `leftFingerSpread` от исходного угла к среднему пальцу. Угол уменьшается,
     пока палец не коснётся соседа (`NeighbourGap`).
   - `AimThumb` масштабирует фаланги большого пальца вдоль длины (`leftThumbLength`: проксимальная, дистальная)
     и направляет его по `leftThumbAim` в пространстве левого контроллера. Пястная кость берёт половину поворота.
     Если палец задевает указательный, он отворачивается наружу.
   - В логе `BendFinger` печатает поворот от исходной позы модели, а не итоговый угол.
5. **Рукава:** `UpdateSleeves()` в `LateUpdate` перестраивает меш рукава каждый кадр (`WandMeshes.BentSleeve`).
   - Плечо: голова минус `shoulderDrop`, сдвиг вбок `shoulderWidth`.
   - Локоть ставит двухзвенная IK `SolveElbow`.
   - Манжета поворачивается к локтю, но не больше `maxWristBend`.

## Следующие шаги (только по команде пользователя)
1. **Уборка временного кода** (планировалась после одобрения рук; спросить пользователя):
   - удалить `Assets/Scripts/Editor/HandLab.cs` и `.meta`;
   - удалить `PlayerHands.PoseLog` и все строки `PoseLog += ...`;
   - удалить код, который больше не используется: `Grip.Fist`, ветку `fist` в `CloseFinger`, `CurlLimits`,
     диагональный хват (`CloseFinger`, `Offside`, блок spread для `!grip.fist && !grip.pointer && !grip.open`,
     `MaxSpread`, `CloseSteps`, `FirstTouch`).
     Перед удалением проверить ссылки: `TouchesPalm`, `PointerCurl`, тип `Curl`, `HandleGap`, `Capsule` и
     `SegmentSegmentDistance` используются живыми ветками.
   - После удаления: `refresh_unity` (compile) → `read_console`. Убедиться, что руки не изменились: до удаления снять
     рендеры, после удаления собрать руки в Play Mode или снять рендеры заново. Сцену не сохранять.
2. Пользователь сам не поднимал: на устройстве у света Люмоса в тумане видна круглая граница. Можно предложить смягчить.

## Временный инструмент HandLab (пока не удалён)
`Assets/Scripts/Editor/HandLab.cs`. Вызывать через `mcp__UnityMCP__execute_code`, compiler `codedom`:
- `HandLab.Rebuild()` собирает руки в edit mode;
- `HandLab.Render(path, mode)`:
  - mode 0 — обзор 3x2 (вид из головы и крупные планы правой);
  - mode 1 — правая кисть в 6 ракурсах без рукава;
  - mode 2 — то же для левой;
- `HandLab.RenderLeftInside(path)` — левая со стороны ладони: верхний ряд без рукава, нижний с рукавом;
- `HandLab.RenderReference(path, 0, 0.36f, 600, 500, 0.12f)` — правая для сравнения с фото;
- `HandLab.Measure(0f)` — вершины руки внутри рукояти;
- `HandLab.RaiseWand = true` поднимает палочку на 45° (вернуть false).
```csharp
string dir = "<SCRATCHPAD>/hands/"; System.IO.Directory.CreateDirectory(dir);
PlayerHands.PoseLog = ""; HandLab.Rebuild();
HandLab.Render(dir + "16_right_anatomy.png", 1);
HandLab.Render(dir + "16_left_anatomy.png", 2);
HandLab.RenderLeftInside(dir + "16_left_inside.png");
return PlayerHands.PoseLog;
```
После рендеров сцена грязная — см. «Как сохранять сцену».

Рендеры прошлой сессии (scratchpad, могут исчезнуть): `/private/tmp/claude-501/s/064697638452/scratchpad/hands/`:
- `13_vs_reference.png` — правая рядом с фото;
- `13_right_anatomy.png` — правая в 6 ракурсах;
- `15_left_inside.png`, `15_left_anatomy.png` — итоговая левая.

## Особенности инструментов
- `execute_code` с CodeDom — это C# 6: нет `out var` и т. п. Писать `UnityEngine.Object.Find...`, просто
  `Object` неоднозначен. Изменения полей — через `UnityEditor.SerializedObject`.
- После правки скриптов: `refresh_unity` (compile=request, mode=force, wait_for_ready) → `read_console` (errors).
- Сериализованные значения в памяти переживают перекомпиляцию. После смены значения по умолчанию в коде выставить
  поле и через SerializedObject, иначе рендер покажет старое значение.
- В Play Mode скрипты не перекомпилируются: сначала остановить Play.
- Unity MCP (CoplayDev v10.3.0, stdio): после перезапуска Unity пользователь сам запускает мост в
  Window → MCP for Unity. **Не нажимать и не советовать Configure / Configure All Detected Clients / Install Skills.**
- Сторонний код перед установкой проверять, версии фиксировать. Email пользователя никуда не отправлять.

## Съёмка со шлема
Quest подключён по adb (`adb devices`). Приложение `com.DefaultCompany.VRTemplate`.
Скрипт (положить в scratchpad, запускать в фоне: `zsh quest_capture.sh <минуты> 5 <папка>`):
```zsh
#!/bin/zsh
# Снимок каждые <interval> с, только пока шлем не спит и игра на переднем плане. Кадр 3664x1920, стерео.
mins=${1:-10}; int=${2:-5}; out=${3:?output dir}
mkdir -p "$out"; end=$(( $(date +%s) + mins * 60 )); n=0
while [ $(date +%s) -lt $end ]; do
  if adb get-state >/dev/null 2>&1 \
     && adb shell dumpsys power | grep -q "mWakefulness=Awake" \
     && adb shell dumpsys activity activities | grep -E "mResumedActivity|topResumedActivity" | grep -q "com.DefaultCompany.VRTemplate"; then
    n=$((n+1)); f="$out/q_$(date +%H%M%S).png"
    adb exec-out screencap -p > "$f" 2>/dev/null
    [ -s "$f" ] && echo "shot $n $f" || rm -f "$f"
  fi
  sleep "$int"
done
echo "done, $n shots"
```
- Лог Unity с устройства: в фоне
  `while true; do adb wait-for-device; adb logcat -v time -s 'Unity:*' >> <файл>; sleep 2; done`
  (при Build And Run adb отваливается с кодом 255, поэтому цикл). `ClassNotFoundException ... AssetPackManager`
  и `xrDiscoverSpacesMETA` — безобидный шум.
- Для просмотра уменьшать кадры: `sips -Z 1000 in.png --out out.png`. Руки удобно смотреть кропом из полного кадра.
- Если в игре вместо рук серые системные контроллеры с контуром кисти и кнопки не работают, значит у приложения
  отобран фокус ввода (состояние OpenXR VISIBLE, а не FOCUSED). Это не баг кода: нажать кнопку Meta и вернуться в игру.
