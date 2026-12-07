# RAM Trace V2.1

RAM Trace is a lightweight native Windows memory-monitoring and analysis application for continuous local monitoring. It provides live physical RAM readings, process-level memory measurements, Windows service information and a reconciled view of physical memory usage without requiring administrator privileges.

## Download

Download the latest production release from the [official Releases page](https://github.com/tajuddinkh/RAM-Trace/releases/latest).

Release assets for V2.1:

- `RAM-Trace.exe`: standalone Windows executable.
- `RAM-Trace-V2.1.0-Portable.zip`: portable distribution.
- `SHA256.txt`: release integrity checksums.

The complete production source is available under `src/`.

## Main features

- Live physical RAM monitoring and daily average, peak and minimum values.
- Genuine Private Working Set (PWS) readings, with separate Private Bytes and Working Set views where available.
- Explicit unavailable measurements and partial group indicators.
- Familiar and technical process names, Windows service mapping and grouped processes.
- Search and filtering of processes and services, with memory severity indicators.
- Ownership-based Memory Breakdown, measured Windows kernel memory where available and calculated system/shared residual.
- Transparent physical RAM reconciliation and local Daily History.
- Structured Process Information and an embedded searchable offline Process Guide.
- Professional Ocean Slate native WinForms interface, incremental grid updates, tray operation and resource-aware CPU throttling.
- Local diagnostics enabled by default, with version-specific diagnostic folders and executable build identity.

## Understanding memory measurements

Private Working Set is resident private physical memory. Private Bytes is private committed memory and is not necessarily resident RAM. Working Set includes resident memory that may contain shared pages. RAM Trace keeps these counters separate.

Some Windows processes restrict access to memory measurements. When a reliable Private Working Set value cannot be obtained, RAM Trace identifies it as unavailable (N/A), rather than reporting zero. Alternative counters are available in separately labelled views where supported. Partial group measurements are marked explicitly. Historical process averages and peaks are available only for eligible PWS samples; alternative views show live readings.

Memory Breakdown uses genuine PWS for process-private accounting. Ownership classification is conservative and heuristic; descriptive file metadata is not publisher authentication. The remaining system/shared component is calculated rather than independently measured in full. A reconciled total does not imply that every underlying allocation has been independently identified. PWS coverage is a process-count measure, not a percentage of physical-memory accuracy.

Daily averages are arithmetic sample averages, not elapsed-time-weighted averages. Tracked duration is estimated from valid system samples. Long sampling gaps and different process sampling intervals can affect these statistics.

## Platform requirements

- Windows 10 or Windows 11 with .NET Framework 4.8 or a compatible later in-place runtime.
- Standard-user operation; native WinForms.
- No installation required for portable use.

## Portable use

Download and extract the portable ZIP, then run `RAM-Trace.exe`. RAM Trace stores local state, history and diagnostic information under `%LOCALAPPDATA%\RamLight`. Existing compatible history is retained on upgrade; back up that folder before upgrading if you want a separate recovery copy.

## Diagnostics and privacy

RAM Trace operates locally without telemetry, application networking or cloud services. Diagnostics start automatically at each launch and may be disabled or restarted from the Diagnostics control. A session is limited to 30 MiB, and up to ten recognised sessions are retained. A size limit or recording error is indicated explicitly. Diagnostic folders use the running technical version and local session start time. Normal closure generates a summary where storage permits.

Diagnostic records may include process names, service information and executable paths. Review them before sharing; stop recording first if you need the final summary.

## Build from source

Install the .NET Framework 4.8 Developer Pack and compatible Visual Studio MSBuild desktop tools. From a Visual Studio Developer Command Prompt, run:

```bat
cd src
build.cmd
```

Alternatively open `src/RAMTrace.sln` and build the Release configuration, Any CPU. The executable is generated at `src/bin/Release/RAM-Trace.exe`. The Process Guide is embedded; the supplied text glossary is a separate offline reference, not a runtime dependency. To verify the glossary against the embedded source using Windows PowerShell, run `powershell -NoProfile -ExecutionPolicy Bypass -File src/Sync-Guide-Glossary.ps1 -Verify` from the repository root.

## Release integrity

SHA-256 checksums for the executable and portable ZIP are supplied in `SHA256.txt`. To compare the downloaded file with its recorded hash, run `Get-FileHash -Algorithm SHA256 .\RAM-Trace.exe` in PowerShell. The release is unsigned unless explicitly stated otherwise. Windows may display SmartScreen or reputation warnings. Checksums compare file contents but do not establish publisher authenticity.

## Licence

RAM Trace is released under the MIT License. See [LICENSE](LICENSE).

## Author

Designed and developed by Tajud Din.
