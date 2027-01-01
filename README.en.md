# P2P Screen Share: free group screen sharing, no account needed

[Português](README.md) · English

**Share your PC screen with friends, straight from one computer to another (P2P).** Free, no account, no install. A lightweight alternative to Discord screen sharing, for gaming, studying, working or a quick demo.

### [⬇ Download for Windows (P2PScreenShare-1.0.7.exe)](dist/P2PScreenShare-1.0.7.exe?raw=true)

Got a virus warning? [See why it happens and how to check](#virus-warning).

- **No sign-up:** no email or password. Pick a name and create a room.
- **Straight between PCs:** video and sound go through no server, ours or anyone's, and are encrypted.
- **You decide who gets in:** the code is not enough, someone in the room has to approve.
- **Up to 60 FPS with game sound**, without leaking the Discord call.
- **Public code:** anyone can read it, check it and build it.

## How to use

1. Enter your name and click **Create room**.
2. Click **Copy code** and send it to whoever is joining.
3. They open the same program, paste the code, and you click **Allow**.
4. The room has no owner: everyone approved can accept, decline and remove people. Nobody depends on anybody: if the creator leaves or drops, nothing changes, and anyone approved can come straight back or reopen the empty room with the same code.
5. Click **Share screen** and pick a monitor, window or tab.

## Features

- **Several screens at once:** more than one person can share in the same room.
- **Sound:** sends the PC's sound without the Discord desktop app. Untick the box to include it.
- **Quality:** the sharer picks resolution (480p to original) and 15, 30 or 60 FPS, even while streaming. Higher settings use more upload for each viewer.
- **Volume:** each viewer sets the volume of each screen for themselves.
- **Views:** click a screen to expand it, pop it out into a floating window, or stop watching it. A screen you stop watching is no longer sent to you.
- **Saved on this PC:** your name, language, volume, quality and last 5 rooms, in one file encrypted by Windows for your user (`%LOCALAPPDATA%\P2PScreenShare`). **Erase saved data** on the start screen removes it. Anyone approved in one of those rooms can come back with the same code, without asking again.
- **No install:** it uses the Edge (or Chrome) already on the PC with a temporary profile, deleted on exit. Only the preferences file stays.
- **Sound alerts:** short sounds when someone asks to join, joins, leaves, starts or stops sharing. You can turn them off in the room.
- **Dark mode:** follows Windows, or pick it yourself.
- **Notification area:** the arrow in the title bar hides the window near the clock. The room and your stream keep running.
- **Updates:** when a new version is out, the app shows an **Update** button. It downloads, restarts and returns to the same room. Everyone in a room needs a compatible version, and the room shows which one it uses. The program only accepts versions signed with the publisher's key.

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
