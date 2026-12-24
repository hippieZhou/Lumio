# Privacy Policy — Lumio Player

English | [简体中文](PRIVACY_POLICY.md)

**Last Updated:** December 25, 2026  
**Application:** Lumio Player (Lumio)  
**Publisher:** hippieZhou  

---

## 1. Overview

Lumio Player ("the App") is a local IPTV and live-stream desktop media player for Windows. We respect your privacy and are committed to protecting it. This Privacy Policy explains how information is handled when you use the App, in compliance with Microsoft Store Policies and applicable privacy laws.

## 2. Information We Do Not Collect

Lumio Player is designed to operate entirely locally on your device. We **do not** collect, transmit, store on external servers, sell, or share any of the following:

- Personal identifiable information (such as your name, email address, phone number, or physical address);
- Account credentials (the App does not require sign-in or registration);
- Usage analytics, behavioral tracking, telemetry, or advertising identifiers;
- Your imported playlists, channel lists, watch history, or diagnostic logs.

## 3. Data Stored Locally on Your Device

To provide core playback and personalization features, the App stores the following data **exclusively on your local Windows device** within the application's local data directory:

- **Playlist & Playback Database (SQLite):** User-imported M3U/M3U8 subscription sources, parsed channels, favorite markers, recent watch history, and cached XMLTV EPG program schedules.
- **Preferences & Settings:** Theme selection (Light/Dark/System), display language, volume level, active subscription source, last-played channel, startup preference, and LibVLC playback enhancement options (`playback-enhancement.json`).
- **Local Diagnostic Logs:** Application runtime logs written locally via Serilog for troubleshooting errors. These logs never leave your device unless you manually choose to share them (for example, when submitting a GitHub issue).

All local data remains under your control and is protected by your Windows user account permissions.

## 4. Network Access & Third-Party Services

Because Lumio Player is a media streaming client, it uses your device's network connection solely to fulfill actions you initiate:

- Fetching remote M3U/M3U8 playlist files and XMLTV EPG data from URLs you configure;
- Playing audio/video streams, loading channel logos, and performing latency checks (HTTP/TCP) against the stream hosts in your playlists;
- Opening external links when you explicitly click them (such as the GitHub repository or issue tracker in the About tab).

When connecting to user-configured stream or playlist servers, your device sends standard network metadata (such as your IP address and the configured `User-Agent` header) directly to those third-party servers. Lumio Player does not control and is not responsible for the privacy practices of third-party stream or EPG providers.

## 5. User Controls & Data Deletion

You have complete control over all data stored by the App:

- **In-App Management:** You can delete individual subscription sources, clear favorites, or reset playback enhancement settings directly in the App's Settings dialog.
- **Logs Access:** You can open and delete local log files at any time via **Settings → About → Open Logs Folder**.
- **Complete Removal:** Uninstalling Lumio Player through Windows Settings removes the packaged application and its local app data container.

## 6. Children's Privacy

Lumio Player does not knowingly collect any personal information from anyone, including children under the age of 13 (or the equivalent minimum age in your jurisdiction).

## 7. Changes to This Privacy Policy

We may update this Privacy Policy from time to time to reflect changes in the App or legal requirements. Any updates will be published at this URL with a revised **Last Updated** date.

## 8. Contact Us

If you have any questions or concerns about this Privacy Policy, please contact the developer:

- **Developer:** hippieZhou
- **Email:** hippiezhou@outlook.com
- **GitHub Issues:** https://github.com/hippieZhou/Lumio/issues
