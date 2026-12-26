# Brickwing: project context (26 Dec 2026)

Naye session mein sabse pehle yeh file padho. Rules `AGENTS.md` mein hain.

## Game kya hai
- **Brickwing** (purana naam Blockfall Skies), studio **Gridwork Zero Games**. Unity 6000.6.5f1, URP. Folder, namespace aur shader names abhi bhi `BlockfallSkies` hain, jaan-boojh kar.
- Voxel air combat: 10 chapter ki story, Skirmish, aur Salvage Run (3 ladaiyan, 6 parts, 1 boss).
- **Abhi ka goal: itch.io par paid PC game.** Steam abhi nahi ($100 fee user ke liye mehengi hai). Mobile aur web baad mein.

## ABHI KA KAAM (yahin se shuru karo)
1. **itch.io:** naya Windows build + test, zip, page text, cover, screenshots, trailer. Build tabhi jab user bole. Account, payout aur tax ki details user khud bharega. itch.io AI ke istemal ke baare mein poochta hai, sach batana hai.
2. User se poochna: asli controller par vibration kaisi lagi, aur nayi takkar mushkil to nahi.

(Jo ho chuka hai woh `git log` mein dekho.)

## User ki pasand
- Jawab chhote, simple Hinglish mein, ek saaf agla kadam. Game ke andar ka text English.
- Sab kuch blocky voxel, par asli size/scale mein. Realistic ya smooth art nahi. (Studio logo ka apna hand-drawn look rahega.)
- Windows build sirf tab banao jab user bole.
- Dhamake, goli, missile, hit, flare, splash, bijli, baarish: BigSoundBank ki asli CC0 recordings, `Tools/build_sfx.py` se layer hokar `Resources/Audio/Sfx`. Baaki awaazein (engine, UI) `Sfx.cs` mein code se.
- Baarish: `Rainfall.cs` + `Rain.shader`, camera ke aas-paas 3 gehraiyon mein GPU boondein, camera ki speed ke hisaab se jhukti hain. Cutscene camera: `CameraRig` mein `Pace` (shot ki speed) aur `Swing` (mudte jahaaz ke peeche ghoomna) ki seema; user ko tez camera pasand nahi.
- Music (`Score.cs`): udaan mein 5 layers ek saath chalti hain (hawa, pulse, drums, brass, alarm); `Danger()` paas ke dushman, boss, missile, hit aur hull se tay karta hai kitni sunai dein. 3 dhun, har chapter ki apni key. Kahani ke khaas scenes `Score.Play` se Home/Grief/Finale chunte hain. Splash screen bilkul silent.
- HUD "AI generated" jaisa nahi lagna chahiye. Kirdaaron ki awaaz nahi: AI voices (Kokoro, Chatterbox) try kiye, user ko pasand nahi aaye, hata diye. Har dialogue par sirf user ki di hui radio chatter sound (`Resources/Audio/Chatter.wav`, `Sfx.Chatter`). Roshni aur flashes naram rakho (epilepsy).
- Cutscenes mein smooth transitions aur chalta camera, abrupt cuts nahi.

## Ho chuka hai
- Voxel look, lighting, blocky sky, island, paani, V shape ke chheente, particles, tootne wale planes aur buildings.
- Story dobara likhi, saare 10 chapters, cutscene cameras, word-by-word radio.
- High-G turn, poora barrel roll, target badalna (Tab / gamepad Y), landing gear, block trails, out-of-area 30 s timer.
- Naya menu, block font, radar aur hull, Chapters page, studio ink intro.
- Chapter 1 ke drones aur Chapter 2 aasaan kiye; EASY / NORMAL / HARD.
- Settings: GRAPHICS LOW / MEDIUM / HIGH, REDUCE FLASHING.

## 26 Dec 2026 ko kya hua (main baatein)
- **Awaaz:** AI voices banakar hata di, ab `chatter.mp3` shabdon ke saath bajti aur rukti hai. Dhamake, hathiyar aur baarish asli recordings se. Music khatre ke hisaab se 5 layers mein. Splash silent.
- **Chapter 1, 3, 4, 6:** naye cutscenes, hospital ke aas-paas gaon, bada jahaz badalon se, Chapter 6 mein asli landing.
- **Chapter 7:** jitne jets shuru mein dikhte hain utne hi udte hain, 19 hamla karte hain. Aakhri cutscene sirf ladai khatam hone par. Pehchaan ke liye chhoti screen par "REAL" / "COPY".
- **Chapter 9:** ferry ke baad shaant scene (beat 7), Varga ka jet beam mein ghuskar citadel bujhata hai (beat 5).
- **Chapter 10:** poora dobara bana. Beats ka kram: 0 jahaz utarta hai, 1 copies, 10 shaft tak raasta, 2 locks, 11 heart dikhna, 3 anchors, 4 heart phatna, 5 bhaagna, 6 tootkar girna + andhera + candles, 7 wings hilana, 8 landing, 13 rukna, 9 epilogue, 14 outro.
- **Outro:** `UI/Outro.cs`: jet, blocks se BRICKWING, ek-ek shabd, THE END, phir menu mein STORY COMPLETE.

