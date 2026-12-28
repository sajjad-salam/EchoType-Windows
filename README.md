# EchoType for Windows

Voice dictation for Windows powered by **ChatGPT, Gemini or Claude's own web dictation** — no API keys, no per-use cost.

Two recording modes (window or tray menu → **Recording**), both using **Right Ctrl** by default:

- **Hold to talk** (default): hold the key, speak, release to stop.
- **Press to start/stop**: press once to start, press the same key again to stop.

The transcript is typed into the app and field that had focus when you started. Telegram, WhatsApp, Obsidian, VS Code, browsers, terminals — any text field. You can switch windows or virtual desktops while waiting; EchoType switches back and pastes there. **Double-tap Right Ctrl** at any time to cancel the current task — nothing is pasted. In press-to-start/stop mode, a second press while listening stops and transcribes, and a quick second press after that cancels. **Esc** never cancels a recording or a transcription.

If you **select text first**, then record an instruction, EchoType sends the selection plus your spoken instruction to the selected model and pastes the model's reply over that selection. No selection means normal dictation: the transcript is pasted as-is.

**Auto Clean (two windows, two models).** EchoType can keep two hidden web windows open at once: one model transcribes (e.g. Claude) and a second, independent model cleans (e.g. ChatGPT). Turn **Auto Clean dictation** on in the window or tray and plain dictation is sent to the cleaning model with a filler-removal prompt (editable via `autoCleanPrompt` in `config.json`) before it is pasted; if cleaning fails, the raw transcript is pasted. The cleaning model also runs custom commands and selection rewrites, so they never wait on the transcription window. Ask model has its own model (see below). Pick it under **Auto Clean** in the window or **Cleaning model** in the tray, and log in to it once with **Open … window**.

**Word replacements (dialect).** Under **Word replacements** in the window (or tray → **Word replacements…**) add your own fixes, one word per row: what the model writes → what you want pasted, e.g. `نقول` → `نكول` for Iraqi dialect. They are applied to every transcript (whole words only) before it is pasted or sent anywhere, and again to Auto Clean's reply, without needing Auto Clean. Saved as `wordReplacements` in `config.json`.

**Quick add.** To add a fix the moment you see a wrong word, select it in any app and press **Ctrl+Shift+U**: a small popup opens with the word already filled in — type the fix and press **Enter** (Esc cancels; if the word already has a fix, saving updates it). Without a selection the popup opens empty, and the same popup is one click away at tray → **Add word replacement…**. Change or clear the shortcut under **Keys → Add word replacement**; saved as `addWordReplacementVks`.

**The window.** It is laid out like a phone app, with five tabs at the bottom: **Home** (status and how you dictate), **Shortcuts** (words that turn into text), **Tools** (Auto Clean, Ask model, Translate, find & replace, commands, workspace modes), **Keys** (every keyboard shortcut in one place) and **Settings**.

**Text shortcuts (type → expand).** Type a short word in any app and press **Space**, and EchoType replaces it with saved text followed by any saved images. The **Shortcuts** tab lists them all: **New shortcut** adds one, clicking one edits it, and the bin deletes it (tray → **New shortcut…** also works); turn them all off with **Expand text shortcuts**. A shortcut is one word without spaces, matched as a whole word and ignoring case, so `وع` at the end of a longer word does not fire. The editor is one screen, with the word, its text and its images: select multiple image files at once or paste an image from the clipboard. Obsidian embeds such as `![[image.png]]` and Markdown image links pasted into the text are resolved when the shortcut is saved, removed from the text, and stored as images below it. Images are converted to PNG and embedded in `config.json`, so the source files can be moved later. Nothing expands inside EchoType's own windows. Two text-only examples ship with new configs (`وع`, `سع`). Saved as `textShortcuts` and `textShortcutsEnabled` in `config.json`.

**Inline calculator.** Type two numbers with `+`, `-`, `*` (`×`), or `/` (`÷`) and press `=` to insert the result at the caret. For example, `1 * 3=` becomes `1 * 3=3`. Spaces and decimals are supported, and the calculator works with text shortcuts turned off.

