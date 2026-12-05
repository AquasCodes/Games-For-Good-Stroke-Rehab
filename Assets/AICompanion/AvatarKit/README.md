# AI Avatar Kit 2 — student starter scripts

Drop-in scripts so you spend your time on **your character**, not on plumbing.

Nothing in here is specific to any one character. Your character lives in a
**Persona asset** you create in the Inspector — you should never need to open a
`.cs` file to change who they are. If you find yourself wanting to, tell me;
that's a bug in this kit.

**Video tutorials:** https://www.youtube.com/watch?v=jfufUyrpeXc&list=PLd7LNbaxaaFQ&index=3

---

## What's new in Kit 2

| New | What it means for you |
|---|---|
| **Keys on a Worker** | Your API keys live on your own small Cloudflare server, not in the app. This is what makes **phone and web builds** safe. |
| **Live talk** | One open line, no button. She answers fast, and you can talk over her to cut in. OpenAI Realtime, or an ElevenLabs agent for a cloned voice. |
| **Talk / Text chooser** | A start screen: TALK (speak and listen) or TEXT (type and read). Text needs no microphone and makes no sound. |
| **Tasks** (`AvatarActions`) | The avatar can ask your game to *do* things: change scene, open a link, play a tutorial. No code for simple cases. |
| **Notes in live talk** | In live talk she looks in your knowledge notes only when a question needs a fact. |
| **Phone builds** | One menu gets the project ready for Android and iPhone. The UI grows on phones and keeps clear of the notch. |
| **Web builds** | The microphone and live talk work in a browser. |
| **"Which key" read-out** | The top-right corner shows which key each call uses, as it happens. |
| **Restyle with no code** | Every colour, size, font and word of the UI is a box in the Inspector (`AvatarBrain` > `LOOK AND WORDS`). |

The full list of changes and fixes is in **`CHANGES.md`**.

**Moving from Kit 1?** Close Unity. Replace your `Assets/AvatarKit` folder with
this one. Then follow steps 2, 4 and 6 below. Your Persona asset still works.

---

## Setup (about 15 minutes)

### 1. Copy the kit in
Drag the `AvatarKit 2` folder into your Unity project's `Assets` folder.
(Rename it to `AvatarKit` if you like. The name does not matter.)

### 2. Give your keys a safe home (the Worker)

A key packed into an app can be pulled out. So the app never holds your key.
It asks your Worker, and the Worker adds the key on the way out.

```
app  --(app password)-->  your Worker  --(your real key)-->  OpenAI / ElevenLabs
```

1. Make a free account at **cloudflare.com**.
2. Go to **Workers & Pages → Create → Create Worker**. Give it a name (for example `avatar-proxy`). Deploy it.
3. Press **Edit code**. Delete what is there. Paste in **`worker.js`** from this repo. Press **Deploy**.
4. Go to the Worker's **Settings → Variables and Secrets**. Add three **Secrets**:

   | Name | Value |
   |---|---|
   | `OPENAI_API_KEY` | your OpenAI key |
   | `ELEVENLABS_API_KEY` | your ElevenLabs key (only if you use ElevenLabs) |
   | `APP_KEY` | a password you make up. It is **not** an API key. |

5. Copy the Worker's address, for example `https://avatar-proxy.yourname.workers.dev`.

The names must be spelled exactly like this. The Worker only lets through the
calls the kit needs, so nobody can use your key for something else.

> **The app password is not a secret forever.** It is packed into your app, so
> a determined person could find it. That is OK: it is easy to change. If your
> bill looks strange, make a new `APP_KEY` on the Worker and in the app.
> **Never** put your real API key in the app or in a scene.

**Just testing in the Editor?** The old Kit 1 way still works there: set
`AvatarConnection` → **Key Home = Key File** and put your key in
`avatar_key.txt` next to your `Assets` folder (add it to `.gitignore`).
This does **not** work in a phone or web build.

