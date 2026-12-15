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
  <a href="#local-recommendations--encrypted-telemetry">Recommendations &amp; Telemetry</a> •
  <a href="#companion-cli-knews--agent-integration">Companion CLI (knews)</a> •
  <a href="#architecture--ai-backends">AI Backends</a> •
  <a href="#getting-started">Getting Started</a> •
  <a href="#building-from-source">Building from Source</a> •
  <a href="#privacy--data-storage">Privacy &amp; Data Storage</a>
</p>

---

## ✨ Features

- **Local-First & Offline Capable**: Your feeds, articles, summaries, and optional local reading signals are stored strictly on your device under `%AppData%\Kerkenez\news\`. Zero remote telemetry, zero cloud analytics, and zero third-party trackers.
- **Personalized "Recommended" Ranking (On-Device)**:
  - Lightweight local recommendation engine ranks news based on your reading habits without any data ever leaving your PC.
  - Always-visible **Order** dropdown (`Recommended`, `Latest First`, `Oldest First`, `Headline A–Z / Z–A`, `Source A–Z / Z–A`) synced two-way with clickable table column headers and remembered in `config.json`.
  - Balances your top relevant stories with fresh breaking news, discovery fillers, source/duplicate diversity guards, and gentle cold-start exploration.
- **Executive AI Summaries & Article Q&A**:
  - Automatically generates concise, bulleted briefings highlighting critical facts, numbers, and impact from long news articles.
  - **Ask More (Article Q&A)**: Interactive follow-up Q&A and multi-turn chat grounded strictly in the article text and links, with streaming responses and rich Markdown rendering.
  - **Batch Summarization**: Optionally batch multiple articles per LLM request (`BatchSummarizeSize`) to respect cloud API RPM limits.
  - **Cached Summaries**: Summaries are persisted so compute is never wasted re-processing articles.
  - **Battery Saver**: Automatically pauses local LLM inference (`llama.cpp` / `Ollama`) when running on laptop battery.
  - **Configurable Startup**: Option to preload models into VRAM on app launch, or unload instantly after summarization.
- **Feed & Content Management**:
  - Supports standard RSS and Atom feeds.
  - **Single-Click Status Toggle**: Click the status indicator to instantly pause or resume any feed.
  - **OPML Support**: Seamlessly import and export OPML feed collections.
  - **Automatic Retention**: Keep disk usage lean with automatic cleanup after *X* days (3, 7, 14, 30+ days), while keeping bookmarked articles safe forever.
  - Paused feeds are automatically excluded from network sync and hidden from active headlines.
- **Modern, Ergonomic Interface**:
  - **Persistent Order & Sortable Columns**: Top-bar **Order** selector and clickable table headers (Headline, Source, Date) stay synced and remember your chosen sort order across restarts.
  - **Full-Width Reading Pane**: Smooth horizontal scrollbar for long headlines without clipping or vertical bar clutter.
  - **Persistent Layout**: Remembers column widths, right-hand reading pane width, and AI summary height between sessions.
  - **UI Scaling Presets**: Quick-click sizing presets for window proportions, pane widths, and summary heights.
  - **Bookmarks ("Saved")**: Pin critical news stories for permanent offline reference.
- **Bilingual Localization**: Built-in support for **English** and **Turkish** with instant switching.
- **Optional Companion CLI (`knews`)**: Downloadable directly from **Settings → Companion CLI (`knews`)** via SHA-256 verified GitHub Releases, exposing telemetry-ranked briefings, background summarization into SQLite, grounded Q&A, and agent telemetry feedback.
- **Zero Third-Party Bloat**: Built directly on native .NET 10 Windows Forms + SQLite WAL (`Microsoft.Data.Sqlite`) with no heavy framework overhead.

---

## 🧠 Local Recommendations & Encrypted Telemetry

Kerkenez News includes an optional, 100% on-device personalization system designed for privacy, speed, and control:

### On-Device Ranking Algorithm
- **Lightweight & Instant**: Runs purely locally in milliseconds with zero external ML dependencies or cloud calls.
- **Empirical Bayes + Recency Decay**: Learns topic and source affinities across feeds, feed categories, headline keywords/bigrams, and authors, applying exponential recency decay so your profile adapts naturally as your interests shift.
- **Interest, Freshness & Exploration Blend**: Keeps your most relevant stories near the top while mixing in fresh breaking items and balanced discovery fillers—and performs gentle cold-start exploration when little history exists yet.
- **Diversity & Anti-Repetition Guards**: Prevents a single feed or near-duplicate headline cluster from flooding top slots, and can keep unread stories prioritized above already-read articles.
- **Sticky Sort Preference**: Your last chosen `Order` (e.g., `Recommended`, `Latest First`, `Headline A–Z`) is always saved to `config.json` and restored on launch.

### High-Signal Local Telemetry (What Is Captured)
Only meaningful reading signals are kept—raw sub-500ms clicks and noise are automatically discarded:
- **Length-Normalized Active Dwell**: Tracks focused, idle-gated reading time (pauses when unfocused or after 45s of Windows inactivity) normalized against expected reading time from both the article body word count and (when visible) the AI summary word count.
- **Low-Weight Scroll Depth & Completion**: Intentionally weighted lightly so readers who mainly rely on AI summaries are never penalized.
- **Explicit & AI Interactions**: **Ask More** follow-up questions/chat turns/answer copies/link clicks, bookmarks, browser opens, external link clicks, summary copies, and feed subscribe/pause/resume/remove actions.
- **Implicit Negative Signals**: Quick bounces (with adjusted thresholds for short blurbs) and repeated viewport impression skips.

### Envelope Encryption (Zero Cloud Upload)
- **DPAPI-Protected Master Key**: A random **256-bit AES-GCM** key is generated once and stored encrypted via **Windows DPAPI (`CurrentUser` scope)** in `%AppData%\Kerkenez\news\telemetry.key`.
- **Authenticated Encrypted Batches**: Batched interaction records are encrypted with **AES-256-GCM** (per-batch random 96-bit nonce and authenticated headers) inside monthly `.knt` files under `%AppData%\Kerkenez\news\telemetry\`.
- **Strictly Local**: Telemetry data never leaves your computer.

### Full User Control (`Settings → Recommendations & Local Telemetry`)
- Independently toggle **personalized Recommended ordering** and **local telemetry collection** on or off.
- Pick your feed balance mode: **Focused**, **Balanced**, or **Exploratory**.
- Toggle **Keep unread news above already-read articles** and **Limit repeated sources and near-duplicate headlines back-to-back**.
- Set telemetry retention (**7–3650 days**, default **365 days**), inspect your live learning stage (`Cold Start` / `Learning` / `Personalized`) and encrypted store statistics, or wipe all telemetry and learned preferences in one click with **Clear Telemetry & Reset Learning**.

---

## ⌨️ Companion CLI (`knews`) & Agent Integration

Kerkenez News ships an optional standalone console CLI (`knews.exe`) designed for both interactive scripts and local voice/text agents (such as `KerkenezAgent`).

- **Optional Installation**: In Kerkenez News, open **Settings → Companion CLI (`knews`)** and click **Install CLI** to download and SHA-256 verify `knews.exe` from the matching GitHub Release into `%LOCALAPPDATA%\Programs\Kerkenez\bin\knews.exe` (and optionally add it to your User `PATH`).
- **Low-Latency Agent Briefing Flow**:
  1. `knews top --count 5 --max-age 15 --summarize-bg --plain --json` — returns the top 5 telemetry-ranked unread headlines **immediately** (zero LLM wait) while spawning a detached single-instance worker to summarize them in rank order into `news.db`.
  2. `knews summary <article_id> --wait --timeout 45 --plain --json` — returns immediately if ready (including TTS-friendly `summary_plain`), or bumps priority and waits for the background worker.
  3. `knews ask <article_id> "<question>" --json` & `knews read <article_id> --fetch-full --mark-read --plain --json` — grounded Q&A and full-article reading.
  4. `knews feedback <article_id> --signal opened|summary-read|followup|dismissed|skipped --mark-read --json` — feeds agent interactions back into the on-device recommender.
- **Full CLI Parity**: `status`, `profile`, `feeds list|add|pause|resume|remove`, `sync`, `list`, `search`, `read`, `mark`, `summarize`, `ask`, `feedback`, plus `--skill` to print the agent `SKILL.md`.

> [!WARNING]
> **Agent VRAM / OOM Warning (`--start-llama`):**
> By default, `knews` **never** starts `llama-server.exe`. In agent setups that already hold a local LLM in GPU VRAM, **do NOT pass `--start-llama`**—spawning a second `llama-server` instance risks GPU OOM or severe VRAM thrashing. Omit `--start-llama` and let `knews` connect to the already-running endpoint via `config.json` or `--endpoint <url> --model <name>` (or use Ollama / a Cloud backend). Only pass `--start-llama` in standalone headless sessions when no other process owns GPU VRAM.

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
4. (Optional) Open **Settings** to select your AI backend, tune recommendation & local telemetry preferences, or adjust UI scaling.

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

### Publishing Single-File Executables
To generate framework-dependent single-file executables (requiring the .NET 10 Desktop Runtime):

```bash
dotnet publish KerkenezNews.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o "publish"
dotnet publish knews/knews.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o "publish-cli"
```

---

## 🔒 Privacy & Data Storage

All user configurations, feed lists, articles, AI summaries, and optional local telemetry are stored strictly on your machine under `%AppData%\Kerkenez\news\`:

- `config.json` — application preferences, UI layout, and chosen headline sort order.
- `news.db` — concurrent SQLite WAL database storing feeds, cached articles, AI summaries, and background summary job states (automatically migrated once from legacy `feeds.json` / `articles.dat`, keeping `.migrated.bak` backups).
- `telemetry.key` & `telemetry/*.knt` — optional DPAPI-protected 256-bit AES-GCM key and encrypted monthly reading-signal batches.

**Privacy guarantees:**

- **No remote telemetry or tracking**: No usage data, analytics, or crash reports are ever sent to KerkenezDev servers, and no third-party trackers are included.
- **Local-only encrypted telemetry**: Reading signals never leave your PC, are encrypted with AES-256-GCM + Windows DPAPI (`CurrentUser`), and can be disabled or permanently wiped anytime in **Settings**.
- **Local vs. Cloud AI**: When local AI (`llama.cpp` or `Ollama`) is used, article content never leaves your computer. If Cloud LLM is configured, only the article text needed for summarization or **Ask More** Q&A is sent to your chosen endpoint, and API keys are stored DPAPI-encrypted locally.
- **Clean Uninstall**: Uninstalling removes shortcuts, Windows Add/Remove Programs registration, and `%AppData%\Kerkenez\news\` without affecting other Kerkenez applications.

---

## 📄 License

This project is licensed under the [MIT License](LICENSE) - see the [LICENSE](LICENSE) file for details.

Copyright &copy; 2026 Ahmet İsmail Eraslan.
