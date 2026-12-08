# 🛠️ TestCapture — Developer Guide

Developer documentation for building, extending, and publishing the TestCapture app.

---

## Prerequisites

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (Windows)
- Windows 10/11 (WinForms app)
- Visual Studio 2022+ or VS Code with C# extension

---

## Clone & Build

```bash
git clone <repo-url>
cd TestCapture
dotnet restore
dotnet build
```

---

## Run (Debug)

```bash
dotnet run
```

---

## Publish (Single File EXE)

```bash
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true <<< For distributing your WinForms tool to users, output = bin\Release\net8.0-windows\win-x64\publish\
dotnet publish -c Release -o .\publish <<< For your own machine with .NET already installed, the shorter command is usually sufficient, output = root folder .\publish
```

Output: `bin\Release\net8.0-windows\win-x64\publish\TestCapture.exe`

The published EXE is self-contained — no .NET runtime needed on target machines.

---

## Project Structure

```
TestCapture/
├── Program.cs                  # Entry point, DPI awareness (SetProcessDPIAware)
├── MainForm.cs                 # Main window: session mgmt, hotkeys, capture, retake, move folder
├── FloatingToolbar.cs          # Always-on-top toolbar with capture buttons
├── ScreenshotService.cs        # Screenshot capture (Snip, Window, CopyFromScreen), resume support
├── GlobalHotkey.cs             # F8/F9 global hotkey registration via Win32
├── ExcelReportGenerator.cs     # Excel report with ClosedXML (summary + per-TC sheets)
├── ReportGenerator.cs          # HTML report generator (grouped sections, TOC)
├── StatusDialog.cs             # OK/NOK status input per test case before Excel generation
├── ManageScreenshotsDialog.cs  # Checkbox batch delete/reorder, rename sheet, edit desc, retake, renumber
├── TestCapture.csproj          # Project file (net8.0-windows, self-contained publish)
├── nuget.config                # NuGet package source
├── README.md                   # QE user documentation
└── README-Developer.md         # This file
```

---

## Dependencies

