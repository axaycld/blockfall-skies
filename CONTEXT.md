# Brickwing: project context (26 Dec 2026)

Naye session mein sabse pehle yeh file padho. Rules `AGENTS.md` mein hain.

## Game kya hai
- **Brickwing** (purana naam Blockfall Skies), studio **Gridwork Zero Games**. Unity 6000.6.5f1, URP. Folder, namespace aur shader names abhi bhi `BlockfallSkies` hain, jaan-boojh kar.
- Voxel air combat: 10 chapter ki story, Skirmish, aur Salvage Run (3 ladaiyan, 6 parts, 1 boss).
- **Abhi ka goal: PC demo.** Mobile aur web baad mein.

## User ki pasand
- Jawab chhote, simple Hinglish mein, ek saaf agla kadam. Game ke andar ka text English.
- Sab kuch blocky voxel, par asli size/scale mein. Realistic ya smooth art nahi. (Studio logo ka apna hand-drawn look rahega.)
- Windows build sirf tab banao jab user bole.
- HUD "AI generated" jaisa nahi lagna chahiye. Radio blips halke rakho. Roshni aur flashes naram rakho (epilepsy).
- Cutscenes mein smooth transitions aur chalta camera, abrupt cuts nahi.

## Ho chuka hai
- Voxel look, lighting, blocky sky, island, paani, V shape ke chheente, particles, tootne wale planes aur buildings.
- Story dobara likhi, saare 10 chapters, cutscene cameras, word-by-word radio.
- High-G turn, poora barrel roll, target badalna (Tab / gamepad Y), landing gear, block trails, out-of-area 30 s timer.
- Naya menu, block font, radar aur hull, Chapters page, studio ink intro.
- Chapter 1 ke drones aur Chapter 2 aasaan kiye; EASY / NORMAL / HARD.
- Settings: GRAPHICS LOW / MEDIUM / HIGH, REDUCE FLASHING.
- Chapter 1 ki asli radio voices (47 lines, 6 characters, mood ke saath). Baaki chapters mein abhi halke blips.

## Performance (Unity editor, GTX 1650 Ti, 1080p se kam resolution)
| | LOW | MEDIUM | HIGH |
|---|---|---|---|
| FPS | 161 | 154 | 117 |
| Mesh memory | 686 MB | 1276 MB | 1276 MB |

- Minimum PC ka andaza (test nahi hua): GTX 1050 Ti 4 GB / RX 560, i5-6500 / Ryzen 3 1200, 8 GB RAM.

## Build
- `Build/Brickwing-Windows.zip` (46 MB, 26 Dec 2026), git mein nahi hai. Intro, menu aur Chapter 1 ka takeoff build mein chala, bina error ke.
- Build ke dauraan kuch Unity settings files badli (font asset, `Assets/Settings`, `ProjectSettings`). Woh aur `BlockfallSkies.slnx` jaan-boojh kar commit nahi kiye.

## Faisla baaki
- **Unity anonymous sign-in** (`Assets/PlayerAuthentication/PlayerAuthentication.cs`): har launch par Unity server se judta hai, par game ke scripts ise use nahi karte. Hatane ki salah di hai, user ka jawab baaki. `Assets/LiveOps` aur `Assets/PlayerSave` isi par tike hain. Hatane ke baad zip dobara banani hogi.

## Agla kaam (sujhaav, abhi maanga nahi gaya)
1. Build 3-5 doston ko dena: kahan atke, kahan bore hue, FPS, graphics card.
2. Jo dikkat 2-3 logon ko aaye, pehle woh theek karna.
3. Demo ka size: Chapter 1-3 + ek Salvage Run + "Wishlist on Steam" screen.
4. Steam page, trailer, Next Fest.
5. Duniya ki mesh memory aur kam karna (chhote vertex formats).

## Test nahi hua / release se pehle zaroori
- Asli gamepad, touch, doosre PC, poora chapter build mein. Awaazein Claude ne suni nahi hain.
- Flashing test aur start par warning ("epilepsy safe" mat kehna), "Brickwing" ka trademark check, privacy policy (agar sign-in raha).
- Editor mein saved difficulty EASY hai, aur tests ne story/salvage progress badal di hai.

## Claude ke liye kaam ki baatein
- `unity` CLI se khula hua editor chalta hai. Play mode ke dauraan `Assets` mein edit ya recompile mat karo. User ke Unity editors kabhi band mat karo.
- Models: `Tools/build_models.py` (Blender 5.3). Font: `Tools/build_font.js`. Logo: `Tools/build_logo.js`.
- Voices: `Tools/build_voices.py` (Blender ka Python, offline Kokoro + sherpa-onnx, Apache 2.0). Kaise chalana hai file ke upar likha hai. Awaaz `CAST` mein, mood `MOODS` mein, har line ka acting `DIRECTION` mein. Naya chapter: `CHAPTERS` mein file jodo. Line ka text badla to voice dobara banani hogi, warna blips bajenge.
- Steam par AI se bani voices ka zikr karna zaroori hai.
- Purane test scripts (`play.sh`, `r4.sh` scripted pilot, `perf.sh`) `C:/Users/aksha/AppData/Local/Temp/claude/s/707645030304/scratchpad` mein hain; temp folder hai, saaf ho sakta hai.
