using System;
using System.Linq;
using System.Collections.Generic;
namespace RamLight
{
    internal sealed class GuideEntry
    {
        internal readonly string Category, Title, Body, Alias;
        internal GuideEntry(string category,string title,string body,string alias) { Category=category; Title=title; Body=ProcessGuideContent.WindowsLines(body); Alias=alias; }
        internal bool Matches(string query) { return ProcessGuideContent.Contains(Category,query)||ProcessGuideContent.Contains(Title,query)||ProcessGuideContent.Contains(Body,query)||ProcessGuideContent.Contains(Alias,query); }
        internal bool Exact(string query) { return Alias.Split(new[]{" / "},StringSplitOptions.None).Any(x=>x.Length>0 && string.Equals(x,query,StringComparison.OrdinalIgnoreCase)); }
    }
    internal static class ProcessGuideContent
    {
        internal static string WindowsLines(string text) { return (text??"").Replace("\r\n","\n").Replace("\r","\n").Replace("\n","\r\n"); }
        internal static bool Contains(string text,string query) { return (text??"").IndexOf(query??"",StringComparison.OrdinalIgnoreCase)>=0; }
        internal static bool MatchesGroup(ProcessGroupSample g,string query) { if(g==null) return false; if(string.IsNullOrWhiteSpace(query)) return true; string q=query.Trim(); return Contains(g.Name,q)||Contains(g.TechnicalName,q)||Contains(g.Type,q)||Contains(g.Services,q)||Contains(g.BelongsTo,q)||Contains(g.Company,q); }
        internal static GuideEntry[] Entries { get { return ContentHolder.Items; } }
        private static class ContentHolder {
        static ContentHolder() { }
        internal static readonly GuideEntry[] Items = new GuideEntry[] {
            new GuideEntry(@"Getting Started",@"Purpose and important notes",@"This reference explains common Windows and application process names that can look cryptic in Task Manager or RAM Trace. RAM Trace also shows these explanations inside the application when you select a row.

Important: A technical process name is not automatically suspicious. Windows, security tools, browsers and virtualisation software use many short executable names. RAM Trace keeps the technical name visible for diagnostics, but shows a familiar name first.

A Windows service can also run inside svchost.exe. When this happens, RAM Trace shows the actual Windows service display names attached to that Service Host row.

Use the process search to filter the visible list. The full snapshot still contributes to coverage, historical statistics and Memory Breakdown.",@""),
            new GuideEntry(@"Understanding Memory Measurements",@"PWS, commitment and resident memory",@"Private RAM (PWS) is resident private physical memory. Private Bytes is private committed memory, not necessarily resident. Working Set includes resident shared pages. N/A means unavailable, not zero; * indicates a partial group. Compare equivalent Task Manager Details counters. The preferred EX2 PWS route requires compatible updated Windows; Windows 10/11 launch support does not guarantee this API. Units KiB, MiB and GiB use powers of 1024. Sample age is the time since process collection; system and process samples are not simultaneous.

Details show separately labelled fallback counters. Only complete, executable-identity-verified PWS groups enter new daily process averages and peaks. Groups with unresolved identity are shown by technical name for live display only. Path-based keys keep identical executable names at different locations separate. Unverifiable service mappings are withheld; service information is a periodic snapshot. Older basename-keyed records are preserved but not reassigned to path-based groups. Legacy mixed-counter statistics are preserved separately and are not merged. Do not compare Commit size against PWS. Process-private physical memory is intentionally different from total system RAM, because Windows also uses shared/mapped memory, kernel pools, drivers, cache and other system allocations.

RAM Trace's main LIVE RAM figure should be compared with Task Manager's overall ""In use"" memory value, not with the sum of the process rows.",@""),
            new GuideEntry(@"Memory Views",@"Choosing a memory view",@"Private RAM (PWS) is the default. Private Bytes (Commit) and Working Set are independent live counters. Historical columns are hidden for alternative views because there is no valid separate historical series. Switching views changes presentation only. * means some group members lack the selected measurement.

Thresholds on the selected counter: [1] 250+ MiB, [2] 500+ MiB, [3] 1+ GiB, [4] 2+ GiB. These are magnitude bands, not a safety assessment. Private Bytes does not indicate physical RAM pressure. A browser or virtual machine may legitimately use more than 1 GiB.",@""),
            new GuideEntry(@"Understanding Memory Breakdown",@"Ownership and reconciliation",@"The Memory breakdown tab explains all of LIVE RAM without forcing every byte into an application-owner category.

The first four categories are process-private RAM measured with the same Private Working Set values already collected for the normal process snapshot:

Windows system processes:
Genuine Windows operating-system processes and Windows-hosted service components. The Windows host process vmmem is included here because ownership is based on the Windows/Hyper-V host, not on whichever guest workload happens to use the VM.

Microsoft applications:
Microsoft-owned applications and runtimes that are not treated as core Windows, for example Edge, WebView2, OneDrive, Office, Teams and PowerToys.

Third-party applications:
Software confidently identified as belonging to a non-Microsoft publisher or known third-party product. This label is descriptive only; it does not mean a process is unnecessary, unsafe or excessive.

Unclassified process RAM:
Processes for which RAM Trace does not have strong enough ownership evidence. RAM Trace prefers honest uncertainty rather than guessing. File-version company and product information are descriptive metadata, not cryptographic proof of publisher identity. PWS coverage counts measured process instances, not a percentage of physical RAM accuracy.

Kernel / system / shared:
The existing non-process RAM accounting: Windows kernel plus other Windows, system, shared and mapped memory that cannot honestly be attributed to one process or application.

The four ownership categories are heuristic and retain raw measured PWS subtotals. Accepted process-private RAM plus accepted kernel plus residual reconciles to LIVE RAM when the system sample is valid. Capping is identified; category rows may then differ from accepted accounting totals. Residual includes unmeasured private memory, shared and mapped pages, cache-related allocations and sampling differences. The breakdown does not start another process, service or metadata scan and does not change RAM Trace's accepted measurement semantics.",@""),
            new GuideEntry(@"Windows System Processes",@"Desktop Window Manager (dwm)",@"Technical name: dwm
Familiar name: Desktop Window Manager
Category: Windows System Processes
Belongs to: Windows desktop graphics

Purpose
Renders and composes desktop windows, effects and GPU-accelerated desktop surfaces.

Memory interpretation
Use the selected counter and its coverage. Multiple instances or unavailable readings do not establish a fault.

Important notes
A technical name alone does not establish executable authenticity.",@"dwm"),
            new GuideEntry(@"Windows System Processes",@"Runtime Broker (RuntimeBroker)",@"Technical name: RuntimeBroker
Familiar name: Runtime Broker
Category: Windows System Processes
Belongs to: Windows app permissions

Purpose
Manages permissions and background behaviour for modern Windows applications.

Memory interpretation
Use the selected counter and its coverage. Multiple instances or unavailable readings do not establish a fault.

Important notes
A technical name alone does not establish executable authenticity.",@"RuntimeBroker"),
            new GuideEntry(@"Windows System Processes",@"Windows Explorer (explorer)",@"Technical name: explorer
Familiar name: Windows Explorer
Category: Windows System Processes
Belongs to: Windows desktop / File Explorer

Purpose
Provides the Windows desktop shell, taskbar integration and File Explorer windows.

Memory interpretation
Use the selected counter and its coverage. Multiple instances or unavailable readings do not establish a fault.

Important notes
A technical name alone does not establish executable authenticity.",@"explorer"),
            new GuideEntry(@"Windows System Processes",@"Windows Search Indexer (SearchIndexer)",@"Technical name: SearchIndexer
Familiar name: Windows Search Indexer
Category: Windows System Processes
Belongs to: Windows Search

Purpose
Indexes files and other content so Windows searches are faster.

Memory interpretation
Use the selected counter and its coverage. Multiple instances or unavailable readings do not establish a fault.

Important notes
A technical name alone does not establish executable authenticity.",@"SearchIndexer"),
            new GuideEntry(@"Windows System Processes",@"Windows Search (SearchHost / SearchApp)",@"Technical name: SearchHost / SearchApp
Familiar name: Windows Search
Category: Windows System Processes
Belongs to: Windows Search

Purpose
User-interface/background components for Windows Search.

Memory interpretation
Use the selected counter and its coverage. Multiple instances or unavailable readings do not establish a fault.

Important notes
A technical name alone does not establish executable authenticity.",@"SearchHost / SearchApp"),
            new GuideEntry(@"Windows System Processes",@"Windows Start Menu (StartMenuExperienceHost)",@"Technical name: StartMenuExperienceHost
Familiar name: Windows Start Menu
Category: Windows System Processes
Belongs to: See purpose; executable ownership requires evidence.

Purpose
Hosts the Windows Start menu interface.

Memory interpretation
Use the selected counter and its coverage. Multiple instances or unavailable readings do not establish a fault.

Important notes
A technical name alone does not establish executable authenticity.",@"StartMenuExperienceHost"),
            new GuideEntry(@"Windows System Processes",@"Windows Shell Experience Host (ShellExperienceHost)",@"Technical name: ShellExperienceHost
Familiar name: Windows Shell Experience Host
Category: Windows System Processes
Belongs to: See purpose; executable ownership requires evidence.

Purpose
Hosts parts of the Windows shell and visual interface.

Memory interpretation
Use the selected counter and its coverage. Multiple instances or unavailable readings do not establish a fault.

Important notes
A technical name alone does not establish executable authenticity.",@"ShellExperienceHost"),
            new GuideEntry(@"Windows System Processes",@"Shell Infrastructure Host (sihost)",@"Technical name: sihost
Familiar name: Shell Infrastructure Host
Category: Windows System Processes
Belongs to: See purpose; executable ownership requires evidence.

Purpose
Core Windows shell process responsible for desktop interface elements.

Memory interpretation
Use the selected counter and its coverage. Multiple instances or unavailable readings do not establish a fault.

Important notes
A technical name alone does not establish executable authenticity.",@"sihost"),
            new GuideEntry(@"Windows System Processes",@"Client Server Runtime Process (csrss)",@"Technical name: csrss
Familiar name: Client Server Runtime Process
Category: Windows System Processes
Belongs to: Windows core

Purpose
Essential Windows subsystem process. Do not terminate it.

Memory interpretation
Use the selected counter and its coverage. Multiple instances or unavailable readings do not establish a fault.

Important notes
A technical name alone does not establish executable authenticity.",@"csrss"),
            new GuideEntry(@"Windows System Processes",@"Windows Session Manager (smss)",@"Technical name: smss
Familiar name: Windows Session Manager
Category: Windows System Processes
Belongs to: See purpose; executable ownership requires evidence.

Purpose
Creates and manages Windows user sessions during start-up.

Memory interpretation
Use the selected counter and its coverage. Multiple instances or unavailable readings do not establish a fault.

Important notes
A technical name alone does not establish executable authenticity.",@"smss"),
            new GuideEntry(@"Windows System Processes",@"Windows Start-up Application (wininit)",@"Technical name: wininit
Familiar name: Windows Start-up Application
Category: Windows System Processes
Belongs to: See purpose; executable ownership requires evidence.

Purpose
Starts important Windows services and system processes during boot.

Memory interpretation
Use the selected counter and its coverage. Multiple instances or unavailable readings do not establish a fault.

Important notes
A technical name alone does not establish executable authenticity.",@"wininit"),
            new GuideEntry(@"Windows System Processes",@"Windows Logon Application (winlogon)",@"Technical name: winlogon
Familiar name: Windows Logon Application
Category: Windows System Processes
Belongs to: See purpose; executable ownership requires evidence.

Purpose
Handles parts of Windows sign-in, lock and secure attention.

Memory interpretation
Use the selected counter and its coverage. Multiple instances or unavailable readings do not establish a fault.

Important notes
A technical name alone does not establish executable authenticity.",@"winlogon"),
            new GuideEntry(@"Windows System Processes",@"Windows Registry (Registry)",@"Technical name: Registry
Familiar name: Windows Registry
Category: Windows System Processes
Belongs to: See purpose; executable ownership requires evidence.

Purpose
Represents memory used by Windows registry data structures.

Memory interpretation
Use the selected counter and its coverage. Multiple instances or unavailable readings do not establish a fault.

Important notes
A technical name alone does not establish executable authenticity.",@"Registry"),
            new GuideEntry(@"Windows System Processes",@"Windows Memory Compression (Memory Compression)",@"Technical name: Memory Compression
Familiar name: Windows Memory Compression
Category: Windows System Processes
Belongs to: See purpose; executable ownership requires evidence.

Purpose
Keeps some memory compressed in RAM to reduce paging to disk. This is normally beneficial rather than a problem.

Memory interpretation
Use the selected counter and its coverage. Multiple instances or unavailable readings do not establish a fault.

Important notes
A technical name alone does not establish executable authenticity.",@"Memory Compression"),
            new GuideEntry(@"Windows System Processes",@"Windows System (System)",@"Technical name: System
Familiar name: Windows System
Category: Windows System Processes
Belongs to: Windows kernel / drivers

Purpose
Represents kernel and driver activity not owned by a normal app.

Memory interpretation
Use the selected counter and its coverage. Multiple instances or unavailable readings do not establish a fault.

Important notes
A technical name alone does not establish executable authenticity.",@"System"),
            new GuideEntry(@"Windows System Processes",@"WMI Provider Host (WmiPrvSE)",@"Technical name: WmiPrvSE
Familiar name: WMI Provider Host
Category: Windows System Processes
Belongs to: See purpose; executable ownership requires evidence.

Purpose
Hosts Windows Management Instrumentation providers used to query system information.

Memory interpretation
Use the selected counter and its coverage. Multiple instances or unavailable readings do not establish a fault.

Important notes
A technical name alone does not establish executable authenticity.",@"WmiPrvSE"),
            new GuideEntry(@"Windows System Processes",@"Console Window Host (conhost)",@"Technical name: conhost
Familiar name: Console Window Host
Category: Windows System Processes
Belongs to: See purpose; executable ownership requires evidence.

Purpose
Hosts console windows for Command Prompt, PowerShell and other command-line applications.

Memory interpretation
Use the selected counter and its coverage. Multiple instances or unavailable readings do not establish a fault.

Important notes
A technical name alone does not establish executable authenticity.",@"conhost"),
            new GuideEntry(@"Windows System Processes",@"COM Surrogate (dllhost)",@"Technical name: dllhost
Familiar name: COM Surrogate
Category: Windows System Processes
Belongs to: See purpose; executable ownership requires evidence.

Purpose
Hosts COM components outside their parent app for isolation.

Memory interpretation
Use the selected counter and its coverage. Multiple instances or unavailable readings do not establish a fault.

Important notes
A technical name alone does not establish executable authenticity.",@"dllhost"),
            new GuideEntry(@"Windows System Processes",@"Windows Audio Device Graph Isolation (audiodg)",@"Technical name: audiodg
Familiar name: Windows Audio Device Graph Isolation
Category: Windows System Processes
Belongs to: See purpose; executable ownership requires evidence.

Purpose
Hosts Windows audio processing and audio effects.

Memory interpretation
Use the selected counter and its coverage. Multiple instances or unavailable readings do not establish a fault.

Important notes
A technical name alone does not establish executable authenticity.",@"audiodg"),
            new GuideEntry(@"Windows Services",@"Windows Service Host (svchost)",@"Technical name: svchost
Familiar name: Windows Service Host
Category: Windows Services
Belongs to: Windows services

Purpose
Generic host for one or more Windows services. RAM Trace shows the service display names in the Windows service(s) column.

Memory interpretation
Use the selected counter and its coverage. Multiple instances or unavailable readings do not establish a fault.

Important notes
A technical name alone does not establish executable authenticity.",@"svchost"),
            new GuideEntry(@"Windows Services",@"Windows Service Control Manager (services)",@"Technical name: services
Familiar name: Windows Service Control Manager
Category: Windows Services
Belongs to: See purpose; executable ownership requires evidence.

Purpose
Starts, stops and manages Windows services.

Memory interpretation
Use the selected counter and its coverage. Multiple instances or unavailable readings do not establish a fault.

Important notes
A technical name alone does not establish executable authenticity.",@"services"),
            new GuideEntry(@"Windows Services",@"Print Spooler (spoolsv)",@"Technical name: spoolsv
Familiar name: Print Spooler
Category: Windows Services
Belongs to: See purpose; executable ownership requires evidence.

Purpose
Queues and manages Windows print jobs.

Memory interpretation
Use the selected counter and its coverage. Multiple instances or unavailable readings do not establish a fault.

Important notes
A technical name alone does not establish executable authenticity.",@"spoolsv"),
            new GuideEntry(@"Microsoft Applications",@"Microsoft Edge WebView2 (msedgewebview2)",@"Technical name: msedgewebview2
Familiar name: Microsoft Edge WebView2
Category: Microsoft Applications
Belongs to: See purpose; executable ownership requires evidence.

Purpose
Embedded web-rendering engine used inside many Windows apps. Several WebView2 processes can be normal.

Memory interpretation
Use the selected counter and its coverage. Multiple instances or unavailable readings do not establish a fault.

Important notes
A technical name alone does not establish executable authenticity.",@"msedgewebview2"),
            new GuideEntry(@"Microsoft Applications",@"Microsoft Office Click-to-Run (OfficeClickToRun)",@"Technical name: OfficeClickToRun
Familiar name: Microsoft Office Click-to-Run
Category: Microsoft Applications
Belongs to: See purpose; executable ownership requires evidence.

Purpose
Manages Microsoft 365/Office updates, repair and installation.

Memory interpretation
Use the selected counter and its coverage. Multiple instances or unavailable readings do not establish a fault.

Important notes
A technical name alone does not establish executable authenticity.",@"OfficeClickToRun"),
            new GuideEntry(@"Microsoft Applications",@"Microsoft OneDrive (OneDrive)",@"Technical name: OneDrive
Familiar name: Microsoft OneDrive
Category: Microsoft Applications
Belongs to: See purpose; executable ownership requires evidence.

Purpose
Synchronises files with OneDrive cloud storage.

Memory interpretation
Use the selected counter and its coverage. Multiple instances or unavailable readings do not establish a fault.

Important notes
A technical name alone does not establish executable authenticity.",@"OneDrive"),
            new GuideEntry(@"Microsoft Applications",@"PowerToys Run (PowerToys.Run)",@"Technical name: PowerToys.Run
Familiar name: PowerToys Run
Category: Microsoft Applications
Belongs to: See purpose; executable ownership requires evidence.

Purpose
Microsoft PowerToys quick launcher/search component.

Memory interpretation
Use the selected counter and its coverage. Multiple instances or unavailable readings do not establish a fault.

Important notes
A technical name alone does not establish executable authenticity.",@"PowerToys.Run"),
            new GuideEntry(@"Microsoft Applications",@"PowerToys Mouse Without Borders (PowerToys.MouseWithoutBorders)",@"Technical name: PowerToys.MouseWithoutBorders
Familiar name: PowerToys Mouse Without Borders
Category: Microsoft Applications
Belongs to: See purpose; executable ownership requires evidence.

Purpose
Allows one keyboard and mouse to control multiple PCs.

Memory interpretation
Use the selected counter and its coverage. Multiple instances or unavailable readings do not establish a fault.

Important notes
A technical name alone does not establish executable authenticity.",@"PowerToys.MouseWithoutBorders"),
            new GuideEntry(@"Microsoft Applications",@"PowerToys Color Picker (PowerToys.ColorPickerUI)",@"Technical name: PowerToys.ColorPickerUI
Familiar name: PowerToys Color Picker
Category: Microsoft Applications
Belongs to: See purpose; executable ownership requires evidence.

Purpose
PowerToys colour picker component.

Memory interpretation
Use the selected counter and its coverage. Multiple instances or unavailable readings do not establish a fault.

Important notes
A technical name alone does not establish executable authenticity.",@"PowerToys.ColorPickerUI"),
            new GuideEntry(@"Microsoft Applications",@"Microsoft Command Palette (Microsoft.CmdPal.UI)",@"Technical name: Microsoft.CmdPal.UI
Familiar name: Microsoft Command Palette
Category: Microsoft Applications
Belongs to: See purpose; executable ownership requires evidence.

Purpose
Command/search launcher interface.

Memory interpretation
Use the selected counter and its coverage. Multiple instances or unavailable readings do not establish a fault.

Important notes
A technical name alone does not establish executable authenticity.",@"Microsoft.CmdPal.UI"),
            new GuideEntry(@"Third-Party Applications",@"Brave Browser (brave)",@"Technical name: brave
Familiar name: Brave Browser
Category: Third-Party Applications
Belongs to: See purpose; executable ownership requires evidence.

Purpose
Browser. Many processes are normal because tabs, extensions, renderers and GPU work are isolated.

Memory interpretation
Use the selected counter and its coverage. Multiple instances or unavailable readings do not establish a fault.

Important notes
A technical name alone does not establish executable authenticity.",@"brave"),
            new GuideEntry(@"Third-Party Applications",@"Dropbox (Dropbox)",@"Technical name: Dropbox
Familiar name: Dropbox
Category: Third-Party Applications
Belongs to: See purpose; executable ownership requires evidence.

Purpose
Synchronises files with Dropbox cloud storage.

Memory interpretation
Use the selected counter and its coverage. Multiple instances or unavailable readings do not establish a fault.

Important notes
A technical name alone does not establish executable authenticity.",@"Dropbox"),
            new GuideEntry(@"Third-Party Applications",@"ShareX (ShareX)",@"Technical name: ShareX
Familiar name: ShareX
Category: Third-Party Applications
Belongs to: See purpose; executable ownership requires evidence.

Purpose
Screenshot and screen-capture utility.

Memory interpretation
Use the selected counter and its coverage. Multiple instances or unavailable readings do not establish a fault.

Important notes
A technical name alone does not establish executable authenticity.",@"ShareX"),
            new GuideEntry(@"Third-Party Applications",@"uBlock DNS (ublockdns)",@"Technical name: ublockdns
Familiar name: uBlock DNS
Category: Third-Party Applications
Belongs to: See purpose; executable ownership requires evidence.

Purpose
Local/background DNS filtering service. Exact provider and rules depend on the installed configuration.

Memory interpretation
Use the selected counter and its coverage. Multiple instances or unavailable readings do not establish a fault.

Important notes
A technical name alone does not establish executable authenticity.",@"ublockdns"),
            new GuideEntry(@"Virtualisation and Virtual Machines",@"Windows Virtual Machine Memory (vmmem)",@"Technical name: vmmem
Familiar name: Windows Virtual Machine Memory
Category: Virtualisation and Virtual Machines
Belongs to: Windows virtualisation / Hyper-V

Purpose
Represents physical RAM allocated to Hyper-V based virtual environments, for example WSL2, Docker Desktop, Windows Sandbox or Android/Google Play virtualisation. vmmem does not by itself identify which one of those products owns all the memory.

Memory interpretation
Use the selected counter and its coverage. Multiple instances or unavailable readings do not establish a fault.

Important notes
A technical name alone does not establish executable authenticity. Related Google Play Games, WSL2, Docker Desktop or Windows Sandbox processes suggest possible sources only, not exact ownership.",@"vmmem"),
            new GuideEntry(@"Virtualisation and Virtual Machines",@"Windows Subsystem for Linux Memory (vmmemWSL)",@"Technical name: vmmemWSL
Familiar name: Windows Subsystem for Linux Memory
Category: Virtualisation and Virtual Machines
Belongs to: WSL2

Purpose
Represents memory used by the WSL2 virtual machine and Linux workloads running inside it.

Memory interpretation
Use the selected counter and its coverage. Multiple instances or unavailable readings do not establish a fault.

Important notes
A technical name alone does not establish executable authenticity.",@"vmmemWSL"),
            new GuideEntry(@"Virtualisation and Virtual Machines",@"Google Play Virtual Machine (crosvm)",@"Technical name: crosvm
Familiar name: Google Play Virtual Machine
Category: Virtualisation and Virtual Machines
Belongs to: Google Play Games / Android virtualisation

Purpose
Virtual-machine monitor used by Google's virtualised Android/ ChromeOS environment. It can use substantial RAM while Google Play Games is running.

Memory interpretation
Use the selected counter and its coverage. Multiple instances or unavailable readings do not establish a fault.

Important notes
A technical name alone does not establish executable authenticity.",@"crosvm"),
            new GuideEntry(@"Security and Protected Processes",@"Local Security Authority (lsass)",@"Technical name: lsass
Familiar name: Local Security Authority
Category: Security and Protected Processes
Belongs to: Windows security

Purpose
Handles security policy, sign-in validation and credentials. This is an essential Windows process and should not be terminated.

Memory interpretation
Use the selected counter and its coverage. Multiple instances or unavailable readings do not establish a fault.

Important notes
A technical name alone does not establish executable authenticity.",@"lsass"),
            new GuideEntry(@"Security and Protected Processes",@"Windows Secure System (Secure System)",@"Technical name: Secure System
Familiar name: Windows Secure System
Category: Security and Protected Processes
Belongs to: Virtualisation-based security

Purpose
Protected Windows process used by security features such as Credential Guard and Memory Integrity.

Memory interpretation
Use the selected counter and its coverage. Multiple instances or unavailable readings do not establish a fault.

Important notes
A technical name alone does not establish executable authenticity.",@"Secure System"),
            new GuideEntry(@"Security and Protected Processes",@"Usermode Font Driver Host (fontdrvhost)",@"Technical name: fontdrvhost
Familiar name: Usermode Font Driver Host
Category: Security and Protected Processes
Belongs to: See purpose; executable ownership requires evidence.

Purpose
Protected host used by Windows font rendering components.

Memory interpretation
Use the selected counter and its coverage. Multiple instances or unavailable readings do not establish a fault.

Important notes
A technical name alone does not establish executable authenticity.",@"fontdrvhost"),
            new GuideEntry(@"Security and Protected Processes",@"McAfee Framework Host (mc-fw-host)",@"Technical name: mc-fw-host
Familiar name: McAfee Framework Host
Category: Security and Protected Processes
Belongs to: McAfee security

Purpose
McAfee framework/security service.

Memory interpretation
Use the selected counter and its coverage. Multiple instances or unavailable readings do not establish a fault.

Important notes
A technical name alone does not establish executable authenticity.",@"mc-fw-host"),
            new GuideEntry(@"Security and Protected Processes",@"McAfee Web View (mc-web-view)",@"Technical name: mc-web-view
Familiar name: McAfee Web View
Category: Security and Protected Processes
Belongs to: McAfee security

Purpose
User-interface or web-rendering component used by McAfee.

Memory interpretation
Use the selected counter and its coverage. Multiple instances or unavailable readings do not establish a fault.

Important notes
A technical name alone does not establish executable authenticity.",@"mc-web-view"),
            new GuideEntry(@"Security and Protected Processes",@"McAfee Neo Host (mc-neo-host)",@"Technical name: mc-neo-host
Familiar name: McAfee Neo Host
Category: Security and Protected Processes
Belongs to: McAfee security

Purpose
Background component of the McAfee security suite.

Memory interpretation
Use the selected counter and its coverage. Multiple instances or unavailable readings do not establish a fault.

Important notes
A technical name alone does not establish executable authenticity.",@"mc-neo-host"),
            new GuideEntry(@"Daily History and Statistics",@"Daily averages and peaks",@"Only complete, executable-identity-verified PWS groups enter new daily process averages and peaks. Unresolved identities are live-only. Prior basename-keyed PWS records and legacy mixed-counter records remain separate. System daily history is independent of the process search and memory-view selector. Daily averages are arithmetic means of valid samples, not elapsed-time-weighted averages. Per-process sampling intervals can vary. Tracked duration is an estimate based on one second per valid system sample; sleep, missed samples and delayed callbacks are not reconstructed. Existing records retain their original meaning.",@""),
            new GuideEntry(@"Diagnostics and Privacy",@"Recording, limits and build identity",@"Diagnostics start ON each launch. The footer button stops or restarts recording. The versioned session folder contains Performance.csv, Events.log, ClassificationAudit.csv, Build-Identity.txt and, on closure, Summary.txt. Session limits and write failures display LIMIT or ERROR. Up to ten recognised sessions are retained. Logs remain local and may contain process names and paths; review before sharing. Stop diagnostics before copying the session folder.",@""),
            new GuideEntry(@"Troubleshooting and Frequently Asked Questions",@"Measurement notes and unavailable readings",@"Windows / system / shared memory:
This label replaces the older ""Shared / mapped / other"" wording. It is a residual, not a separately measured counter. It can include unmeasured private RAM, shared mappings and sampling-time differences.

vmmem possible source:
RAM Trace can look for related Google Play Games, WSL2, Docker Desktop or Windows Sandbox processes. Any match is shown as a POSSIBLE source only. vmmem itself does not reliably identify the exact owner of every byte.

Measurement notes:
Desktop Window Manager, security software and protected Windows components can legitimately show a different figure from a Task Manager row because the tools can group processes differently and Windows can expose shared/protected memory in different ways. RAM Trace continues to use Private Working Set for normal process rows and the whole-system LIVE card as the authoritative total RAM in use.

If PWS cannot be obtained, consult Process Information and select a separate alternative view. Protected or inaccessible processes may legitimately prevent PWS access. No elevation is required or attempted. Clear a search to restore all process groups.",@"")
        };
        }
    }
}
