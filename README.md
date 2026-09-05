# Kerkenez News

<p align="center">
  <img src="app.ico" width="80" height="80" alt="Kerkenez News Icon" />
</p>

<p align="center">
  <b>Local-first news feed reader client with optional executive AI summarization.</b><br>
  Distraction-free, privacy-respecting, lightweight desktop client for Windows.
</p>

<p align="center">
  <a href="#features">Features</a> •
  <a href="#architecture--ai-backends">AI Backends</a> •
  <a href="#getting-started">Getting Started</a> •
  <a href="#building-from-source">Building from Source</a> •
  <a href="#privacy--license">Privacy & License</a>
</p>

---

## ✨ Features

- **Local-First & Offline Capable**: Your feeds, articles, and summaries are stored locally on your device in lightweight JSON storage. Zero telemetry, zero tracking.
- **Executive AI Summaries**: Automatically generates concise, bulleted briefings highlighting critical facts, numbers, and impact from long news articles.
  - Cached summaries: Summaries are persisted so compute is never wasted re-processing articles.
  - Battery Saver: Automatically pauses local LLM inference when running on laptop battery.
  - Configurable startup: Option to preload models into VRAM on app launch, or unload instantly after summarization.
- **Feed & Content Management**:
  - Supports standard RSS and Atom feeds.
  - **Single-Click Status Toggle**: Click the status indicator to instantly pause or resume any feed.
  - **OPML Support**: Seamlessly import and export OPML feed collections.
  - **Automatic Retention**: Keep disk usage lean with automatic cleanup after *X* days (3, 7, 14, 30+ days), while keeping bookmarked articles safe forever.
  - Paused feeds are automatically excluded from network sync and hidden from active headlines.
- **Modern, Ergonomic Interface**:
  - **Sortable Columns**: Clickable table headers (Headline, Source, Date) with 3-state sorting (Ascending, Descending, Default).
  - **Full-Width Reading Pane**: Smooth horizontal scrollbar for long headlines without clipping or vertical bar clutter.
  - **Persistent Layout**: Remembers column widths, right-hand reading pane width, and AI summary height between sessions.
  - **UI Scaling Presets**: Quick-click sizing presets for window proportions, pane widths, and summary heights.
  - **Bookmarks ("Saved")**: Pin critical news stories for permanent offline reference.
- **Bilingual Localization**: Built-in support for **English** and **Turkish** with instant switching.
- **Zero Third-Party Bloat**: Built directly on native .NET 10 Windows Forms with no heavy third-party framework overhead.

---

## 🤖 Architecture & AI Backends

Kerkenez News adapts to your hardware and privacy preferences:

1. **llama.cpp (Local Embedded / Managed Server)**:
   - Run open GGUF models directly on your GPU (NVIDIA, AMD, or CPU).
   - Manages the local llama-server process automatically with custom port, context size, and GPU layer settings.
2. **Ollama**:
   - Connects to your existing local Ollama instance (e.g. `http://127.0.0.1:11434`) and runs your chosen local model.
3. **Cloud LLM**:
   - OpenAI, Claude, or any compatible OpenAI-spec endpoint with custom base URL and API keys.
4. **None (Offline / Pure Reader)**:
   - Completely disables AI processing for a blazing-fast, lightweight, traditional RSS reading experience.

---

## 🚀 Getting Started

### System Requirements
- **OS**: Windows 10 (Build 19041+) or Windows 11 (x64)
- **Runtime**: [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (or use self-contained single-file releases)
- **Optional Local LLM**: Dedicated GPU with VRAM recommended if using local GGUF models via llama.cpp or Ollama.

### Running Pre-built Binaries
1. Download the latest release from the [Releases](https://github.com/KerkenezDev/KerkenezNews/releases) page.
2. Extract or run `KerkenezNews.exe`.
3. Open **Feeds** to import an OPML file or add your favorite RSS sources.
4. (Optional) Open **Settings** to select your AI backend, configure model paths, or adjust UI scaling.

---

## 🛠️ Building from Source

### Prerequisites
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- Visual Studio 2022 / 2025 or Visual Studio Code with C# Dev Kit

### Build & Run
Clone the repository and build using the .NET CLI:

```bash
git clone https://github.com/KerkenezDev/KerkenezNews.git
cd KerkenezNews

# Build Release
dotnet build -c Release

# Run
dotnet run -c Release
```

### Publishing Single-File Executable
To generate a self-contained, standalone single executable that does not require .NET to be pre-installed:

```bash
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o "publish"
```

---

## 🔒 Privacy & Data Storage

All user configurations, feed lists, articles, and AI summaries are stored strictly on the local machine under:
`%AppData%\Kerkenez\news\`

- No data is ever sent to KerkenezDev servers.
- No analytics, telemetry, or third-party trackers are included.
- When local AI (llama.cpp or Ollama) is used, article content never leaves your computer.

---

## 📄 License

This project is licensed under the [MIT License](LICENSE) - see the [LICENSE](LICENSE) file for details.

Copyright &copy; 2026 Ahmet İsmail Eraslan.
