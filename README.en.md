# P2P Screen Share: free group screen sharing, no account needed

[Português](README.md) · English

**Share your PC screen with friends, straight from one computer to another (P2P).** Free, no account, no install. A lightweight alternative to Discord screen sharing, for gaming, studying, working or a quick demo.

### [⬇ Download for Windows (P2PScreenShare-1.0.5.exe)](dist/P2PScreenShare-1.0.5.exe?raw=true)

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
- **Saved on this PC:** your name, language, volume, quality and last 5 rooms, in one file encrypted by Windows for your user (`%LOCALAPPDATA%\P2PScreenShare`). **Erase saved data** on the start screen removes it. The room creator can reopen a room with the same code.
- **No install:** it uses the Edge (or Chrome) already on the PC with a temporary profile, deleted on exit. Only the preferences file stays.
- **Updates:** when a new version is out, the app shows an **Update** button. It downloads, restarts and returns to the same room. Everyone in a room needs a compatible version, and the room shows which one it uses. The program only accepts versions signed with the publisher's key.

## Security

- Video and sound go directly between participants, encrypted by WebRTC.
- The code only lets someone ask to join. Names, screens and connection data use keys that are handed only to approved people and replaced when someone leaves or is removed. Someone removed only comes back if approved again.
- Public MQTT relays (EMQX, HiveMQ, Mosquitto) help the participants find each other. They see IP addresses and encrypted data. STUN servers (Google, Cloudflare) also see IP addresses.
- Approved participants can see each other's IP address. Names are not verified.
- This is **not an anonymity tool**: it does not hide your IP address.

## Limits

- Windows 11, or a recent Windows 10. The `.exe` has no commercial code-signing certificate, so Windows may show a warning, and Defender has flagged one version by mistake (`Wacatac.B!ml`, an automatic guess). If in doubt, read the code and build it yourself with `build.cmd`.
- Some company and mobile networks block direct connections.
- The sharer uploads one copy of the video per viewer. Rooms hold up to 16 people.

## Build and publish

`build.cmd` builds the program with the compiler that ships with Windows. `publish.cmd 1.0.6` builds, signs and pushes a new version. The private signing key stays on the publisher's PC, outside the repository. If you fork this project, clear `PublicKey` and `Repository`, set `AppVersion` back to `0.0.0` in `P2PScreenShare.cs`, then run `publish.cmd 1.0.0 owner/repository`.