### 3. Get your character into the scene
Your model needs, at minimum:
- **A rigged skeleton with standard bone names** (Mixamo / Avaturn / Ready Player Me: Hips, Spine, Head, LeftArm …). **FBX:** select the model file → Rig → Animation Type → **Humanoid** → Apply. **glTF/.glb:** nothing to set — the setup command builds the Humanoid rig for you (glTF files arrive with no Animator).
- **No rig at all?** (a static mesh) Still fine: voice, brain, memory, knowledge and the speech bubble all work. You only lose head/body motion and the mouth.
- **Blendshapes** for the mouth (at least one "jaw open" shape) — *nice to have*. Without them she can't open her mouth, so the kit nods her head in time with her voice instead. It still reads as talking.

No model yet? [avaturn.me](https://avaturn.me) makes a rigged avatar from a
selfie. Pick a **T2** body if you want mouth blendshapes (T1 bodies have a static
face). It downloads as `.glb`, which Unity needs one free package to read:
**Package Manager → ＋ → Install package by name → `com.unity.cloud.gltfast`**.
Model not rigged at all ("missing Hips" / "Bones I could not find")?
Auto-rig it free at mixamo.com — body only, it adds no face shapes.

### 4. Wire it up
Select your character in the Hierarchy, then:

**Tools → AI Avatar → Set Up Selected Character**

That adds and connects everything, including `AvatarConnection`, `AvatarLive`
and `AvatarActions`.

Then select the **AvatarConnection** component and fill in:
- **Key Home** = Worker
- **Worker Url** = your Worker address from step 2
- **App Password** = the `APP_KEY` you made up

Then run **Tools → AI Avatar → Health Check**. It tells you in plain language
what's still missing.

### 5. Create your character
Right-click in the Project window → **Create → AI Avatar → Character Persona**.

Fill it in, then drag it onto the **AvatarBrain** component.

### 6. Build the knowledge index (one time)
**Tools → AI Avatar → Build Knowledge Index**. Run it again each time you
change your notes in `Assets/Knowledge`. (The index now goes into
`Assets/Resources`, so it is packed inside your builds.)

### 7. Press Play
You see the start screen. Pick **TALK** or **TEXT**. Your character greets you.

---

## How people chat

All on **AvatarBrain → HOW PEOPLE CHAT**:

| Setting | Choices |
|---|---|
| **Start Mode** | **Ask** = start screen with TALK and TEXT cards (best for an app other people use). **Talk** = straight to voice. **Text** = straight to typing. |
| **Talk Engine** (Talk mode only) | **Three Calls** = hold the button, speak, let go. Ears → brain → voice. There is a wait, but you can see each step, and it is cheaper. **Live** = one open line, no button, fast, and you can cut in. Costs more per minute. |
| **Allow Mode Switch** | Shows a small button to change between Talk and Text while the app runs. |
| **Text Mode Speaks Aloud** | Off = Text mode is silent (good for a busy place). |

One key does all of it. Text mode is a plain chat call. Live talk is a live line.

### Live talk (AvatarLive)
- **Provider: OpenAI** — pick the model and voice in the Inspector.
- **Provider: ElevenLabs Agent** — for a cloned voice. Make an agent on
  elevenlabs.io, publish it, and paste its **Agent ID**. Then run
  **Tools → AI Avatar → Add Notes And Actions To My ElevenLabs Agent** one time,
  so the agent can read your notes and use your tasks.
- **Cutting in** — talk over her and she stops. If she keeps stopping
  *herself*, raise **Cut In Loudness** (see *When it doesn't work*).

### Tasks (AvatarActions)
The avatar never does a task by itself. It **asks your game** to do it.
1. On **AvatarActions**, press **+** under Actions. Type a name, and *when* to use it.
2. Under **What the game does**, press **+**, drag in any object, and pick what it does.
   Ready-made: **LoadScene**, **OpenLink**, **SetFactFromText**.
3. Facts: your game calls `SetFact("friends invited", "3")` and she can answer
   "How many friends did I invite?"

Works in Three Calls, Text and Live.

---

## Phone and web builds

### Android
1. Install the **Android Build Support** module in Unity Hub.
2. **File → Build Profiles** → Android → **Switch Platform**.
3. **Tools → AI Avatar → Get Ready For A Phone Build**. It asks before it
   changes anything. It puts your avatar scene first in the build list, sets
   Internet Access to **Require**, sets a 64-bit build (IL2CPP + ARM64), and
   checks that your keys are on the Worker.
4. **Player Settings → Company Name, Product Name**, and turn off
   *Override Default Package Name* so you get a real package name
   (for example `com.yourname.avatardemo`). Unity's template name will not do.
5. On the phone: turn on **Developer options** and **USB debugging**. Plug it in.
6. **Build And Run**.

### iPhone
You need a **Mac** with Xcode for the last part.
1. Install the **iOS Build Support** module. Switch Platform to iOS.
2. Run **Get Ready For A Phone Build**. It also fills in the
   "why we need the microphone" sentence that iPhone requires.
3. **Build**. Unity writes an **Xcode project** (this part works on Windows).
4. On a Mac: open the project in Xcode, sign in with your Apple ID under
   *Signing & Capabilities*, plug in the iPhone, and press Run.

### Web (WebGL)
1. Install the **Web Build Support** module. Switch Platform to Web.
2. The page must be on **https** (or `localhost`), or the browser blocks the microphone.
3. The browser asks for the microphone. Press **Allow**.
4. In a web build, the Three Calls engine is push-to-talk only. Live talk uses
   the browser's own echo removal.

---

## What each script does

| Script | Job |
|---|---|
| `CharacterPersona.cs` | **Your character, as an asset.** Name, greeting, system prompt, voice, model settings. |
| `AvatarBrain.cs` | The conversation loop, short-term memory, the Talk/Text modes and all the on-screen UI (`LOOK AND WORDS`). |
| `AvatarConnection.cs` | **New.** Where the keys live (Worker or Key File), your Worker address and app password, and every link the kit calls. |
| `AvatarLive.cs` | **New.** Live talk over one open line: OpenAI Realtime or an ElevenLabs agent. Cutting in. |
| `AvatarActions.cs` | **New.** Tasks the avatar can ask the game to do, and facts the game knows. |
| `AvatarVoiceAPI.cs` | The three web requests: transcribe, chat, speak (OpenAI or ElevenLabs). Goes through the Worker. |
| `AvatarVoice.cs` | **Her voice** in Three Calls and Text mode. A dropdown: OpenAI or ElevenLabs. Paste a Voice ID for any ElevenLabs voice, including a clone. |
| `AvatarWav.cs` | AudioClip ⇄ WAV bytes, both directions. |
| `AvatarMemory.cs` | **Long-term memory** — she remembers you across sessions, in a text file you can open. The enable checkbox is the privacy toggle. |
| `AvatarKnowledge.cs` | **Vetted knowledge (RAG)** — she answers facts from your `Assets/Knowledge` documents, not from guesses. |
| `AvatarLipSync.cs` | Turns audio into mouth movement. |
| `AvatarBody.cs` | Blinking, head look-at, breathing, gestures, the talking head-nod. Sets your Animator Controller's `Talking` / `Listening` bools if they exist. |
| `AvatarSpeechBubble.cs` | A speech bubble by her head that reveals her words as she speaks. Text mode uses it for replies. |
| `Plugins/WebGL/AvatarLiveWeb.jslib` | **New.** Live talk in a browser (opens the line, reads the mic, plays her voice). |
| `Editor/AvatarSetupWizard.cs` | The one-click setup and health check. |
| `Editor/AvatarPhoneCheck.cs` | **New.** **Tools → AI Avatar → Get Ready For A Phone Build.** |
| `Editor/AvatarAgentNotesTool.cs` | **New.** **Tools → AI Avatar → Add Notes And Actions To My ElevenLabs Agent.** |
| `Editor/AvatarVoiceEditor.cs` | The AvatarVoice Inspector: shows only the boxes for the provider you picked. |
| `Editor/GltfHumanoidBuilder.cs` | Builds a Humanoid Avatar + Animator for glTF characters (**Tools → AI Avatar → Make Selected Character Humanoid (glTF)**; setup calls it for you). |
| `Editor/KnowledgeIndexer.cs` | **Tools → AI Avatar → Build Knowledge Index** — chunks + embeds your knowledge files. |
| `KnowledgeSample/` | Example knowledge files to copy into `Assets/Knowledge` — including the deliberate booby trap. |

---

## The mental model

An AI avatar in **Three Calls** mode is **four web requests and a wave file**:

```
hold key → mic → WAV → [transcribe] → text
                                        ↓
                    [embed] → nearest knowledge chunks ─┐
                                        ↓               ↓
                 [chat + persona + memory + chunks + history] → reply
                                        ↓
                                    [speak] → WAV → AudioSource
                                                        ↓
                                              loudness → mouth
```

**Live** mode folds the three boxes into one open line:

```
mic ──── your voice goes up ────→ [live model] ──── her voice comes down ───→ speaker
                                       │
                         "look in my notes" / "do a task" → your app answers
```

Those boxes are somebody else's server, plus a bit of maths on your machine.
That's the whole trick — and everything the kit adds (persona, memory,
knowledge) is the **same move made three times: choosing text to put in the
context window** before the model answers. The industry calls that job
*context engineering*.

**Where does the memory live?** Two places, and the difference is worth
understanding:

- **Short-term** — a list in RAM inside `AvatarBrain`. It vanishes when you
  press Stop. The illusion of a continuous conversation comes from
  **re-sending the whole transcript with every request.**
- **Long-term** — `AvatarMemory` journals every exchange to disk instantly,
  then a background call distils it into `{yourcharacter}_memory.md` next to
  the project (visible, editable, gitignored — add `*_memory.md` and
  `*_pending.txt` to `.gitignore`). Those notes ride the system prompt on
  every call, and at launch she **greets you from what she remembers.**
  Memory is not a database — it's string concatenation into the context window.

The honest caveat, worth saying in any demo: the memory files live on your
machine and nowhere else — delete them and she has genuinely forgotten. But
every conversation turn is still **processed** by the model provider's API.
Where memory is *stored* is your choice; where words are *processed* is theirs.
That's why the `AvatarMemory` enable checkbox exists: unticked, she keeps
nothing, and you have an anonymous companion.

---

## Making it yours

Everything below is on the Persona asset or the components — no code:

| You want | Change |
|---|---|
| A different personality | `systemPrompt` on the Persona |
| A different voice | `AvatarVoice` → **Provider** → pick a voice. Live talk: `AvatarLive` → voice |
| An ElevenLabs or cloned voice | `AvatarVoice` → Provider **ElevenLabs** → paste the **Voice ID**. Live talk: an ElevenLabs agent |
| How the voice is *delivered* | `AvatarVoice` → `voiceDirection` (an acting note, not words — OpenAI only) |
| A different look for the UI | `AvatarBrain` → `LOOK AND WORDS` |
| Start straight in Talk or Text | `AvatarBrain` → `Start Mode` |
| The avatar does things in the game | `AvatarActions` → Actions |
| Shorter / longer replies | `maxTokens`, and the "keep replies short" rule in the prompt |
| More/less unpredictable | `temperature` (0.8–0.9 suits most characters) |
| A newer model refuses `temperature` or `max_tokens` | Persona → `Send Temperature` off / `New Token Limit Name` on |
| Longer short-term memory | `memoryTurns` (costs more per message) |
| Fresher long-term notes | `AvatarMemory` → `updateEveryExchanges` (smaller = more API calls) |
| She should forget someone | Right-click `AvatarMemory` → **Memory: Clear** (archives, never destroys) |
| An anonymous companion | Untick the `AvatarMemory` component — nothing is ever kept |
| Facts she must get right | Write them in `Assets/Knowledge/*.md`, rebuild the index, keep `useKnowledge` on |
| The hallucination A/B demo | Persona → `useKnowledge` off / on, same question |
| See what she retrieved | `AvatarBrain` → `showKnowledgePanel` (on-screen sources + scores) |
| Mouth moves too much/little | `AvatarLipSync` → `gain` |
| More/less head tracking | `AvatarBody` → `headLookWeight` |
| Another language | Say so in the system prompt: `"Hablas español."` |

---

## When it doesn't work

Run **Tools → AI Avatar → Health Check** first. Then:

**She keeps cutting herself off (live talk, mostly on a phone).**
She hears her own voice from the speaker and thinks it is you. On
`AvatarLive`, raise **Cut In Loudness**. A computer with speakers needs about
1.6. A phone needs more, because its speaker is right next to its microphone:
try **6 to 15**. Turn on **Log Cut In Meter** to see the numbers in the Console.
With headphones, tick **Wearing Headphones** instead. You can always press the
talk button to cut in.

**"Forbidden" (403) in the Console.**
The app password on `AvatarConnection` does not match `APP_KEY` on the Worker.
Check both. No spaces.

**"Not found" (404) from the Worker.**
The Worker only lets through the calls in `worker.js`. Check the Worker Url
has no extra path, and that you pasted the newest `worker.js`.

**Works in the Editor, but not on the phone.**
Key Home is probably still **Key File**. A phone has no key file. Set it to
**Worker**. Also check Internet Access = **Require** (the phone tool does this).

**No microphone on the phone or web.**
The app must ask for the microphone. Say **Allow**. If you said no, allow it in
the phone's Settings for your app. On the web the page must be **https**.
With no microphone at all, the app starts in Text mode.

**Notes work in the Editor, but not in the build.**
Run **Tools → AI Avatar → Build Knowledge Index** again, so `knowledge.json`
is in `Assets/Resources`.

**"Nothing happens and there's no error."**
The Editor throttles Play mode when its window isn't focused — coroutines stall
and web requests never finish, silently. The kit sets `Application.runInBackground`
at startup; make sure the Game view is actually focused too.

**The mouth doesn't move (but audio plays).**
Watch `Peak Open` on `AvatarLipSync` while your character talks. If it's under
~10, raise `gain`. **Measure it — don't guess.**

**The mouth is stuck wide open, or they're grinning permanently.**
Blendshapes import from FBX at weight **100**, not 0. The kit zeroes them in
`Awake()`. If it's still happening, your shape names didn't match.

**"Could not find a jaw/open blendshape."**
The warning prints every blendshape your mesh has. Copy the right name into
`AvatarLipSync` → `Jaw Shape`. Until then she nods instead.

**No head movement or gestures.**
Your rig isn't Humanoid. FBX: model file → Rig → Animation Type → Humanoid →
Apply. glTF: **Tools → AI Avatar → Make Selected Character Humanoid (glTF)**.

**They never hear me (computer).**
Check `Microphone Index` on `AvatarBrain` — the Health Check lists every mic
with its number.

**Is it the API or the mic?**
Right-click `AvatarBrain` while playing → **Say Test Line**. If they speak, the
API is fine and the problem is your microphone.

**She "remembered" something wrong.**
Open `{yourcharacter}_memory.md` and read what was actually written. Fix or
delete the bad line, then right-click `AvatarMemory` → **Memory: Reload file from disk**.

---

## Ethics — read before you clone anything

- Build an original character, or a stylised version of **yourself**.
- **No classmates, no celebrities, no real people without consent.** This
  applies to faces *and* to voices.
- If you clone a voice, clone your own — and say on camera that you did.
