# Highland Coasts: Calibration Screen Guidelines

**Owner:** Cullen Scott (UX & Interaction)
**Reference build:** `reference_build/index.html`. Open it in a browser and press Start walkthrough. It plays one full calibration pass and is the source of truth for layout, motion and timing. Every number in this doc is also in `calibration_config.json`.

---

## 1. Principles

- **Never ask for a long hold.** Players are recovering from strokes. The demo shows only a brief beat at key poses (0.5 s).
- **A person in the room paces the take.** The facilitator calls the pauses out loud and ends each take. The game doesn't time the player.
- **The player decides when to start.** Nothing auto-advances into a recording. A clap starts every attempt.
- **Calm, not loud.** No flashing, no alarms, no red error states. Cues fade in and breathe slowly.
- **One take per movement.** Movements are not split into parts. Each one is recorded once, start to finish.
- **Show, then do.** The demo and the player's live skeleton sit side by side at the same size, so the player compares pose to pose.
- **Buddy's words are ours.** This doc defines *when* Buddy speaks. *What* he says and how he sounds come from the team's own dialogue and voice system.

---

## 2. Screen structure (1920 × 1080)

| Region | Position (x, y) | Size | Contents |
|---|---|---|---|
| Buddy portrait | 96, 56 | 318 × 428 | `Wood_Board_Pale`, bird portrait (placeholder circle), "Buddy" + "your guide". Rotated −1° |
| Companion text box | 40, 520 | 462 × 312 | `Companion_TextBox_Pale`; speaker name + Buddy's current line (inner padding ~46 px) |
| "Watch Buddy" label | 556, 44 | n/a | Label above the demo panel |
| Demo panel | 546, 96 | 470 × 896 | `Paper_Panel_Cropped` + looping demo animation; rotated −0.6°, pin at top centre |
| "You" label | 1056, 44 | n/a | Label above the skeleton panel |
| Skeleton panel | 1046, 96 | 470 × 896 | Live tracked skeleton, status tag, countdown, form cue, "Got it" stamp, activity bar |
| Movement info | 1556, 56 | 330 wide | "Movement 1 of N", movement name, seated/standing tag, list of movements |
| Clap cue | 1530, 850 | 370 × 96 | `Ring_10` + `Clap_Icon` + "Clap when you're ready" |
| Reassurance line | 1556, 960 | 330 wide | "or take a breath first, there's no rush" |
| Saved card | centred over both panels | ~560 wide | "<Movement> saved" on paper (`Paper_Dropdown`), rotated −1.5° |

Positions are top-left corners on a 1920 × 1080 canvas (Canvas Scaler: Scale With Screen Size, 1920 × 1080, match 0.5).

### Suggested hierarchy (Unity uGUI)
Build as real objects in a prefab so anyone can move them in the editor. Scripts only switch states; they never position anything.

```
CalibrationCanvas (Canvas, Scaler 1920×1080)
├── Background
├── Guide
│   ├── PortraitBoard (Image: Wood_Board_Pale)
│   │   ├── Portrait (Image, bird art)
│   │   ├── Name (TMP "Buddy")
│   │   └── Role (TMP "your guide")
│   └── TextBox (Image: Companion_TextBox_Pale)
│       ├── Speaker (TMP "Buddy")
│       └── Line (TMP, fed by the dialogue system)
├── DemoPanel
│   ├── Label (TMP "Watch Buddy")
│   ├── Paper (Image: Paper_Panel_Cropped)
│   ├── Video (RawImage ← VideoPlayer RenderTexture)
│   └── Pin
├── SkeletonPanel
│   ├── Label (TMP "You")
│   ├── Skeleton (live tracking view, CanvasGroup for dimming)
│   ├── StatusTag (Live / Recording)
│   ├── Countdown (TMP 3-2-1)
│   ├── FormCue (Arrow_Up + short text)
│   ├── GotIt (stamp)
│   └── ActivityBar (recording indicator, not a timer)
├── MovementInfo
│   ├── Count (TMP "Movement 1 of N")
│   ├── Name (TMP)
│   ├── ModeTag (TMP "seated" / "standing")
│   └── MovementList (one row per movement)
├── ClapCue (Ring_10 + Clap_Icon + TMP)
├── Reassurance (TMP)
└── SavedCard
```