| Package | Version | Purpose |
|---------|---------|---------|
| [ClosedXML](https://github.com/ClosedXML/ClosedXML) | 0.104.1 | Excel report generation |

---

## Key Design Decisions

| Area | Approach |
|------|----------|
| **DPI Awareness** | `SetProcessDPIAware()` in `Program.cs` for correct multi-monitor captures |
| **Window Capture** | `CopyFromScreen` + `DwmGetWindowAttribute` bounds (reliable across DPI/monitors) |
| **Delayed Capture (F9)** | Captures entire virtual screen then crops to foreground window — avoids stealing focus |
| **Toolbar Persistence** | Keep-alive timer (5s) + close prevention; checks `IsDisposed` before operations |
| **Session Management** | Clean Start/Stop/Resume cycle; Stop sets `_service = null` to fully clear state |
| **Session Validation** | `ValidateSession()` checks folder existence before any operation; resets on deletion |
| **Folder Move** | Browse during active session offers `Directory.Move`; only prompts when `_service != null` |
| **Resume Support** | `ScreenshotService(existingFolder)` constructor parses last counter from filenames |
| **Retake Mode** | `_retakeTargetFile` field in MainForm; next capture replaces that file instead of creating new |
| **Manager Selection** | Details ListView with checkboxes and MultiSelect; checked indices take priority over highlighted rows |
| **Reorder** | Move chosen steps one position while preserving relative order; persist sequential counters using two-pass temporary renames |
| **Manager Instructions** | Preserve original icons/action descriptions; append multi-select guidance in a scrollable instructions textbox |
| **File Naming** | `{counter:D3}_[{SheetName}]_{Description}_{HH-mm-ss}.png` — sorted by counter |

---

## Architecture Overview

```
┌─────────────┐     hotkeys      ┌──────────────────┐
│  MainForm   │◄────────────────►│  GlobalHotkey    │
│  (session)  │                  └──────────────────┘
│             │
│             │──── creates ────►┌──────────────────┐
│             │                  │ FloatingToolbar   │
│             │◄── CaptureNow ──│ (always on top)   │
│             │                  └──────────────────┘
│             │
│             │──── uses ───────►┌──────────────────┐
│             │                  │ScreenshotService │
│             │                  │ (capture + save)  │
│             │                  └──────────────────┘
│             │
│             │──── generates ──►┌──────────────────┐
│             │                  │ ExcelReport /     │
│             │                  │ HtmlReport        │
│             │                  └──────────────────┘
│             │
│             │──── manages ────►┌──────────────────┐
│             │                  │ManageScreenshots  │
│             │                  │ (reorder/retake)  │
└─────────────┘                  └──────────────────┘
```

---

## Adding Features

- **New capture mode**: Add method in `ScreenshotService.cs`, wire in `MainForm.cs` capture methods
- **New hotkey**: Register in `StartSession`, handle in `WndProc`, dispose in `CleanupSession`
- **New manage action**: Add button + handler in `ManageScreenshotsDialog.cs`
- **Reports**: Both generators read `.png` files from folder — any filename changes are reflected on regeneration
- **Sheet grouping**: Based on `[SheetName]` in filename
- **Step ordering**: Based on counter prefix (files sorted alphabetically = numerically by counter)

---

## Key Flows

### Session Lifecycle
1. **Start**: `CleanupSession()` → new `ScreenshotService` → register hotkeys → show toolbar
2. **Stop**: `CleanupSession()` → `_service = null` → `_retakeTargetFile = null` → reset UI
3. **Resume**: Same as Start but uses `ScreenshotService(existingFolder)` constructor

### Session Validation Flow
1. `ValidateSession()` called before Open Folder, Manage, HTML Report, Excel Report
2. Checks `_service != null` and `Directory.Exists(_service.OutputFolder)`
3. If folder deleted: shows warning, calls `CleanupSession()`, sets `_service = null`, resets UI
4. Returns `false` to abort the operation

### Folder Move Flow
1. User clicks `...` during active session (`_service != null`)
2. Detects active session with existing folder → shows Yes/No/Cancel
3. Yes: `CleanupSession()` → `Directory.Move()` → new `ScreenshotService(destination)` → re-create toolbar/hotkeys
4. On IOException: shows error, re-creates session at original location
5. No: just updates `_outputPathBox.Text` for next Start
6. Cancel: does nothing
7. After Stop (`_service == null`): browse just updates textbox, no prompt

### Retake Flow
1. `ManageScreenshotsDialog.OnRetake` → sets `RetakeFilePath`, returns `DialogResult.Retry`
2. `MainForm` receives retry → sets `_retakeTargetFile`
3. Next `DoSnipCapture`/`DoWindowCapture`/`CaptureWithDelay` checks `_retakeTargetFile`
4. If set: replaces file, clears `_retakeTargetFile`
5. If not set: normal save via `ScreenshotService`

### Reorder Flow
1. `SelectedIndices()` returns checked indices, falling back to highlighted indices when no rows are checked.
2. `MoveSelected(-1)` scans upward moves from top to bottom; `MoveSelected(1)` scans downward moves from bottom to top. Selected steps swap only with adjacent unselected steps, preserving relative order.
3. `PersistOrder()` assigns sequential, equal-width counter prefixes; invalid counter prefixes produce a warning instead of renaming.
4. `ApplyRenames()` checks destination conflicts, stages changed files to unique `.tmp` paths, then assigns final names. On I/O or permission failure, it attempts rollback and reports any recovery failures.
5. `LoadFiles()` re-reads the directory and restores chosen files as checked/highlighted rows using their new paths.
6. `OnRenumber` uses the same persistence path without changing list order.

### Batch Delete Flow
1. `OnDelete` snapshots chosen paths via `SelectedFiles()` and confirms the count before permanent deletion.
2. `DeleteFiles()` releases the preview, deletes each chosen file, and collects individual I/O or permission failures.
3. Reload the list, retain failed files as chosen when present, and show any deletion failures.
4. `OnListKeyDown` handles Ctrl+A (check all), Ctrl+D (clear checks/highlights), and Delete while the list has focus.
5. Sheet actions, description editing, and retaking require exactly one chosen file; their buttons are disabled otherwise.
6. Regenerate reports to reflect reordered or deleted files.

### Resume Flow
1. User picks existing folder via `FolderBrowserDialog`
2. `ScreenshotService(existingFolder)` constructor called
3. `GetNextCounter` parses last file's counter + 1
4. New captures append after existing files

---

## Common Issues

| Issue | Cause | Fix |
|-------|-------|-----|
| `ObjectDisposedException` on new session | Old toolbar/timer not properly disposed | `CleanupSession()` stops timer, checks `IsDisposed` |
| `ObjectDisposedException` in Manage retake | `Hide()`/`Show()` on modal dialog | Retake closes dialog, uses toolbar for capture |
| `DirectoryNotFoundException` on report gen | Session folder deleted externally | `ValidateSession()` detects and resets gracefully |
| Move prompt after Stop | `_service` not nulled on Stop | `StopSession` now sets `_service = null` |
| Black bars in screenshot | DPI mismatch on extended displays | `SetProcessDPIAware()` + virtual screen `CopyFromScreen` |
| Toolbar disappears | Lost TopMost or hidden by fullscreen app | Keep-alive timer re-asserts `TopMost` every 5s |
| Dropdown closes on capture | Snip/Window modes steal focus | F9 delayed capture (3s without focus change) |
| Excel file locked | Previous report still open | App shows warning; close Excel or use new session name |
| Steps out of order | Screenshots captured across sessions | Use ⬆⬇ to reorder, 🔢 to renumber |
| Move folder fails | Cross-drive or permissions | IOException caught, session restored at old location |

---

## Testing Checklist

- [ ] Start/Stop session multiple times without crash
- [ ] After Stop, browse Save To without move prompt
- [ ] Resume existing folder — counter continues correctly
- [ ] F8 Snip mode captures region
- [ ] F8 Window mode captures active window correctly
- [ ] F9 delayed capture works with dropdowns open
- [ ] Multi-monitor / extended display captures correctly
- [ ] Manage: delete, delete all in sheet, rename sheet, edit description
- [ ] Manage: checkbox selection persists when clicking Delete or move buttons
- [ ] Manage: Ctrl+A checks all; Ctrl+D clears checks/highlights; highlighted rows are the fallback when no boxes are checked
- [ ] Manage: contiguous and noncontiguous selections move up/down one position, preserving relative order and checks
- [ ] Manage: top/bottom boundary selections, all-selected, empty-list and single-step cases behave correctly
- [ ] Manage: batch delete confirmation count is correct; Cancel deletes nothing; confirmed deletion removes all chosen files
- [ ] Manage: deletion failures are reported and failed files remain chosen
- [ ] Manage: renumber preserves selection; rename conflicts and I/O failures show errors without silently overwriting files
- [ ] Manage: sheet actions, description editing and retaking are disabled unless exactly one step is chosen
- [ ] Manage: original icons/action instructions remain; appended multi-select guidance is accessible by scrolling
- [ ] Manage: regenerated HTML/Excel reports reflect batch moves and deletions
- [ ] Manage: retake via snip (F8) and delayed (F9) replaces file
- [ ] Browse path during active session → Yes moves folder and resumes
- [ ] Browse path during active session → No just updates textbox
- [ ] Delete session folder externally → graceful error on next action
- [ ] Excel report: summary with links, OK/NOK colors, images in correct order
- [ ] HTML report: grouped sections, table of contents, correct order
- [ ] Published single-file EXE runs on clean Windows machine
- [ ] Empty "Save To" creates folder next to exe without crash