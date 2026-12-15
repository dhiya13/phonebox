# User guide

[Back to PhoneBox](../README.md) · [Installation and connections](SETUP.md) · [Development](DEVELOPMENT.md)

[Appearance](#appearance) · [Control Deck](#control-deck) · [Pages & templates](#pages--templates) · [Widgets](#widgets) · [Layout editor & settings](#layout-editor--settings) · [Claude Code permission prompts](#claude-code-permission-prompts) · [Webhooks](#webhooks) · [Rules](#rules) · [Security & privacy](#security--privacy)

## Appearance

Set corner radius, widget spacing, inner padding, page padding, borders and shadows in **Settings → General →
Appearance**. Choose Original, Rounded cards, Flat, Content only or Seamless panel, then customize individual values.
Pages and individual widgets can override global defaults. Live preview shows unsaved changes before Save.
Existing layouts keep their original appearance. See the [appearance guide](APPEARANCE.md).

**OLED burn-in protection** (since 0.9.9), under **Settings → General → OLED burn-in protection**:

- move the panel by a few pixels every 2 minutes;
- dim the panel after a set time without a touch. The touch that brightens it again does not press anything.

The AMOLED black theme and the night screen help too. The night screen's clock roams the whole screen on its own
(whether or not pixel shift is on): every minute it fades out and comes back somewhere else, so a panel left idle all
day doesn't keep one patch of pixels lit.

## Control Deck

Turn a phone into a touch control deck with application audio faders, microphone controls, device selection,
push-to-talk, audio profiles, media controls, soundboard, window and system controls, OBS, meeting shortcuts,
development tasks, MIDI and OSC. Six new templates provide starting layouts; existing layouts are retained.

Open **Settings → General → Control Deck** to define computer-side bindings and capture audio profiles. Add the
matching widgets in Pages. Executable shortcuts and macros are configured in Shortcuts first; phone requests contain
only configured IDs. PC audio listening and hold-to-confirm power buttons require separate desktop opt-ins.

Spotify queue, library and playlist controls need a Spotify Developer Client ID and a connection through the
settings screen. OBS needs obs-websocket and widget control permission. Application routing uses an installed
SoundVolumeView executable; virtual-mixer controls use the installed Voicemeeter Remote DLL. MIDI requires an
output port. Missing integrations display their setup state. See the [setup and platform guide](CONTROL-DECK.md).

## Pages & templates

Every page is a 12 × 6 grid. Start a page from one of the 30 templates (or from scratch) and change anything.

| | |
|---|---|
| **Home** — clock, weather, now playing, CPU / GPU / RAM / network tiles | **Dashboard** — gauges, clock, media and a few shortcut keys |
| <img src="screenshots/home.png" alt="Home"> | <img src="screenshots/dashboard.png" alt="Dashboard"> |
| **AI quotas** — Claude and Codex limits, reset times, "at this pace: full in 1 d 5 h" | **Sessions** — Claude Code / Codex / Cursor sessions and GitHub |
| <img src="screenshots/ai.png" alt="AI quotas"> | <img src="screenshots/work.png" alt="Sessions"> |
| **System** — CPU, GPU, memory, disks, network and ping charts | **Processes** — heaviest apps; tap one to end an instance or all of them |
| <img src="screenshots/system.png" alt="System"> | <img src="screenshots/procs-sheet.png" alt="Processes"> |
| **Status** — quota rings, phone battery, top CPU, volume, sessions | **Ambient** — analog clock, sun & moon, air quality, quote, forecast |
| <img src="screenshots/status.png" alt="Status"> | <img src="screenshots/ambient.png" alt="Ambient"> |
| **Markets** — exchange rates, crypto, Hacker News | **Feeds** — values and notifications pushed by webhooks |
| <img src="screenshots/markets.png" alt="Markets"> | <img src="screenshots/feeds.png" alt="Feeds"> |
| **Daily** — checklist, time progress, timer, counter, stopwatch | **World** — world clocks, hourly forecast, calendar |
| <img src="screenshots/daily.png" alt="Daily"> | <img src="screenshots/world.png" alt="World"> |
| **Music** — a big now-playing card | **Shortcuts** — Stream Deck–style keys |
| <img src="screenshots/music.png" alt="Music"> | <img src="screenshots/deck.png" alt="Shortcuts"> |
| **Planner** — next up, month, agenda, checklist | **Automation** — rules, on air, pushed values, device batteries, notifications |
| <img src="screenshots/planner.png" alt="Planner"> | <img src="screenshots/automation.png" alt="Automation"> |
| **Nightstand** — word clock, moon, battery care, next hours | **Deep work** — pomodoro, next up, sessions, quota ring, rules |
| <img src="screenshots/nightstand.png" alt="Nightstand"> | <img src="screenshots/deepwork.png" alt="Deep work"> |

More templates: **Clock**, **Focus** (pomodoro + note), **Calm** (breathing), **DevOps** (command widgets) and
**Weekend** (forecast, music, moon, analog clock, quote).

**Getting around.** Swipe; press the phone's **volume keys** to flip pages; tap the page dots (or long-press an empty
spot) for an overview of all pages and jump straight to one. Webhooks and rules can switch pages too; they count down
first (*"switching to AI in 3…"*, with Stay and Go now) and never pull a page away while you are using the panel. The
panel returns to the home page when idle (each page can stay longer, or for good), can dim to a clock at night and
keeps the screen on.