---

## 3. States and visual cues

**Skeleton panel**

| State | Skeleton | Tag | Extras |
|---|---|---|---|
| Idle (watching demo) | 28% opacity, very slight sway (5 px, 3.2 s) | "Live" (sky dot, slow blink) | none |
| Countdown | 100% (0.6 s fade up) | "Live" | 3-2-1, 0.8 s each; each number pops from 135% to 100% and fades |
| Recording | 100% | "Recording" (clay dot, blinking 1.2 s) | Activity bar: a short gold segment drifting back and forth (1.8 s). **Not a progress bar or timer.** Optional form cue |
| Saved | 100%, then back to idle | none | "Got it" stamp (leaf green, −4°, springs in) for 1.5 s |

**Form cue** (optional, during recording): one arrow + 2–4 words near the top of the skeleton panel (e.g. "Sweep a little wider"), arrow nudging up and down (1 s). Show it once, for about 1.6 s. Thresholds are up to the tech team.

**Movement list rows:** upcoming (50% opacity), current (white highlight, clay-coloured number ring), done (leaf-green filled circle with check).

**Clap cue:** hidden → fades and rises in (0.6 s) → slow breathing scale to 103.5% (2.4 s cycle) → small "clap" pop on the icon when the clap is detected → hides. The reassurance line fades in with it.

**Saved card:** fades in (0.5 s) with a slight scale spring.

---

## 4. Flow for each movement

| Step | What happens | Advances when |
|---|---|---|
| 1. Demo | Demo loops the whole movement, pausing 0.5 s at each key pose. Skeleton idle (dimmed). Dialogue: `calib_demo_intro` | About 2 full loops have played (min 6 s), and the intro line has finished |
| 2. Ready | Dialogue: `calib_ready`. Clap cue + reassurance line fade in. Demo keeps looping | Player claps |
| 3. Countdown | Skeleton brightens; 3-2-1. Dialogue: `calib_countdown` | 3 × 0.8 s |
| 4. Recording | Tag → Recording; activity bar runs. Facilitator calls the pauses out loud. Dialogue: `calib_recording`; optional `calib_form_cue` + form cue | **Facilitator ends the take** (their own input, not the clap) |
| 5. Saved | "Got it" stamp; list row checks off. Dialogue: `calib_take_saved`. Then skeleton returns to idle and the "<Movement> saved" card shows. Dialogue: `calib_movement_done` | ~1.5 s stamp, ~2.4 s card |
| 6. Next | Clap cue reads "Clap for the next movement" | Player claps → back to step 1 for the next movement |
| 7. Finish | After the last movement: dialogue `calib_all_done`, clap cue reads "Clap to head to the gondola", then `calib_exit` and fade to hub | Player claps |

**Rules**
- Show the clap cue only after the current Buddy line has finished, so the player isn't asked to act mid-sentence.
- The clap only starts things (attempts, next movement, exit). It never ends a take.
- Recording has no fixed length. The demo's beats are for showing the shape only.

---

## 5. Companion dialogue moments