**Workspace modes (voice → shortcut).** Hold Right Ctrl and say a mode, e.g. `وضع البرمجة`, "coding mode" or "start coding", and EchoType presses that mode's keyboard shortcut instead of pasting, so another app (your workspace switcher) can react. Defaults: Coding `Ctrl+Shift+F6`, Idea generation `Ctrl+Shift+F7`, Video editing `Ctrl+Shift+F8`, Video publishing `Ctrl+Shift+F9`. Edit, remove or add modes under **Workspace modes** in the window (or tray → **Workspace modes…**): each mode has a name, a shortcut and comma-separated keywords in any language, and a test box shows which mode a phrase would trigger. Matching is forgiving (Arabic spelling variants, `ال` prefixes, word forms like برمجة / نبرمج, small typos) but only short dictations (up to 8 words) that are just the mode's words, or its words plus a command word like "start", "mode", "وضع", "شغل", count, so normal dictation that mentions "code" is still pasted. The transcript is left on the clipboard. Saved as `workspaceModes` in `config.json`.

Pick **ChatGPT**, **Gemini** or **Claude** from the window or the tray menu, or assign tap shortcuts to switch between them. Each model has its own login session. Under **Transcription model** choose **Fastest**, **Gemini** or **Claude** (saved as `fastestTranscriptionModel` and `transcriptionProvider` in `config.json`). With **Fastest** (the default), EchoType opens all pages in parallel at launch and makes the first signed-in page whose dictation microphone is actually ready the transcription model; composer-only or logged-out pages cannot win. Picking Gemini or Claude (in the window, the tray or with a switch shortcut) turns Fastest off and EchoType always uses that model; the other pages still preload in the background. A manual model choice or an early recording cancels the startup race so the app never switches models underneath you. Custom-command prompts are shared by all of them and always use whichever model is selected.

**Listening HUD.** While you speak, the pill at the bottom of the screen shows a live wave of your voice's frequencies (a short FFT of the microphone, low pitches on the left, high on the right), not just its loudness. Its **✕** button cancels the recording: nothing is pasted, and clicking it doesn't take focus from the app you're typing in. The same ✕ is on the progress pill while EchoType transcribes or waits for a reply. When you stop recording the pill turns into **Processing…** for about a second and slides away: the transcript, Auto Clean, command or translation finishes in the background and still pastes into the field you started in (the tray icon stays blue meanwhile, and a double-tap of Right Ctrl still cancels). Change how long it stays with `progressPillHideMs` (window → **Advanced**, or `config.json`; 0 keeps the pill up until the work ends).

**Setup wizard.** On the very first launch a four-step wizard checks the Windows microphone privacy switch and the WebView2 runtime, lets you sign in to ChatGPT, Gemini and Claude (with a live status for each), asks how you want to record, and ends with a test dictation that shows what EchoType heard. Run it again any time from **Settings → Setup** or tray → **More → Run setup again…**.

**Health card.** **Settings → Models** shows the same checks while EchoType runs, and **Home** shows the first one that needs you: microphone access, WebView2, and each model window (ready, loading, signed out, offline, or "the page changed — EchoType can't find its mic button"), plus the cleaning, Ask and translation windows when you use them. Every problem has a one-click fix next to it (open Windows settings, sign in, reload).

**History.** Everything EchoType pastes or shows — dictations, Auto Clean results, command and Ask replies, translations, and the transcript of anything that failed — is kept in **History** (window → **History**, or tray → **History…**). Search it, **Copy** an entry, **Paste into previous app**, or select a misheard word and click **Fix a word…** to add a word replacement. Set a **Paste last result** shortcut to paste the newest entry again into whatever field has focus. History is stored only on this PC in `%APPDATA%\EchoType\history.json` (the last 200 entries by default); turn it off or change the size on the **History** page.

**Action palette (one key for everything).** Set an **Action palette** shortcut under **Keys** (e.g. Ctrl+Space). Pressing it opens a small list next to the cursor with every action: Dictate, Ask, Translate speech, each custom command, Translate selected text, Paste last result, History, Add word replacement, switch transcription model, and Auto Clean / Auto Enter on or off. Press 1–9, type a few letters, or use the arrow keys and Enter. Recordings started from the palette are always press-to-stop: press the palette key (or the dictation key) again to finish, double-tap Right Ctrl to cancel. The **All shortcuts** list on the same page shows every key you have set.

**Spoken shortcuts.** Turn on **Spoken shortcuts** (**Settings → Dictation**, or the wizard) and a plain dictation that starts with "ask …" / "اسأل …" goes to the Ask model, and "translate …" / "ترجم …" is translated — no separate keys needed. Only the first word counts, so "I want to ask you…" is still pasted as dictated.

