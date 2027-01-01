# P2P Screen Share: free group screen sharing, no account needed

[Português](README.md) · English

**Show your screen to friends at up to 60 FPS, with the game's sound and without your Discord call in it.** Open one file, send a code and you're set: the picture goes straight from your PC to theirs (P2P).

### [⬇ Download for Windows (P2PScreenShare-1.0.7.exe)](dist/P2PScreenShare-1.0.7.exe?raw=true)

Free · under 1 MB · no install · no account · [got a virus warning?](#virus-warning)

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/room-en-dark.png">
  <img src="docs/room-en-light.png" alt="A P2P Screen Share room with two people sharing their screens at once and a request to join waiting for approval">
</picture>

## Why use it

| | |
|---|---|
| 🎮 **Made for games** | Up to 60 FPS, at original resolution if your connection can take it. |
| 🔇 **Game sound, no call** | Your PC's sound goes along and the Discord desktop app stays out. You still hear everyone. |
| 👥 **Several screens at once** | More than one person can share in the same room, with up to 16 people. |
| 🔒 **Only people you approve** | The code is not enough: someone in the room has to let them in. |
| ⚡ **Straight between PCs** | Video and sound are encrypted and go through no server, ours or anyone's. |
| 🪶 **Open, use, close** | Nothing to install, no email or password. |

Good for gaming with friends, studying together, helping someone with their PC or showing your work.

## How to use

Everyone needs the program: whoever shares and whoever watches.

**1. Open the program**

[Download the file](dist/P2PScreenShare-1.0.7.exe?raw=true), put it in a folder of its own and double-click it. If Windows says it doesn't recognize the program, first see [how to check the file](#virus-warning).

**2. Get into the same room**

| Creating the room | Joining the room |
|---|---|
| Enter your name and click **Create room**. | Enter your name. |
| Click **Copy code** and send it to your friends. | Paste the code and click **Join**. |
| When the request shows up, click **Allow**. | Wait for someone in the room to approve you. |

**3. Show your screen**

Click **Share screen** and pick a monitor, window or tab. To stop, click **Stop sharing**.

**Good to know**

- **The room has no owner.** Anyone approved can accept, decline and remove people. If the creator leaves or drops, the room goes on.
- **To come back later**, click the room under **Recent rooms**. Anyone already approved gets back in without asking, and can even reopen the empty room with the same code.
- **For a better view**, click a screen to expand it.

## If something doesn't work

| What happens | What to do |
|---|---|
| The picture freezes or looks blurry | The sharer can lower the quality or FPS. Each extra viewer uses more upload. |
| A game window freezes in the stream | Share the whole monitor instead of the window. |
| “Could not connect directly” | One of the networks blocks P2P, which is common at work, on campus and on mobile data. Try another network. |
| “Incomplete code” | Copy and paste the whole code, without cutting the start or the end. |
| Your version doesn't match the room's | Click **Update** or **Check for updates**. |
| “Sound paused” | More than one Discord is open. Close one of them. |

Still stuck? [Open an issue](https://github.com/henriemategui/p2p-screen-share/issues) saying what happened and which version you have.

## All features

- **Quality:** the sharer picks resolution (480p to original) and 15, 30 or 60 FPS, even while streaming.
- **Sound:** leaves the Discord desktop app out by default. Untick **Leave Discord sound out** to include it.
- **Volume:** each viewer sets the volume of each screen for themselves.
- **Floating window:** pop a screen out on top of your other programs.
- **Stop watching:** a screen you stop watching is no longer sent to you.
- **Sound alerts:** short sounds when someone asks to join, joins, leaves, starts or stops sharing. You can turn them off in the room.
- **Dark mode:** follows Windows, or pick it yourself.
- **Notification area:** the arrow in the title bar hides the window near the clock. The room and your stream keep running.
- **Updates:** when a new version is out, the app shows an **Update** button. It downloads, restarts and returns to the same room. The program only accepts versions signed with the publisher's key.
- **What stays on the PC:** your name, language, volume, quality and last 5 rooms, in one file encrypted by Windows for your user (`%LOCALAPPDATA%\P2PScreenShare`). **Erase saved data** on the start screen removes it. The app uses the Edge (or Chrome) already on the PC with a temporary profile, deleted on exit.

## Security

- Video and sound go directly between participants, encrypted by WebRTC.
- The code only lets someone ask to join. Names, screens and connection data use keys that are handed only to approved people and replaced when someone leaves or is removed. Someone removed only comes back if approved again.
- Public MQTT relays (EMQX, HiveMQ, Mosquitto) help the participants find each other. They see IP addresses and encrypted data. STUN servers (Google, Cloudflare) also see IP addresses.
- Approved participants can see each other's IP address. Names are not verified.
- This is **not an anonymity tool**: it does not hide your IP address.
- Keep the `.exe` in a folder of its own. Windows lets a `.config` file planted next to a program run code with it, so avoid opening it from a folder full of unknown downloads.
- The program refuses to run as administrator: it does not need to.

## Virus warning

Windows, your browser or your antivirus may warn you when downloading or opening the program. Microsoft Defender has flagged version 1.0.1 as `Trojan:Win32/Wacatac.B!ml`. The `!ml` ending means it was an automatic estimate (machine learning), not a match with a known virus. We believe it is a false positive.

**Why it happens**

- The program is new and few people have downloaded it, so it has no reputation yet.
- The `.exe` has no commercial code-signing certificate, which costs money.
- It captures the PC's sound, opens the browser and updates itself. That is what it is meant to do, but it also draws an antivirus's attention.

**How to check**

1. Only download it from this page.
2. Check that the file arrived complete and unchanged. In PowerShell, inside the download folder, run the command below and compare the result with the second line of [`dist/update.txt`](dist/update.txt):

   ```powershell
   Get-FileHash .\P2PScreenShare*.exe
   ```

   This shows the file is the one published here. On its own, it does not prove the file is safe.
3. So you don't have to take our word for it, read the code ([`P2PScreenShare.cs`](P2PScreenShare.cs) and [`index.html`](index.html)) and build it yourself with `build.cmd`.

**If you get a warning**

- Don't turn off your antivirus. If in doubt, don't open the file.
- You can [send the file to Microsoft for analysis](https://www.microsoft.com/wdsi/filesubmission) as a possible false positive.
- [Tell us](https://github.com/henriemategui/p2p-screen-share/issues) the program version and the exact name of the warning.

## Limits

- Windows 11, or a recent Windows 10.
- Some company and mobile networks block direct connections.
- The sharer uploads one copy of the video per viewer. Rooms hold up to 16 people.

## Build and publish

`build.cmd` builds the program with the compiler that ships with Windows. `publish.cmd 1.0.8` builds, signs and pushes a new version. The private signing key stays on the publisher's PC, outside the repository. If you fork this project, clear `PublicKey` and `Repository`, set `AppVersion` back to `0.0.0` in `P2PScreenShare.cs`, then run `publish.cmd 1.0.0 owner/repository`.