Buddy's lines come from the team's dialogue and voice system (persona, voice and the player's companion settings). The calibration screen only fires these moments and shows whatever line comes back in the text box. The reference build shows each moment's name next to "Buddy" with placeholder text.

| Moment ID | Fires when | Line should… | Data available |
|---|---|---|---|
| `calib_demo_intro` | A movement's demo starts | Introduce the movement and invite the player to watch | movement name, index, total, seated/standing |
| `calib_ready` | Demo has looped enough | Describe the whole movement in one line and invite a clap | movement name, short description |
| `calib_countdown` | 3-2-1 starts | Short and calm (or silence) | n/a |
| `calib_recording` | Recording starts | Encourage an easy, own-pace attempt. **Don't mention pausing**; the facilitator handles pacing | movement name |
| `calib_form_cue` | Optional, when the player is under range | Gentle encouragement to reach a little further | which cue |
| `calib_take_saved` | Facilitator ends the take | Brief praise | movement name |
| `calib_movement_done` | Saved card shows (not last movement) | Wrap up this movement | movement name, next movement |
| `calib_all_done` | Saved card shows (last movement) | Celebrate finishing calibration | n/a |
| `calib_exit` | Player claps to leave | Send-off toward the gondola | n/a |

Keep lines short enough to fit the text box (about 3–4 lines at 30 px). If a line is voiced, the text can type out alongside the audio.

---

## 6. Inputs

| Input | Who | Used for |
|---|---|---|
| Clap (universal confirm) | Player | Start an attempt, go to the next movement, leave calibration |
| End take (key or device TBD) | Facilitator | Ends the current recording |

In the reference build: **Space** = clap, **Enter** = end take.

---

## 7. Visual style

- **Mood:** light and pastel. Soft sky-to-sand gradient background (`#dbe8f1` → `#e8eee6` → `#f1e6cc`); no dark screens.
- **Palette:** bark `#2F1F0F` (text, line art), wood `#56371B`, moss `#4E5419`, leaf `#7C952E` (done, Got it), parchment `#E0CAA0`, sky `#598DB9` (live skeleton, Live dot), clay `#D36715` (current item, recording dot, form-cue arrow), gold `#DBB81F` (activity bar).
- **Type:** Love Ya Like A Sister for names, labels, list rows, cues and big numbers; Goudy Bookletter 1911 for Buddy's lines and small text. Both are free on Google Fonts.
- **Sizes at 1080p:** movement name 50 px; labels 30 px; companion line 30 px; speaker 22 px; list rows 25 px; clap cue 30 px; reassurance 19 px; countdown 260 px; Got it 54 px.
- **Materials:** pale wood for small frames and boards, crumpled paper for large panels. Soft warm shadows (bark at ~25–30% opacity), never black.
- **Demo animation look:** line art sits on the paper. The reference build uses `_ink` versions of the animations with the paper background removed, layered over `Paper_Panel_Cropped`. A multiply blend or a line-art-only export works.

---

## 8. Assets in this folder

| File | Use |
|---|---|
| `assets/Wood_Board_Pale@300x.png` | Portrait board (960 × 1290, transparent) |
| `assets/Companion_TextBox_Pale.png` | Companion text box, cropped to the frame (880 × 593) |
| `assets/Companion_Text_Pale_FullCanvas.png` | Same frame on its original 1920 × 1080 canvas |
| `assets/Paper_Panel_Cropped.png` | Demo panel paper (cropped inside the torn edges) |
| `assets/Paper_Dropdown.png` | Saved card paper (original, with torn edges) |
| `assets/Ring_10.png` | Sketched ring for the clap cue |
| `assets/Clap_Icon.svg` / `.png` | Clap icon |
| `assets/Arrow_Up.svg` / `.png` | Form-cue arrow |
| `timing_sheets/` | Key-pose (pause point) times for each animation |
| `references/` | Screenshots of each state |

**Animations** live in the shared `Games for Good/Calibration_Animations/` folder (640 × 1220, 12 fps, seamless loops, seated and standing). They aren't copied here because the final calibration set hasn't been picked. Elbow Extension and Single Leg Stance animate the figure's left side; mirror them for the other side.

---

## 9. Open items

- Final list of calibration movements (seated-only vs can-stand sets), and their key-pose times.
- Bird portrait art for the board.
- Form-cue thresholds: when a cue appears and what counts as "in range" (tech team).
- Facilitator input for ending a take: which key or device.
- Dialogue lines and voice for each moment in section 5.