**Automatic model switch.** If the transcription model's page is signed out or its UI changed, EchoType switches to another model whose page is signed in and ready, so the next recording works. Turn it off with **Settings → Models → Switch models when one stops working**.

**Updates and page fixes.** Once a day EchoType checks GitHub Releases; when a newer version is out, **Settings → Updates** shows **Install update** (it downloads the release, replaces the files after EchoType exits and starts it again) or **Skip this version**. It also downloads the community selector fixes in [`selectors/selectors.json`](selectors/selectors.json) to `%APPDATA%\EchoType\selectors.remote.json`, so when a chat site changes its page one fix in this repo reaches everyone without a new build (your own `selectors.json` still wins). Both can be turned off on the Settings page.

**Search, Advanced page, backup.** Type in the search box on the **Settings** tab (Ctrl+F) to find any setting and jump to it. Options that used to be `config.json`-only — the progress pill time and the custom sounds folder — are under **Settings → Advanced**. **Export…** there saves your commands, word replacements, text shortcuts, workspace modes, per-app profiles and options to one file (excluding translation API keys); **Import…** merges such a file into yours — lists only, or lists plus preferences. Imported commands whose keys clash with yours are added without a key.

**Resizable reply windows.** The Ask model reply and Translate selection popups can be resized from any edge or the corner grip; the reply text grows with the window. Double-click the popup's title to switch between a large reading size and the size you had. Each kind of popup reopens at the size you last dragged it to (until EchoType restarts).

**Tray menu.** The everyday items are on top — Open EchoType, History, Paste last result, Add word replacement, transcription model, recording mode, Auto Clean and Auto Enter. Everything else is under **More** (and in the window).

**Cancel a stuck transcription.** If the model stops answering and the tray icon stays blue, **double right-click** anywhere, or press your own **Cancel processing** shortcut (**Keys → Cancel**). Everything still being processed is dropped, nothing is pasted, and the model's page is reloaded for the next recording. The double right-click is ignored while you are speaking; the shortcut also cancels the recording itself. The clicks still reach the app under the cursor, so its context menu may open.

**Record again while it processes.** You don't have to wait for a recording to finish processing: press the shortcut again and the next recording starts straight away on EchoType's second, preloaded page of the transcription model while the first one is transcribed on the page that recorded it. Results paste in the order you recorded them, and never while you are speaking (a result that is ready waits until you stop). If the second page isn't ready yet (two recordings within a few seconds), the press is remembered and the recording starts as soon as the previous transcript is in. Replies from the cleaning, Ask and translation windows are answered one after another. A double-tap of Right Ctrl, or the ✕ on the progress pill, cancels everything that is still processing.

**No live transcript.** Every model, Claude included, works the same way: the Listening HUD shows only the wave while you speak, and the text appears once, when the finished transcript is pasted.

**Themes.** **Appearance** has 13 themes, seven light and six dark, plus **Match Windows**, which follows the Windows light/dark setting. Every window cross-fades when you switch. Saved as `appTheme` in `config.json`. The interface is glass over a soft wallpaper with spring animations; it jumps straight to the end state when *Animation effects* is off in Windows.

**Listening pill designs.** Under **Appearance → Listening pill** pick how the pill that slides up from the bottom looks: **Liquid Glass** (the default: bends and blurs what is behind it), **Classic**, **Aurora** (gradient bars and a glow that breathes with your voice), **Glass** (frosted capsule with a smooth ribbon wave), **Neon** (glowing sine lines), **Minimal** (a small capsule, no label) or **Dots** (a dot-matrix equalizer). Each comes in **Dark** and **Light**, or **Match Windows** to follow the Windows app theme. The tiles animate live, and choosing one slides a short preview up from the bottom. The progress and notice pills use the same design. Saved as `hudStyle` and `hudTone` in `config.json`.

**Ask model (its own window).** The Ask model shortcut is answered by a model you pick separately under **Ask model** in the window or tray (saved as `askProvider` in `config.json`). Your question is always transcribed by the transcription model; only the finished question (plus selected text or images) goes to the Ask model. Ask keeps a dedicated third hidden window even when it uses the same provider as transcription or cleaning, so an Ask conversation can never become the next dictation page or change the default transcription model. Log in to it once with **Open … window**. Older configs keep using the transcription model until you pick another.

