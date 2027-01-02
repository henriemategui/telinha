<p align="center"><img src="docs/logo.png" width="112" alt="Telinha logo"></p>
<h1 align="center">Telinha</h1>
<p align="center"><b>Share your screen with friends, straight from one PC to another (P2P).</b><br>Up to 60 FPS, with game sound, no account and no install.</p>
<p align="center"><a href="README.md">Português</a> · English</p>

### [⬇ Download for Windows (Telinha-2.5.0.exe)](dist/Telinha-2.5.0.exe?raw=true)

Free · a single file under 1 MB · [got a virus warning?](#virus-warning)

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/room-en-dark.png">
  <img src="docs/room-en-light.png" alt="A Telinha room with two people sharing their screens and a request to join waiting for approval">
</picture>

*Telinha* is Portuguese for "little screen".

## In action

![A match of Elden Ring Nightreign watched in Telinha, with the Sakura theme](docs/game.jpg)

A match of Elden Ring Nightreign as the viewer sees it, with the **Sakura** theme. Player names were removed.

## Why use it

| | |
|---|---|
| 🎮 **Made for games** | Up to 60 FPS, at original resolution if your connection can take it. |
| 🔇 **Game sound, no call** | Your PC's sound goes along and the Discord desktop app stays out. You still hear everyone. |
| 👥 **Several screens at once** | More than one person can share in the same room, with up to 16 people. |
| 📷 **Camera, if you like** | Turn yours on along with your screen. It opens only when you click, without the microphone. |
| 🔒 **Only people you approve** | The code is not enough: someone in the room has to let them in. |
| ⚡ **Truly light** | A native Windows program: it opens no browser and uses the graphics card to send the picture (or the processor, if the card cannot). |
| 🌸 **Your style** | Ten themes, all in light and dark. |

## Pick your theme

![Six Telinha themes: Sakura, Lavender, Mint, Strawberry, Neon and Midnight](docs/themes-en.png)

**Sakura** petals, **Lavender** sparkles, **Mint** leaves, **Sky** clouds, **Strawberry** hearts, **Neon** lights and **Midnight** stars. Prefer it plain? There's **Honey**, **Peach** and **Graphite**.

Change it on the start screen or in **Settings** (⚙) in the room. Everyone sees the theme they picked, and the drawings can be turned off.

**Custom image background:** in the theme menu, pick a picture from your PC (PNG or JPG) and adjust its position, size and blur. With a transparent background it stands wherever you like; any other picture fills the window. Each theme keeps its own, only on your PC.

**Theme colors:** pick the background and button colors and see the result at once. Text adjusts by itself to stay readable.

**Send your theme to friends:** **Export theme** saves a `.telinha` file with the colors, drawings, image and settings. Whoever gets it opens it with **Import theme**.

## How to use

Everyone needs Telinha: whoever shares and whoever watches.

**1. Open the program**

[Download the file](dist/Telinha-2.5.0.exe?raw=true), put it in a folder of its own and double-click it. If Windows says it doesn't recognize the program, first see [how to check the file](#virus-warning).

**2. Get into the same room**

| Creating the room | Joining the room |
|---|---|
| Enter your name and click **Create room**. | Enter your name. |
| Click **Invite** to copy the code and send it to your friends. | Paste the code and click **Join**. |
| When the request shows up, click **Allow**. | Wait for someone in the room to approve you. |

**3. Show your screen**

Click **Share**, pick a monitor or a window and click **Start**. To stop, click **Stop sharing**.

Want to be seen? The camera button next to **Share** turns yours on and off.

**Good to know**

- **The room has no owner.** Anyone approved can accept, decline and remove people. If the creator leaves or drops, the room goes on.
- **To come back later**, click the room under **Recent rooms**. Anyone already approved gets back in without asking.
- **For a better view**, click a screen to enlarge it: the others go small to its side, and one click swaps which is big. Double-click for full screen.

## If something doesn't work

| What happens | What to do |
|---|---|
| The camera does not open | Close other programs using the camera and check that it is allowed in Settings, Privacy & security, Camera. |
| The picture freezes or looks blurry | The sharer can lower the picture size or use 30 FPS. Each extra viewer uses more upload. |
| A game window freezes in the stream | Share the whole monitor instead of the window. |
| “Could not connect directly to…” | One of the networks blocks P2P, which is common at work, on campus and on mobile data. Try another network. |
| “That code is incomplete” | Copy and paste the whole code, without cutting the start or the end. |
| The room uses another version | Everyone needs the same one: click **Update** or **Check for updates**. |

Still stuck? [Open an issue](https://github.com/henriemategui/telinha/issues) saying what happened and which version you have.

## All features

- **Quality:** the sharer picks 720p, 1080p or original size, at 30 or 60 FPS, even while streaming.
- **Sound:** leaves the Discord desktop app out by default. You can send everything, with Discord, or **the sound of one program only**. Choose under **Sound**, when you share or in **Settings**. Discord open in a browser counts as the browser, so its call is heard. Windows separates sound by program, so two windows of the same browser are heard together. Telinha's own sounds are never sent.
- **Your own screen:** shows up in the room while you share. You can hide it in **Settings** (⚙).
- **Switch without stopping:** the **Switch** button, next to **Stop sharing**, lets you pick another screen or window. Viewers stay connected.
- **Audio only:** under **Share**, pick **Audio only**. Friends hear the sound and see just a drawing, never your screen. It uses far less internet.
- **Volume:** each screen has its own. Turning one down or muting it leaves the others alone. Telinha remembers each person's volume and mute for next time.
- **Camera:** shows next to the screens, at up to 720p. If the PC has more than one, pick it in **Settings** (⚙). It carries no sound: to talk, use your usual call. Only people on version 2.1 or newer see it.
- **Out of screenshots (optional):** tick **Hide Telinha from screenshots** in **Settings** (⚙) to keep Telinha's window out of the stream and of screenshots taken on your PC while you share a whole monitor. Off by default. This does not stop others from taking screenshots of what they receive.
- **Floating window:** watch a screen in a small window above your game or another program, without taking focus from it. Drag it to move, pull the edges to resize and double-click to return to the room. It does not show over games in exclusive full screen: use borderless window mode for those.
- **Stop watching:** a screen you stop watching is no longer sent to you.
- **Sound alerts:** short sounds when someone asks to join, joins, leaves, or starts or stops a screen or camera, and when you do the same. You can turn them off.
- **Language:** Portuguese or English. It follows Windows, and you can change it on the start screen or in **Settings** (⚙), without leaving the room.
- **Notification area:** hide the window in the tray. The room and your stream keep running.
- **Updates:** when a new version is out, an **Update** button shows up. It downloads, restarts and returns to the same room. The program only accepts versions signed with the publisher's key.
- **What stays on the PC:** your name, theme, preferences and last 5 rooms, in one file encrypted by Windows for your user (`%LOCALAPPDATA%\Telinha`). **Erase saved data**, under the version on the start screen, removes it all.

**Coming from P2P Screen Share?** Telinha is its new version. Click **Update** in the old program. Old rooms don't open in the new version: create one and send the code again.

## Security

- Video and sound go directly between participants, encrypted with AES-256.
- Nobody in the room can turn your camera on: it opens only with your click, and you see your own picture while it is on.
- The code only lets someone ask to join. Names, screens and connection data use keys that are handed only to approved people and replaced when someone leaves or is removed.
- Public MQTT relays (EMQX, HiveMQ, Mosquitto) help the participants find each other. They see IP addresses and encrypted data. STUN servers (Google, Cloudflare) also see IP addresses.
- Approved participants can see each other's IP address. Names are not verified.
- This is **not an anonymity tool**: it does not hide your IP address.
- Keep the `.exe` in a folder of its own. Windows lets a `.config` file planted next to a program run code with it, so avoid opening it from a folder full of unknown downloads.
- The program refuses to run as administrator: it does not need to.

## Virus warning

Windows, your browser or your antivirus may warn you when downloading or opening the program. Microsoft Defender has flagged the old version 1.0.1 as `Trojan:Win32/Wacatac.B!ml`. The `!ml` ending means it was an automatic estimate (machine learning), not a match with a known virus. We believe it is a false positive.

**Why it happens**

- The program is new and few people have downloaded it, so it has no reputation yet.
- The `.exe` has no commercial code-signing certificate, which costs money.
- It captures the PC's screen, its sound and the camera (if you turn it on) and updates itself. That is what it is meant to do, but it also draws an antivirus's attention.

**How to check**

1. Only download it from this page.
2. Check that the file arrived complete and unchanged. In PowerShell, inside the download folder, run the command below and compare the result with the second line of [`dist/update.txt`](dist/update.txt):

   ```powershell
   Get-FileHash .\Telinha*.exe
   ```

   This shows the file is the one published here. On its own, it does not prove the file is safe.
3. So you don't have to take our word for it, read the code ([`src`](src)) and build it yourself with `build.cmd`.

**If you get a warning**

- Don't turn off your antivirus. If in doubt, don't open the file.
- You can [send the file to Microsoft for analysis](https://www.microsoft.com/wdsi/filesubmission) as a possible false positive.
- [Tell us](https://github.com/henriemategui/telinha/issues) the program version and the exact name of the warning.

## Limits

- Windows 11, or Windows 10 version 2004 or newer. On Windows 10 a yellow border shows around what you share: it comes from Windows itself and cannot be removed.
- Some company and mobile networks block direct connections.
- The sharer uploads one copy of the video per viewer. Rooms hold up to 16 people.

## Build and publish

`build.cmd` builds the program with the compiler that ships with Windows. `publish.cmd 2.0.1` builds, signs and pushes a new version. The private signing key stays on the publisher's PC, outside the repository. If you fork this project, clear `PublicKey` and `Repository`, set `AppVersion` back to `0.0.0` in `src/Update.cs`, then run `publish.cmd 1.0.0 owner/repository`.