- **Takkar:** ab kuch bhi aar-paar nahi hota. Seedhi takkar crash hai, halka chhoona ragad aur damage.
- **Naya objective:** upar wala text 2 s sunehra hokar flash karta hai (`GameHUD.NewOrder`). Popup banaya tha, user ne mana kiya.
- **Controller:** `Core/Rumble.cs` vibration, Settings mein ON/OFF. Main menu par "BEST EXPERIENCED WITH A CONTROLLER".
- **QA round:** scripted pilot ne dason chapters ending tak, Skirmish, aur Salvage Run boss tak khela.Saare jeete gaye, bina console error.

## Khaas cheezein jo dhyan rakhni hain
- `World/Obstacles.cs`: har frame nose, body aur wing tips aage tak jaanchta hai (buildings ke boxes, bade models ke MeshCollider, zameen, ped). Satah ki taraf 42 m/s (`FlightController.Fatal`) se tez = crash. Autopilot aur cutscene par lagu nahi. Naya bada model `Shaped` list mein jodo. HUD par takkar se pehle "PULL UP" (Chapter 10 ke andar band).
- `Clouds.Reveal(transform)`: cutscene mein bade jahaz ke saamne ka badal hat jata hai (`Dread` wale jahaz pehle badal se nikalte hain). Naye bade jahaz ke liye bhi yahi bulao.
- `World/Breakup.cs`: kisi bhi model ko asli tukdon mein todta hai (Gravity, Trail, Burn).
- `StoryMission.Figure` / `Actor`: log jointed hain (Walk, Face, Gaze, Wave, Hold = gale milna).
- `LandingGear.Dress`: zameen ke 4 m ke andar rakhe jet ko apne aap pahiyon par khada karta hai.
- `CameraRig.Hold()`: scene badalne se pehle purani tasveer pakadta hai, isliye cuts smooth hain.
- `WorldBuilder.PutOut(0..1)`: sheher ki saari lights bujhata hai.
- Cutscene mein bhi autopilot jet ko 175 m/s se chalata hai: haath se position badalte waqt yaad rakho.
- `Mathf.Pow` ko negative number mat do (sin(pi) zara sa negative hota hai): jet ka rotation NaN ho gaya tha.

## Performance (Unity editor, GTX 1650 Ti, 1080p se kam resolution)
| | LOW | MEDIUM | HIGH |
|---|---|---|---|
| FPS | 161 | 154 | 117 |
| Mesh memory | 686 MB | 1276 MB | 1276 MB |

- Minimum PC ka andaza (test nahi hua): GTX 1050 Ti 4 GB / RX 560, i5-6500 / Ryzen 3 1200, 8 GB RAM.

## Build
- `Build/Brickwing-Windows.zip` (46 MB, 26 Dec 2026 raat 1:45) **purana hai**: aaj ke saare badlav isme nahi hain. Git mein nahi hai. Intro, menu aur Chapter 1 ka takeoff build mein chala, bina error ke.
- Build ke dauraan kuch Unity settings files badli (font asset, `Assets/Settings`, `ProjectSettings`). Woh aur `BlockfallSkies.slnx` jaan-boojh kar commit nahi kiye.

## Faisla baaki
- **Unity anonymous sign-in** (`Assets/PlayerAuthentication/PlayerAuthentication.cs`): har launch par Unity server se judta hai, par game ke scripts ise use nahi karte. Hatane ki salah di hai, user ka jawab baaki. `Assets/LiveOps` aur `Assets/PlayerSave` isi par tike hain. Hatane ke baad zip dobara banani hogi.

## Bechne ka plan (itch.io)
- User ne faisla kiya: itch.io par **paid** game. Sujhaav (user ne abhi pakka nahi kiya): $4.99 ke aas-paas, Chapter 1-2 ka free demo, Steam baad mein itch.io ki kamai se.
- itch.io par log kam hain, isliye Shorts / Reels / Reddit clips chahiye honge.

## Test nahi hua / release se pehle zaroori
- Asli gamepad, touch, doosre PC, poora chapter build mein. Awaazein Claude ne suni nahi hain.
- Flashing test aur start par warning ("epilepsy safe" mat kehna), "Brickwing" ka trademark check, privacy policy (agar sign-in raha).
- Editor mein user ki progress: Chapter 1-10 DONE, salvage 1782. Har test se pehle save aur baad mein wapas karo (`prefs.sh`: savep / loadp).

## Claude ke liye kaam ki baatein
- `unity` CLI se khula hua editor chalta hai. Play mode ke dauraan `Assets` mein edit ya recompile mat karo. User ke Unity editors kabhi band mat karo.
- Models: `Tools/build_models.py` (Blender 5.3). Font: `Tools/build_font.js`. Logo: `Tools/build_logo.js`.
- Compile pehle, alag se: `. ./play.sh; build`. Scene ki tasveerein: `run.sh TAG CHAPTER COUNT GAP BEAT "x,y,z" SPEED "SETUP"` (`DELAY=sec` pehle), nateeja `TAG.jpg`. Saare chapters: `all.sh`.
- QA pilot: `qa4.sh 6 3 <chapter>` ek chapter shuru se end tak khelta hai (landing bhi), haar ki wajah aur errors likhta hai, progress wapas rakhta hai. Ek baar mein ek chapter chalao. Salvage Run: `qa_c.sh`. **`sr2.sh` mat chalana, woh story progress mita deta hai.**
- Test scripts (`play.sh`, `run.sh`, `shots.sh`, `prefs.sh`, `all.sh`, `r4.sh` scripted pilot, `perf.sh`) `C:/Users/aksha/AppData/Local/Temp/claude/s/707645030304/scratchpad` mein hain; temp folder hai, saaf ho sakta hai.