**Ask about an image.** Select an image's path before pressing Ask model and the image itself is attached to the question, as if you had pasted it into the model's chat. This works with absolute paths (`C:\Pictures\shot.png`, Explorer's _Copy as path_, `file:///…`), Markdown images `![](path)`, and Obsidian embeds such as `![[Pasted image 20261012.png]]`; relative paths and bare file names are found in your Obsidian vaults. Up to four PNG, JPG, GIF, WebP or BMP files (20 MB each) are attached; any other selected text is sent along with the question as before.

**Ask model reply window.** Ask model (F5 if that's your shortcut) waits for the model's _complete_ reply, then pastes it into the field you started in, or leaves it on the clipboard if no text field was focused. It also opens a small popup with the reply and **Copy text**, **Copy image** and **Save image…** buttons (click the image to copy it too). If the reply holds a video, the popup says so and **Open in …** shows it in the model's window. Turn the popup off under **Options → Show Ask model replies in a popup**. Image and video jobs are waited out: a status line such as "Generating image…", "Loading Nano Banana…" or "Your video is being generated" (English or Arabic), a loading animation inside the reply, or a video or image that hasn't loaded yet all count as "not done". ChatGPT image cards are detected even when the site renders them beside, rather than inside, the assistant text. The generated bitmap is downloaded and put on the clipboard; a status sentence or image URL is not treated as the finished image. A short reply that mentions an image or video also gets extra time for the media to arrive. Each of these waits has a cap (a few minutes) so a stuck page can't hang EchoType.

**Arabic interface.** Pick **Options → Language → العربية** in the window (or set `uiLanguage` in `config.json`). EchoType restarts in Arabic: the window, tray menu, HUD, popups and dialogs are translated and laid out right to left, using the IBM Plex Arabic font that ships inside the exe (`src/EchoType/Assets/Fonts`). Arabic transcripts and replies use the same font even when the interface is in English.

Add extra recording shortcuts that send the transcript to the selected model with your own prompt and paste the model's reply instead. A command can be one button or a group of buttons. Custom commands are shared across ChatGPT and Gemini, and they follow the same hold vs press-to-start/stop mode as dictation.

This is the Windows port of [DevWizardHQ/EchoType](https://github.com/DevWizardHQ/EchoType) (macOS). Same idea, rebuilt natively in C# / WinForms / WebView2. Settings live in the EchoType window — a light, Typeless-style design (warm off-white pages, white cards, black pill buttons) beside the black floating dictation pill — and the tray icon stays for quick access while you dictate.

```text
Right Ctrl (hold, or press to start/stop)
      │
      ▼
Hidden WebView2 window ──► chatgpt.com  or  gemini.google.com
      │                        │              (your logged-in session)
      │                        └── that site's dictation (the page uses your mic)
      │
Transcript scraped from the composer
      │
      ▼
Clipboard + Ctrl+V ──► the app you were using
```

Your audio never touches this app: the selected model's page captures it via `getUserMedia` inside the hidden browser. EchoType just presses the buttons and reads back the result.

## Requirements

- Windows 10 or 11, x64
- [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0/runtime) (only for the published build; `dotnet run` uses your SDK)
- [Microsoft Edge WebView2 runtime](https://developer.microsoft.com/microsoft-edge/webview2/) (preinstalled on Windows 11)
- A chatgpt.com and/or gemini.google.com account, logged in once through the app's login window for each model you use
- **Windows Settings → Privacy & security → Microphone → "Let desktop apps access your microphone"** must be on (Windows has no per-app consent dialog for desktop apps — this is the switch)

## Usage

1. Start `EchoType.exe`. A tray icon appears (**black** while ChatGPT or Gemini loads, **gray = ready**) and EchoType stays in the tray. Double-click the tray icon (or **Open EchoType**) to open the window. Close the window to hide it again; EchoType keeps running in the tray. By default EchoType also starts automatically when you sign in to Windows; turn off **Start EchoType with Windows** under **Options** to stop that.
2. In the window (or tray menu) choose **ChatGPT**, **Gemini** or **Claude**. Optional: set a tap key for each model so you can switch without opening the window.
3. First time for that model: **Log in to …** in the window (or tray) → sign in (Google SSO works), or bind a tap shortcut via **Model window**. The login window hides itself once you're logged in, and the session persists across restarts. Each model keeps its own cookies.
4. Optional: **Recording** → **Hold to talk** (default) or **Press to start/stop**. The choice applies to dictation, selection rewrite, Ask model, and custom commands, and is saved.
5. Focus any text field anywhere. In hold mode, **hold Right Ctrl**, talk, **release**. In press-to-start/stop mode, **press Right Ctrl**, talk, **press it again**. The tray icon turns red while listening, blue while transcribing, then EchoType switches back to that window (and virtual desktop, if you left it) and pastes. You'll hear a confirmation sound. If Gemini or ChatGPT cuts the recording off while you are still speaking (silence detection or a max clip length), EchoType plays a warning tone, shows a “Recording stopped” toast, and transcribes only what was captured. Turn on **Long dictation** (window → **Home**, or tray → **Dictation**; `longDictation` in `config.json`) to keep going instead: EchoType keeps the piece the site captured, restarts its dictation (you hear the start tone again, so carry on), and pastes all the pieces joined as one text when you release (or press the key again). The HUD shows the combined transcript so far. Words spoken in the second or two while the site transcribes the piece and restarts are not captured, so pause briefly at the tone. Other apps that are playing sound (YouTube, Spotify, …) are paused when they support it, or muted otherwise, so they don't leak into the microphone; they resume when you stop. **Pause or mute other apps while dictating** turns this off. Highlight text first, then record an instruction (for example “make this shorter” or “translate to Arabic”) to rewrite that selection instead of pasting the raw transcript.
6. Optional: under **Translate**, set a **Translate shortcut** such as **Ctrl+Shift+T**, choose **Translate speech to**, and pick a **Translation provider**. EchoType transcribes with the current dictation model, sends the finished transcript to the selected provider, then pastes the translation. If translation fails, the original transcript stays on the clipboard.
   - **Groq** is the default and uses `openai/gpt-oss-20b`. Add and test a [Groq API key](https://console.groq.com/keys) in **Translate**, or set `GROQ_API_KEY`.
   - **Gemini** uses `gemini-3.1-flash-lite`. Add and test a [Gemini API key](https://aistudio.google.com/apikey) in **Translate**, or set `GEMINI_API_KEY` or `GOOGLE_API_KEY`.
   - **Google Translate** is also available through [GTranslate](https://github.com/d4n3436/GTranslate) without an API key. EchoType reports API errors from the selected provider so you can decide whether to switch.

   **Translate selected text:** select text in any app and press **Ctrl+Shift+Y**. Set its target language independently under **Translate selection to**. The result appears in a popup and keeps the original line breaks, blank lines, indentation, and list markers. **Copy text** lets you use the result elsewhere. The shortcut restores the clipboard after capturing the selection.

7. Optional: **Custom commands → Add or edit…** to add more recording keys. Each command can be a single button or a group of buttons (for example three rewrite actions on one key). EchoType dictates the same way (hold or press-to-start/stop), then runs a single button immediately or shows the group so you can pick. The chosen prompt plus the transcript go to the selected model, and the reply is pasted.

Tray icon states: **black = loading ChatGPT/Gemini** · gray = ready · amber = waking/starting · **red = listening** · blue = transcribing / waiting for a reply · orange (slashed) = offline · red (ring) = logged out.

### Gestures

Hold to talk is the default. Switch to press-to-start/stop from the EchoType window or tray menu → **Recording**. The same mode is used for dictation, selection rewrite, Ask model, and custom commands.

| Gesture                                                                    | Result                                                                                                                                                                                                                                                 |
| -------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| **Hold to talk:** hold Right Ctrl (≥ 0.35 s), release                      | Transcribe and paste                                                                                                                                                                                                                                   |
| **Press to start/stop:** press Right Ctrl, speak, press again              | Transcribe and paste                                                                                                                                                                                                                                   |
| Model ends the recording while you are still speaking                      | Warning sound + on-screen toast; only the captured audio is transcribed                                                                                                                                                                                |
| Record with text selected                                                  | Transcribe the instruction, send it with the selected text to the model, paste the reply over the selection                                                                                                                                            |
| Record with a custom-command key                                           | Transcribe, then run that command: one button is sent immediately; a group of buttons asks you to pick first. The reply is pasted                                                                                                                      |
| Tap a model-switch shortcut                                                | Switch to ChatGPT or Gemini (whichever key you assigned). Custom commands keep using that model.                                                                                                                                                       |
| Tap the model-window shortcut                                              | Open the ChatGPT/Gemini window (same as tray Login). Tap again to close it.                                                                                                                                                                            |
| **Hold to talk:** tap the hold key (< 0.35 s)                              | Cancel (after dictation started)                                                                                                                                                                                                                       |
| **Press to start/stop:** press the same key again while the mic is opening | Cancel the start                                                                                                                                                                                                                                       |
| **Double-tap Right Ctrl**                                                  | Cancel the current task — listening (hold mode), transcribing, choosing a command button, or waiting for a reply. In press-to-start/stop mode a second press _while listening_ stops and transcribes instead. Nothing is pasted when a cancel applies. |
| **Click ✕ on the HUD pill**                                                | Cancel while listening, transcribing or waiting for a reply. Nothing is pasted                                                                                                                                                                         |
| **Esc while listening or choosing a button**                               | Cancel. Esc is swallowed system-wide _only while you're actively dictating or picking a command button_; at all other times it behaves normally                                                                                                        |

### Custom commands

Tray menu → **Custom Commands → Add or edit…**, or the same button in the EchoType window. Commands are **global**: the same list is used for ChatGPT and Gemini. Switch models and the shortcuts still work — the prompt is sent to whichever model is selected.

Each command is a recording key plus one or more **buttons**. A command can be a single button (the original behaviour) or a group — for example Proofread, Shorten, and Expand on the same key. EchoType transcribes as usual (hold or press-to-start/stop, matching **Recording mode**). One button is sent immediately; two or more open a small chooser (click, or press 1–9). EchoType then sends that button’s `prompt + transcript` to the selected model, waits for the reply, and pastes that reply into the field where you started — even if you switched apps or virtual desktops while waiting. ChatGPT reuses the same chat for up to 25 successful requests, then rotates (or immediately if a send times out or fails). Gemini still starts a new chat each time.

If the prompt contains `{transcript}`, that placeholder is replaced with the spoken text. Otherwise the transcript is appended after the prompt.

The command’s key is reserved (swallowed) while EchoType is running, same as the dictation key — pick something you don’t type with. Right Alt and function keys (F8, F9, …) are good choices. Esc or a double-tap of the dictation key cancels the chooser without sending anything.

## Configuration

`%APPDATA%\EchoType\config.json` (created on first run). Changes made in the EchoType window or tray UI apply immediately.

```json
{
  "hotkeyVk": 163,
  "keepTranscriptOnClipboard": true,
  "toggleRecording": false,
  "transcriptionProvider": "chatgpt",
  "chatgptSwitchVk": 112,
  "geminiSwitchVk": 113,
  "openModelWindowVk": 114,
  "customCommands": [
    {
      "id": "…",
      "name": "Proofread",
      "hotkeyVk": 165,
      "prompt": "Fix grammar and spelling. Return only the corrected text.",
      "buttons": [
        {
          "id": "…",
          "name": "Proofread",
          "prompt": "Fix grammar and spelling. Return only the corrected text."
        }
      ]
    },
    {
      "id": "…",
      "name": "Rewrite",
      "hotkeyVk": 119,
      "prompt": "Make this shorter. Return only the rewritten text.",
      "buttons": [
        {
          "id": "…",
          "name": "Shorten",
          "prompt": "Make this shorter. Return only the rewritten text."
        },
        {
          "id": "…",
          "name": "Expand",
          "prompt": "Make this longer and more detailed. Return only the rewritten text."
        },
        {
          "id": "…",
          "name": "Neutral tone",
          "prompt": "Rewrite in a neutral professional tone. Return only the rewritten text."
        }
      ]
    }
  ]
}
```

- `hotkeyVk` — virtual-key code of the dictation key. `163` = Right Ctrl. Other good options: `161` Right Shift, `162` Left Ctrl… any key works; it is swallowed while the app runs, so pick something you don't type with. Also set from the EchoType window.
- `keepTranscriptOnClipboard` — `true` (default): the pasted text stays on the clipboard after pasting. `false`: your previous clipboard content is restored ~0.7 s after the paste.
- `toggleRecording` — `false` (default): hold the recording key to talk, release to stop. `true`: press once to start, press the same key again to stop. Also switched from the window or tray menu → **Recording**. Applies to dictation, selection rewrite, Ask model, and custom commands.
- `transcriptionProvider` — `"chatgpt"` (default) or `"gemini"`. Also switched from the window, the tray menu, or a model-switch shortcut.
- `chatgptSwitchVk` / `geminiSwitchVk` — tap keys that switch to that model. `0` (default) = none. `112` = F1, `113` = F2. Set from the window or tray menu → **Transcription model → Set model shortcuts…**. Reserved while EchoType is running, same as other shortcuts.
- `openModelWindowVk` — tap key that opens the ChatGPT/Gemini window (same as Login). `0` (default) = none. Set from the window or tray menu → **Set model window shortcut…**. Tap again to close the window. Reserved while EchoType is running.
- **Custom sounds** — put your own `start.wav` (recording starts) and/or `done.wav` (text pasted) in `%APPDATA%\EchoType\Sounds` and restart EchoType; missing files fall back to the built-in stopwatch clicks. Use standard PCM `.wav` files.
- `uiLanguage` — `"en"`, `"ar"`, or `""` (default) to follow the Windows display language. Set from the window → **Settings → Interface language**, which restarts EchoType to apply it.
- `showAskReplyWindow` — `true` (default): Ask model replies also open in a popup with Copy buttons. `false`: they are only pasted / copied.
- `muteOtherAppsWhileDictating` — `true` (default): other apps that are playing sound are paused when they support it, or muted otherwise, then restored when you stop. Also toggled from the window or tray menu.
- `longDictation` — `false` (default). When `true`, a recording the site cuts off while you're still holding the key (or haven't pressed it again) is restarted, and all the pieces are pasted as one text. Also toggled from the window or tray menu.
- `historyEnabled` / `historyLimit` — keep History (default `true`, last `200` entries).
- `pasteLastVks` / `actionPaletteVks` — one to three keys for **Paste last result** and the **Action palette**; empty (default) = off.
- `cancelProcessingVks` — one to three keys for **Cancel processing**; empty (default) = off. `cancelOnDoubleRightClick` — `true` (default): a double right-click also cancels while EchoType is processing. Both are under **Keys → Cancel**.
- `voicePrefixes` — `false` (default). `true` routes dictations starting with "ask …"/"اسأل …" to the Ask model and "translate …"/"ترجم …" to Translate.
- `autoFailover` — `true` (default): switch to another ready model when the transcription page is signed out or changed.
- `checkForUpdates` / `remoteSelectors` — `true` (default): daily GitHub release check / download the community selector fixes. `skippedUpdateVersion` remembers **Skip this version**.
- `setupCompleted` — `false` makes the setup wizard open at the next launch.
- `customCommands` — global recording-key commands, managed from the window or tray menu. Used with whichever model is selected. `hotkeyVk` `165` = Right Alt. They follow `toggleRecording`. Each command has a `buttons` list (1–8). A single button is sent right after dictation; two or more show a chooser. The top-level `prompt` is kept in sync with the first button so older builds still load the file.

## Build

```powershell
dotnet build src/EchoType -c Release
dotnet run --project src/EchoType
```

Release build (single-file exe, framework-dependent):

```powershell
dotnet publish src/EchoType -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o publish
```

### Voice notes from another program

`EchoType.exe --voice-note note.wav --out result.json [--prompt prompt.txt]` transcribes one recorded file and exits. It uses the same Gemini login, selectors and word replacements as the tray app, has no tray icon or hotkeys, and can run beside it. With `--prompt`, the transcript replaces `{{text}}` in that file and Gemini's answer is returned as `Reply`. The result holds `Ok`, `Transcript`, `Reply`, `Model`, `Error` and `Detail`. The file plays in real time, so a one-minute note takes a little over a minute.

content-machine keeps its own copy in its `echotype` folder. After changing `VoiceNote.cs` or the Gemini selectors, publish there too (`-o ../content-machine/echotype`).

In DEBUG builds the tray menu has a "Start dictation (debug)" item that simulates a 5 s hold, so you can test the pipeline without the hotkey.

## How it works

A hidden, focus-stealing-proof WebView2 window loads chatgpt.com or gemini.google.com using that model's persistent cookies. When you start recording it triggers the page's own dictation UI (ChatGPT: ⌃⇧D plus click fallbacks; Gemini: the microphone button), waits for the transcript to appear in the composer, clears it, and pastes it into the app you were using via the clipboard + a synthesized Ctrl+V. ChatGPT DOM selectors live in `src/EchoType/Web/Selectors.cs`; Gemini's live in `src/EchoType/Web/GeminiSelectors.cs`; Claude's in `src/EchoType/Web/ClaudeSelectors.cs` (claude.ai: the dictation mic button, clicked again to stop).

Global hotkey: a low-level keyboard hook (`WH_KEYBOARD_LL`) that swallows the dictation key, custom-command keys, and any tap shortcuts (Auto Enter toggle, model switch). Hold-to-talk stops on key-up; press-to-start/stop ignores key-up and stops on the next press of the same key. Paste targeting: the window, focused control, and virtual desktop from key-down are restored before paste, so you can switch apps (or desktops) while waiting for a reply. Desktop/taskbar/Explorer at key-down still divert to clipboard-only. If text was selected at key-down, EchoType copies that selection, sends it to the model with the transcript as the instruction, and pastes the reply. Custom-command shortcuts reuse the same dictation path, then send the transcript plus the chosen button’s prompt and scrape that model's reply.

## Troubleshooting

- **Log file**: window → _Open log_, or tray menu → _Open log_. Also written to `EchoType.log` in the project root, next to the EXE, and `%LOCALAPPDATA%\EchoType\Logs\EchoType.log`. Every dictation step, failure, and the page's real button labels are logged there.
- **"ChatGPT's page changed — EchoType can't find its mic button / message box"** — after every page load EchoType checks that its selectors still find the composer and the dictation mic. When one is missing (and no sign-in button is showing), the site changed its UI; the log line starting `selectors:` names the missing part and lists the page's real buttons. Patch it without a new build — see _Patching selectors_ below.
- **"Dictation didn't start"** — check the log: if the button dump shows different labels than `Selectors.cs` (ChatGPT) or `GeminiSelectors.cs` (Gemini) or `ClaudeSelectors.cs` (Claude), that site changed its UI (patch the selectors).
- **Mic never picks up sound** (`gum=err:...` in the log) — check the Windows microphone privacy switch above, and that the right input device is the Windows default.
- **Login window shows "No internet connection"** — its Retry button works once the network is back.
- **Pasting into an elevated (admin) app doesn't work** — Windows blocks input injection from a non-elevated process (UIPI). Run EchoType as administrator if you dictate into admin apps.
- **Paste went to the wrong window** — EchoType remembers the window, input field, and virtual desktop from when you started recording, then switches back there before pasting. If that window was closed, the text stays on the clipboard.

### Patching selectors

Create `%APPDATA%\EchoType\selectors.json` with one object per site (`chatgpt`, `gemini`, `claude`). Keys use the same names as the built-in selector files: CSS lists such as `composer`, `startCss`, `submitCss`, `sendCss`, and button-label regex lists such as `start`, `submit`, `cancel`, `send`, `neverClick`. Your entries go ahead of the built-in ones, so they are tried first and the built-ins stay as fallbacks. Add `"mode": "replace"` to a site to use only your lists.

```jsonc
{
  "chatgpt": {
    // a button from the log's dump: {"a":"Dictate","t":"composer-dictate-button"}
    "startCss": ["button[data-testid=\"composer-dictate-button\"]"],
    "start": ["^dictate$"],
  },
}
```

Flags (`hasDictationShortcut`, `liveTranscript`, …), `loggedOutMarker` and `transcriptSettlePolls` can be overridden too. The file is read whenever a chat page's WebView is created: at launch, on a model switch, and on the reload EchoType does after a "page changed" error. Restarting EchoType also works. Comments and trailing commas are allowed. Mistakes such as invalid JSON, an invalid regex or an unknown key are logged and skipped.

## Differences from the macOS version (MVP)

Ported: hidden ChatGPT/Gemini webview with persistent login, hold-to-talk and press-to-start/stop recording, the full start/submit/cancel ladder with its fallbacks, transcript scraping with the same timings, paste-anywhere with clipboard restore, offline/logged-out handling, self-heal reload after repeated failures.

Not yet ported (follow-ups): keep-warm/unload webview policy.

## Privacy

EchoType records nothing itself. Audio goes from your microphone directly to chatgpt.com or gemini.google.com inside that site's own web session; the app reads only the resulting text from the page and writes it to your clipboard. No keys, no accounts, no telemetry.

History (`%APPDATA%\EchoType\history.json`) never leaves your PC; turn it off or clear it from the History window. The only requests EchoType makes on its own are to GitHub: the daily release check (`api.github.com`) and the selector-fix file (`raw.githubusercontent.com`). Both send nothing beyond a plain HTTP request with a generic `EchoType-Windows/<version>` user agent, and both can be turned off under **Settings → Updates & reliability**.

## License

MIT — see [LICENSE](LICENSE). Port of [DevWizardHQ/EchoType](https://github.com/DevWizardHQ/EchoType).

The bundled IBM Plex Arabic font is © IBM Corp., licensed under the SIL Open Font License 1.1.