<p align="center"><img src="screenshots/overview.png" width="600" alt="Page overview"></p>

## Widgets

| Category | Widgets |
|---|---|
| **Time** | Clock (with status line and weather) · Analog clock (any time zone) · **Word clock** · World clocks · Calendar · **Next up** · Time progress (day / week / month / year) · Countdown · Pomodoro · Quick timer · Stopwatch |
| **Weather & sky** | Weather · Forecast (hourly / 7 days) · Sun & moon (daylight left, UV, moon phase) · **Moon** · Air quality (European AQI, PM2.5, PM10, O₃, NO₂) |
| **Computer** | **Rules** (which hold, pause) · **Battery care** · On air (microphone / camera / OBS) · OBS Studio (live, recording, scenes) · **Dictation** (speak on the phone, typed on the PC; the app asks for the microphone on first use) · **App console** (Windows: keys and a dial for the app in front, set per app in Settings › General; use the focused app's process name from Task Manager's Details tab; packaged Store apps can all show up as `ApplicationFrameHost` and terminal tabs as `WindowsTerminal`, so a profile for those names covers all of them) · Device batteries (headphones, mice, keyboards) · Docker / Podman (containers, start / stop) · Metric tile · Gauge · Chart · GPU details · Memory & disks · Top processes · Processes · Now playing · Radio · Volume · **Spectrum bars** (Windows: a live spectrum of what the PC is playing, like the classic LED bar visualizers, as bars or a ring) · Shortcut grid · **Big button** (its own picture, label and colour; runs a shortcut or switches a Home Assistant entity, see below) · **Command** (PowerShell / bash / zsh output, refreshed every N seconds) · **Trackpad** (control PC cursor, tap to click, hold to drag, scroll) · **Phone webcam** (the phone's camera as a webcam on the PC: on Windows 11 every app, the Camera app included, picks it as "PhoneBox Camera" once it is installed from Settings › General › Phone webcam on this PC; DirectShow apps can also pick "OBS Virtual Camera" when OBS Studio is installed; every system gets an MJPEG stream at `http://127.0.0.1:8765/api/webcam/mjpeg`; tap to switch it on, the app asks for the camera on first use) |
| **AI & code** | AI quotas · Quota ring · AI sessions (Claude Code, Codex, Cursor) · **Claude actions** (Approve / Deny / Continue / Retry for Claude Code sessions, see [below](#claude-actions-widget)) · GitHub |
| **Personal** | **Agenda** (Google / Outlook / iCloud calendars) · Note (edit it from the phone) · Checklist (resets daily) · Counter · Breathe · Quote · Title · Phone battery · **Computers** (switch between paired computers) · **Photo frame** (a slideshow from a photo folder on the PC) |
| **Web & data** | **Custom HTML** (your own widget, sandboxed) · **Home Assistant** (entities with their own name and icon, tap to switch) · **Pushed value** · **Notifications** (both fed by [webhooks](#webhooks)) · **News feeds** (your RSS and Atom feeds; with its "Open articles on the PC" option, a tap opens the article on the PC) · Hacker News · Exchange rates (ECB) · Crypto prices · Image / webcam · **Camera** (a live picture from an IP camera over RTSP, pulled by ffmpeg on the PC) |

Widgets scale to the size you give them. Weather, air quality, rates, crypto and Hacker News come straight from free
public APIs ([Open-Meteo](https://open-meteo.com), [Frankfurter](https://frankfurter.dev), [CoinGecko](https://www.coingecko.com),
[HN](https://github.com/HackerNews/API)) on the phone, without API keys, and keep their last data when offline.
If the phone has no internet, these five supported HTTPS feeds can fall back through the agent over USB.
The feed proxy is not available over Wi-Fi. See [PRIVACY.md](../PRIVACY.md) for the services contacted.

**Home Assistant without the PC**: normally the phone asks the agent, which asks Home Assistant. To keep your
Home Assistant tiles working while the PC is off, turn on **Settings › General › Home Assistant › Phones reach Home
Assistant themselves when this PC is off**. Paired phones then get an address and a token from the agent, along with
the entities your Home Assistant widgets list and each one's **Allow switching** setting, and the panel talks to Home
Assistant directly whenever the agent does not answer.

- Connect the phone to the PC (USB or Wi-Fi) once after turning it on, so the phone picks up the settings; it checks
  again about once a minute while connected. Turning the option off makes the phone forget them the next time it
  connects.
- The phone shows the layout it last got from the PC. Only the Home Assistant widgets keep working; widgets that need
  the PC wait for it.
- Use an address the phone can reach, such as `http://192.168.1.10:8123` or `http://homeassistant.local:8123`, not
  `localhost`. If the PC uses a different address, put the phone's in **Address for phones**. Plain `http://` works
  only for local addresses (private and Tailscale IPs, `.local`, `.lan`, `.home.arpa`); anything else needs `https://`.
- Best practice: create a second long-lived token in Home Assistant just for the phones and put it in **Token for
  phones**, so you can revoke it on its own if the phone is lost.

**Big button** is one large key. In its settings, **When tapped** picks what it does:

- **Run a shortcut**: as before. Its label, emoji and colour come from the shortcut unless you set the button's own.
- **Home Assistant**: pick an entity from the list. Scripts and scenes run; lights, switches, fans, covers and the like
  toggle, and the button shows whether they are on. No shortcut and no `curl` command are needed, and the token stays
  in Settings › General › Home Assistant instead of in a shortcut's command line. With **Phones reach Home Assistant
  themselves when this PC is off**, these buttons keep working with the PC off.
- **Wake this PC**: turns this PC on with Wake-on-LAN. The PC is off when you need it, so the phone sends the "magic
  packet" itself (UDP broadcast to ports 9 and 7 on its Wi-Fi network, around a VPN such as Tailscale when the VPN
  allows it). While the PC is on, the phone learns the hardware (MAC) address and network of its wired adapter (the
  settings show which one: physical adapters only, wired before Wi-Fi), so connect once after adding the button. The
  phone has to be on the same network as the PC, or reach a router that forwards the packet to it:
  - **PC behind its own router** (the phone's Wi-Fi comes from the ISP's modem, the PC is plugged into a second router
    such as a MikroTik): broadcasts stop at that router. On the router, forward UDP port 9 arriving from the modem's
    network to the PC and pin the PC's address to its MAC (a static ARP entry: a router forgets an address once the PC
    is off). Then type the router's address on the modem's network in the button's **Router address**; the phone also
    sends the packet straight there (it learns the change the next time it reaches the PC, within ten minutes).

  For the PC to listen while it is off:
  - in **Device Manager › Network adapters ›** your Ethernet adapter **› Advanced**, set **Wake on Magic Packet** to
    Enabled (Realtek adapters also have **Shutdown Wake-On-Lan**: Enabled), and on **Power Management** tick **Allow
    this device to wake the computer**;
  - in the BIOS / UEFI, turn on wake-on-LAN (it may be called **Wake on LAN**, **Power On By PCI-E**, **Resume by PCI-E
    device**) and turn off **ErP** / **Deep Sleep**, which cut power to the network card;
  - Fast Startup can stop wake from a full shutdown on some boards: turn it off in Control Panel › Power Options ›
    Choose what the power buttons do if waking works from sleep but not from shut down.
  - **From anywhere**: magic packets do not cross Tailscale, so the panel phone relays them. While the panel runs it
    serves a Wake page on port 8790, to Tailscale peers only (and nobody else on the Wi-Fi): on another phone in the
    same tailnet open `http://<panel phone's Tailscale address>:8790` (add it to the home screen), check that the PC
    shows *off* and tap **Wake PC**. Keep Tailscale on the panel phone connected (Always-on VPN) and the phone on a
    wall charger, since a PC's USB ports may lose power once it is off.

- **PC lighting**: one tap switches the PC's RGB between rainbow and dark: motherboard and its ARGB headers (fans,
  strips), GPU, mouse and whatever else [OpenRGB](https://openrgb.org) supports. Install OpenRGB (the portable zip in
  `%LOCALAPPDATA%\Programs\OpenRGB` is found by itself, or set its path in **Settings › General › PC lighting**).
  PhoneBox starts it hidden for the switch and closes it again; the devices keep the effect. Rainbow uses each
  device's Rainbow mode, or Spectrum Cycle where it has none; dark is Off. Fans and strips on ARGB headers get the
  length in **LEDs per ARGB header** (120 by default) when OpenRGB has none. Other lighting apps (Armoury Crate,
  SignalRGB, iCUE…) may take the lights back, so remove them or switch their lighting off.
  - **RGB RAM** needs OpenRGB with admin rights: install [PawnIO](https://pawnio.eu) (OpenRGB's SMBus driver), then
    create a scheduled task named **PhoneBox OpenRGB** that runs `OpenRGB.exe --server --noautoconnect --startminimized`
    "with highest privileges" for your user (Task Scheduler, or `Register-ScheduledTask` from an admin PowerShell).
    PhoneBox then starts OpenRGB through that task and ends it after each switch, with no prompt.
  - **After a restart** RGB RAM comes back in its rainbow default (it can't store a mode), so about 20 seconds after
    the agent starts PhoneBox switches to the last state chosen from the phone again. Devices that can store a mode
    (such as ASUS boards) are told to on every switch.

**Picture** uploads a PNG, WEBP or SVG (up to 512 KB) for the button itself, and **Fill the button with its picture**
makes it the background. The phone keeps the pictures, so the buttons look the same while the PC is off. A button
set to a shortcut without its own picture uses the shortcut's, as before.

**Camera** shows an IP camera that streams over RTSP. Add it in **Settings › General › Cameras** with a name and its
RTSP address (`rtsp://user:password@192.168.1.20:554/…`; the camera's manual or app has the exact path), then pick it
in the widget. The agent pulls the stream with [ffmpeg](https://ffmpeg.org), which you install: `winget install
Gyan.FFmpeg` on Windows, `brew install ffmpeg` on macOS, your distribution's `ffmpeg` package on Linux. Restart
PhoneBox afterwards so it finds ffmpeg in PATH, or enter ffmpeg's full path in the same card. A camera runs only while
a Camera widget for it is on the phone's screen, at 5 frames a second by default; pick 1 to 10 next to the camera (smoother costs more CPU on the PC and more data to the phone), and expect a short delay. Choose
**UDP** for a camera that doesn't stream over TCP. At most 4 cameras play at the same time.

**Trackpad** turns a tile into a laptop-style touchpad for the computer with precision acceleration, tap to click, two fingers to right-click, hold to drag, and two-finger scrolling or an optional edge scrollbar. For safety, mouse control is turned off by default: check **Allow controlling the mouse from the phone** in the widget's settings on an enabled page. Supported on Windows (native input) and Linux (with `xdotool` under X11; Wayland sessions block synthetic mouse input); macOS is not supported yet.

**Smart Stack** combines up to 12 widgets in one slot. Add it from the Layout category, then drag widgets into it or
use its picker. Reorder cards, open their settings, or disable individual cards. Tap the dots or swipe vertically to
change cards; horizontal swipes still change pages. Focused controls pause rotation. Command widgets belong directly
on a page rather than inside a stack.

**CodexBar** is an optional source: install its `codexbar` CLI on the computer and the agent reads `usage --json`.
The CodexBar template and quota widget can show every provider reported by the CLI, with configurable provider rotation.
An optional cost overview shows the last 30 days of spend and tokens; it is off by default.
Local Claude, Codex and Antigravity sources keep refreshing when CodexBar is absent, fails, or reports stale data. General settings
provide defaults; a widget's own options override them, including an empty provider selection.
Install a compatible CLI from [CodexBar](https://github.com/steipete/CodexBar) if available for your system.
PhoneBox uses native local sources when no compatible CLI is installed.

**Claude quotas** need the sign-in of the Claude Code command-line tool (run `claude` and sign in). The Claude Desktop
app keeps its own sign-in to itself, so with only the desktop app the widget shows the plan and says so; its sessions
still show up in the Sessions widget.

**Native Antigravity quotas** use a running app/hub's advertised HTTP port and CSRF token, the HTTPS port of newer
IDE servers (2.32 picks it at start-up, so the agent tries the loopback ports that server process listens
on and accepts its self-signed certificate only for loopback addresses), or a signed-in
`agy` CLI (1.1.11 or later). The CLI fallback runs `agy -p /usage --output-format json`, without a model prompt,
and also finds the standard Windows installation in `%LOCALAPPDATA%\agy\bin`. Run `agy` in your terminal to sign
in if needed. The agent reads measured session and weekly buckets, plus the plan when the local server provides it;
CLI reports without plan metadata keep the neutral Antigravity title. Older IDE servers can supply model quotas
through `GetUserStatus`; unavailable measurements are skipped, and weekly limits are never invented. Refresh
failures retain the last measurements with an error.

Tap an AI session to see its model, timing and token details. Token counters describe the local session rather than
the account allowance. Prompt/response text and tool arguments are not included in this panel data.

**Phone webcam, started by the PC.** Turn on the widget's **Start when an app on the PC uses the camera** option
(off by default) and the phone does the tapping for you: when a video app on the PC opens **PhoneBox Camera** or
**OBS Virtual Camera**,
the panel switches to that widget's page (a full-page "Live" page works best) and starts the camera; when the app
lets go, it stops the camera and goes back to the page it came from. It behaves like a rule that holds its page
"while active": it waits while you are touching the panel, and other rules can't take the page over during the call.
Tap the camera off and it stays off until the next call. Until the phone's picture arrives, the app sees a
"Starting the phone camera…" picture.

**PhoneBox Camera** (Windows 11) is a camera of Windows itself, so every app lists it: the Camera app, Settings,
Teams, Zoom, Discord, browsers. Install it once in Settings › General › **Phone webcam on this PC**: Windows asks
for permission (the camera's driver goes into Program Files, and Windows' camera service restarts, so a camera in use
blinks once). After that the agent shows the camera while it runs; quit the agent and the camera goes away with it.
An app that opens it sees the phone's picture, the "Starting the phone camera…" picture during auto-start, or a dark
"no signal" picture while the phone's camera is off. Updates of the agent that carry a newer camera show **Update
PhoneBox Camera** there (one more Windows prompt).

What it can see without PhoneBox Camera: apps that use OBS Virtual Camera, which are the ones that list DirectShow cameras: Chrome, Edge and
Firefox (Meet, Teams on the web), Discord, Zoom, Teams, Slack, OBS-aware apps. What it can't: the **Windows Camera
app** (it only lists Media Foundation cameras, so OBS Virtual Camera isn't there), and apps using another camera.
Windows' own "camera in use" list (the On air widget) doesn't see OBS Virtual Camera either; the agent watches who
opens the camera's video queue instead. Windows only, with OBS Studio installed. While the option is on, the agent
keeps that queue open between calls, so while OBS Studio itself is open it steps aside (OBS's own **Start Virtual
Camera** would fail otherwise) and nothing starts by itself.

## Layout editor & settings

Double-click the tray icon on Windows (or open <http://127.0.0.1:8765>):

<p align="center"><img src="screenshots/settings-editor.png" width="900" alt="The layout editor"></p>

- **Pages**: add pages from templates, reorder, show/hide, export and import them as files, choose how long each page
  may stay before the panel goes home; arrange widgets on a phone-sized canvas (drag to move, drag
  the corner to resize) and set their options. The widget palette is grouped by category and searchable.
  **Live preview** swaps the canvas for the real panel with your unsaved changes and live data.
- **Rules**: automations, see [Rules](#rules).
- **Shortcuts**: add, edit, reorder and test keys (label, emoji, colour). A key runs a program, presses a key
  combination (`ctrl+shift+m`), types text or runs a macro (keys, text, waits, other shortcuts); on / off keys show
  their state on the phone (mute does by itself, others from a pushed value).
- **Webhooks**: the webhook key, copy-paste examples, test buttons and the values pushed so far.
- **General**: weather location search, the temperature unit (°C or °F) and the forecast model; calendars (ICS links from Google, Outlook or iCloud), Home Assistant and OBS
  connections; night mode (at set times, and optionally when the panel is idle with no music or Claude prompt, as OLED burn-in protection); theme and accent colour, orientation (landscape, portrait or follow the phone), clock seconds,
  vibration, the message when a session finishes, volume-key paging and the phone's sensors (brightness that follows the room, the night screen when the
  room goes dark, wave to wake it); [OLED burn-in protection](#appearance); [page switching](#rules) (home page, countdown, back home after);
  kiosk options (screen pinning, the panel as the phone's home screen so it starts after a reboot, keep the phone
  awake on the charger; no root needed; while the panel is pinned and the phone is on USB, the agent opens PhoneBox
  again if it ever closes, as Android does not reopen an app that crashed); on macOS, optionally follow the computer lock (sleep the phone on lock,
  wake it and open PhoneBox on unlock, with an ADB connection; phones secured by a PIN or password must be unlocked
  manually). Lock sync needs the agent to run in the macOS GUI session; [battery care](#rules);
  [Claude Code permission prompts](#claude-code-permission-prompts);
  phones (several at once, each with its own pages); Wi-Fi & Tailscale; updates.
- **Advanced**: the raw JSON.

Settings live in `%APPDATA%\PhoneBox\config.json` (Linux: `~/.config/PhoneBox`, macOS: `~/Library/Application Support/PhoneBox`);
the phone picks up changes within a few seconds.
Use UTF-8 when editing this file externally. Saved page and shortcut icons use JSON Unicode escapes to survive
ANSI-based editors; the settings editor displays the actual symbols. On startup, known double-encoded forms of
the four affected default icons are repaired, with the original file kept in `config.json.bak`.

## Claude Code permission prompts

When Claude Code asks for permission (run a command, edit a file, use an MCP tool…), the phone shows the request —
project, tool and the command or file — with **Allow** and **Deny**. Turn it on in **Settings › General › Claude Code
permission prompts** and press *Install hook*: PhoneBox adds a `PermissionRequest` hook to `~/.claude/settings.json`
(and keeps a backup next to it as `settings.json.phonebox.bak`). If the phone is not connected or nobody answers in
time, the hook returns no decision and Claude Code asks in the terminal as usual. Optionally only when you have been
away from the keyboard for a minute.

WorkBuddy speaks the same hook protocol. Add the same `PermissionRequest` entry to `~/.workbuddy/settings.json` by
hand: *Install hook* writes to `~/.claude/settings.json` only. WorkBuddy keeps its sessions in `~/.workbuddy`, so the
card takes the project name from the workspace name WorkBuddy stores
(`~/.workbuddy/workspace-display-names.json`) instead of the folder name.

### Claude actions widget

The **Claude actions** widget lists the Claude Code sessions that need you, each by its chat title (with titles on)
or its folder, with big buttons:

- **Approve / Deny** answer a permission prompt. It is the same prompt the full-screen card shows, answered the same
  way, so it needs the hook and **Ask on the phone** above. While the widget is on the page you are looking at and
  allowed to answer, it shows the prompt in place of the card.
- **Continue / Retry / Done** are for a session that finished a turn while you were away from the PC. *Install hook*
  also adds a `Stop` hook. When a session finishes and nobody has touched the PC's keyboard or mouse for a minute, the
  hook keeps that one session waiting for the phone, for up to the minutes set in **Settings › General › Claude Code
  permission prompts** (10 by default). **Continue** tells it to carry on with the task, **Retry** to try the last
  step that failed again, and **Done** lets it stop. The answer goes back through that session's own hook call, so it
  can only reach that session: nothing is typed into any window. The wait ends with nothing, and Claude Code stops as
  usual, as soon as you touch the PC, the phone goes away, the widget no longer allows it or the time runs out. A
  hook installed before 0.9.22.8 has no `Stop` entry: the settings page then offers **Update hook**.
- Sessions waiting for something the phone can't answer (a question, or a prompt the hook doesn't see) are listed
  without buttons, so you know to go to the PC.

Nothing is answered until you turn on the widget's own **Allow answering from the phone** option, which is off by
default. The agent checks it for every answer: a widget on a page that is off, or not shown on that phone, or a removed
widget, allows nothing. Limits: a session that stopped before you left the PC isn't held, and a turn that ends on an
API error doesn't run Claude Code's `Stop` hook, so Retry there means "retry the failed step", not "resend after an API
error". On Linux under Wayland the agent can't tell whether you are at the PC, so sessions are never held there.

## Webhooks

The agent accepts data as well as serving it, so anything that can make an HTTP request can put things on the panel:

```sh
curl -X POST http://127.0.0.1:8765/api/push/temperature -d 21.5                     # shown by a "Pushed value" widget with key "temperature"
curl -X POST http://127.0.0.1:8765/api/push/build -H "Content-Type: application/json" \
     -d '{"value":"passed","sub":"main · 3m 12s"}'
curl -X POST "http://127.0.0.1:8765/api/push/door?ttl=600" -d open                    # expires after 10 minutes
curl -X POST http://127.0.0.1:8765/api/notify -H "Content-Type: application/json" \
     -d '{"title":"Deploy","text":"Production is live","level":"ok","page":"feeds"}' # toast + vibration (+ switch page)
curl -X POST http://127.0.0.1:8765/api/goto/music                                     # switch the phone to a page (id or number)
curl -X POST "http://127.0.0.1:8765/api/goto/music?countdown=0"                        # …without the on-screen countdown
curl -X POST http://127.0.0.1:8765/api/refresh                                        # refresh quotas/GitHub and the panel now (?reload=1 reloads it)
```

| Payload field | Meaning |
|---|---|
| `value`, `title`, `sub`, `unit`, `icon`, `color` | What the widget shows. Plain text or a number works too. |
| `level` | `ok` / `warn` / `error` colours it; values like `passed`, `failed`, `running` are coloured automatically. |
| `progress` | 0–1 or 0–100: a bar under the value, or the ring in gauge style. |
| `items` | A list (strings or `{label, value, level}`) for the list style. |
| `ttl` | Seconds until the value disappears (also `?ttl=`). |

Notifications take `title`, `text`, `level`, `vibrate`, `seconds`, `wake` (light up the night screen) and `page`.
`GET /api/push` lists the values and `DELETE /api/push/<key>` removes one; values survive restarts.

From this PC no key is needed. With Wi-Fi on, other machines on the network or Tailscale can use the same endpoints
on `https://<pc>:8766` with the **webhook key** from the settings (`Authorization: Bearer <key>`, or `?token=<key>`
for senders that cannot set headers). That key opens only the webhook endpoints, never the phone API.

## Rules

**Settings › Rules** lets the panel react to what happens on the computer. Each rule is *when → then*:

| When | Then |
|---|---|
| an AI session needs you / is working (optionally for some projects) | show a page |
| music or video plays (optionally in some apps: `Spotify\|Music`) | show a notification (`{detail}` = what happened) |
| an app is running (`zoom\|Teams\|obs64`) | push a value (e.g. `onair`, shown by a Pushed value widget) |
| an app is in front (`Code\|obs64\|Safari` — needs Accessibility on macOS, `xdotool` on Linux; not on Wayland) | |
| the microphone / the camera is in use (Windows, Linux) | |
| a calendar event is on (optionally by title) | |
| OBS is recording or streaming | |
| the CPU stays above a percentage for 15 s | |
| you have been away from the keyboard for N minutes | |
| it is between two times (`22:00-07:00`) | |
| a pushed value is on, or above / at least / below / at most / equal to a value (a webhook from Home Assistant, a doorbell…) | run a shortcut |
| a pushed value has had no update for N seconds (a sensor or a bridge stopped posting). A missing value (never pushed, deleted, or expired by its `ttl`) counts at once, however recent its last push, but only after the agent has run for N seconds | |
| an AI quota is above a percentage | |
| a GitHub review is requested · CI fails on my pull request | |
| a device battery is low · the network is slow or unreachable | |
| always (with the days and hours below, for schedules) | |

Every rule can also be limited to **some days** and **some hours**, act only when its condition **lasts N seconds**,
**rest** for a while before acting again, and has a **priority** and its own **countdown** for page switches.

**Page switches are calm.** The phone counts down before a rule changes the page (*"Claude needs me — switching to
AI in 3…"*, tap **Stay** to keep the page or **Go now**), waits while you are using the panel, keeps a minimum time
between two automatic switches and lets the higher-priority rule go first; rules that end before their turn are
dropped, so a burst of rules never bounces the screen back and forth. Settings › General › Page switching sets the
countdown, how long to wait after a touch, the minimum time between switches, the home page and how long a rule may
keep its page (30 minutes by default, so a rule that never ends can't hold the panel for good; 0 keeps it for as long
as the rule lasts). The phone's overview (and the Rules widget) pauses all rules for an hour.

**When the PC is off, show page** (same card, off by default) is the one switch the phone makes on its own: the agent
isn't running then, so no rule can. Once the phone hasn't reached the PC for the set time (30 seconds by default) it
switches to that page, say one full of Home Assistant Big buttons and **Wake this PC**, and while the PC stays off the
idle return goes there instead of home. When the PC answers again the phone goes to the home page **once** and leaves
the rest to your rules: if a rule asks for a page as the PC comes back (music starts playing), the rule wins and the
trip home is dropped, so the two never take turns.

With **only while it lasts**, the effect ends with the condition: the phone goes back to the page it was on (unless
you moved on yourself) and stays on the rule's page instead of returning home when idle; a pushed value is removed
again. The editor starts from examples (Claude needs me → AI page, music → Music page, on air during calls, CPU busy,
away → Ambient, evenings → Calm, doorbell, quota warning, review requested, CI failed, workday mornings, low battery,
too warm) and has a Test button for each rule.

**Battery care** (Settings › General) keeps the phone's battery between two levels, 50–80 % by default, so a panel
that is always plugged in lasts longer. Phones cannot stop charging without root, so PhoneBox switches the power
where it comes from: a smart plug in Home Assistant, or two shortcuts (for example `uhubctl` for a USB hub with
switchable ports). The panel keeps running over Wi-Fi while the USB power is off.

## Security & privacy

- The agent listens on `127.0.0.1` only. Requests with a foreign `Host` header (DNS rebinding) or a cross-site
  `Origin` (CSRF) are rejected; only the settings page itself is accepted from browsers.
- The optional Wi-Fi port (8766) only serves the panel API, only over TLS pinned to the paired certificate, and only
  with the paired key. Settings, shortcut tests and pairing stay local. **New key** in the settings unpairs all phones.
- The phone only ever sends a shortcut **id**; commands are defined on the PC. Command widgets work the same way:
  the phone asks for a widget's output and never sees the command.
- The Home Assistant token stays on the PC unless you turn on **Phones reach Home Assistant themselves when this PC
  is off**; then paired phones keep the phone token (or the PC's, if you leave it empty) in the app's private storage,
  out of the panel's reach, and use it only while the PC does not answer.
- `config.json` (with the Wi-Fi, webhook and Home Assistant keys), its backup and the pushed data are readable only by
  your user on macOS and Linux (0600); on Windows they live in your profile folder.
- Webhooks from other machines need the separate webhook key, which cannot open the phone API and can be replaced
  on its own.
- Ending processes is limited to your own session, never touches a list of Windows-critical processes, and can be
  switched off in the processes widget's options.
- **Claude Code permission prompts** are opt-in. The hook only posts the request to the agent on `127.0.0.1`; the
  phone can only answer allow or deny for that one request.
- **Claude quota:** read with the OAuth token Claude Code stores in `~/.claude/.credentials.json`, sent only to
  `api.anthropic.com/api/oauth/usage` (the endpoint behind Claude Code's `/usage`). The token is read-only: PhoneBox
  never refreshes it, so it can't interfere with Claude Code. This endpoint is undocumented and may change.
  It is rate limited per account and shared with Claude Code, so PhoneBox asks at most every 3 minutes, and waits
  longer after errors and as long as a `429` asks for, across restarts too. An expired or refused token is not sent:
  PhoneBox waits until Claude Code renews it.
- **Codex quota and sessions** are read from local files in `~/.codex/sessions`; Claude Code sessions from
  `~/.claude/sessions`. Cursor sessions (opt-in in **Settings › General › Cursor sessions**) come from recent agent
  transcripts under `~/.cursor/projects/*/agent-transcripts`. Only the last message's role is kept; chat text is never
  shown, stored or sent. Project names use the folder basename from Cursor's `workspaceStorage`.
- **Native Antigravity quota:** the agent reads the running Antigravity server's port and CSRF token from its
  process arguments and queries its loopback quota/status API, or invokes the signed-in CLI's structured usage
  command. Only measured quota fields reach the panel; CLI conversation identifiers and token counters are omitted.
  PhoneBox does not manage Google OAuth credentials; the CLI uses its own authentication. CLI auto-updates are
  disabled for these probes.
- **No telemetry**: no accounts, no analytics, no crash reports. The [privacy policy](../PRIVACY.md) lists every
  connection the agent and the app make (update check, weather, the widgets that use public APIs) and how to turn
  each one off.
