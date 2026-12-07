using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace RamLight
{
    // Owned by the single sampling worker. No native resources are retained.
    internal sealed class ProcessInstance
    {
        public int Pid;
        public long Creation;
        public string Path = "", PathKey = "";
        public DateTime PathRetryUtc, FailureRetryUtc;
        public PwsFailure CachedFailure;
        public bool Verified { get { return Creation > 0; } }
    }
    internal sealed class ScanCounters
    {
        public int Opens, OpenDenied, NativeQueries, NativeSuccess, NativeFailure, NativeDenied, CachedFailures, Retries, Recoveries;
        public int IdentityReused, InstanceEvictions, PathQueries, PathFailures, MetadataHits, MetadataMisses, MetadataEvictions, ServiceInvalidations;
        public int ServicePages, ServiceError, ServiceRefreshes, InstanceCount, MetadataCount;
        public double NativeMs, FailedNativeMs, CacheMaintenanceMs;
        public bool MeasureTiming;
        public override string ToString()
        {
            return string.Format(CultureInfo.InvariantCulture,
                "OpenAttempts={0}; OpenDenied={1}; EX2Queries={2}; EX2Success={3}; EX2Failures={4}; EX2Denied={5}; CachedFailures={6}; Retries={7}; Recovered={8}; PIDReuse={9}; InstanceEvictions={10}; PathQueries={11}; PathFailures={12}; MetadataHits={13}; MetadataMisses={14}; MetadataEvictions={15}; ServiceInvalidations={16}; ServicePages={17}; ServiceError={18}; InstanceCache={19}; MetadataCache={20}; NativeMs={21:0.0}; FailedNativeMs={22:0.0}; ServiceRefreshes={23}; CacheMaintenanceMs={24:0.0}",
                Opens,OpenDenied,NativeQueries,NativeSuccess,NativeFailure,NativeDenied,CachedFailures,Retries,Recoveries,IdentityReused,InstanceEvictions,PathQueries,PathFailures,MetadataHits,MetadataMisses,MetadataEvictions,ServiceInvalidations,ServicePages,ServiceError,InstanceCount,MetadataCount,NativeMs,FailedNativeMs,ServiceRefreshes,CacheMaintenanceMs);
        }
    }
    internal sealed class ProcessInstanceCache
    {
        private readonly Dictionary<int, ProcessInstance> entries = new Dictionary<int, ProcessInstance>();
        private readonly HashSet<int> seen = new HashSet<int>();
        public int Count { get { return entries.Count; } }
        public void Begin() { seen.Clear(); }
        public ProcessInstance Observe(int pid, long creation, ScanCounters counters)
        {
            ProcessInstance old;
            bool exists = entries.TryGetValue(pid, out old);
            if (creation <= 0)
            {
                // No reliable birth time: do not inherit cached metadata or failure.
                if (exists) { entries.Remove(pid); counters.InstanceEvictions++; }
                return new ProcessInstance { Pid = pid };
            }
            if (exists && old.Creation == creation) { seen.Add(pid); return old; }
            if (exists) counters.IdentityReused++;
            ProcessInstance result = new ProcessInstance { Pid = pid, Creation = creation };
            if (entries.Count < 4096 || exists) { entries[pid] = result; seen.Add(pid); }
            return result;
        }
        public void End(ScanCounters counters)
        {
            List<int> stale = new List<int>();
            foreach (int pid in entries.Keys) if (!seen.Contains(pid)) stale.Add(pid);
            foreach (int pid in stale) { entries.Remove(pid); counters.InstanceEvictions++; }
        }
        public static bool ShouldSkip(ProcessInstance p, DateTime now)
        { return p.Verified && p.CachedFailure == PwsFailure.AccessDenied && now < p.FailureRetryUtc; }
        public static void RecordFailure(ProcessInstance p, PwsFailure failure, DateTime now)
        {
            p.CachedFailure = p.Verified && failure == PwsFailure.AccessDenied ? failure : PwsFailure.None;
            p.FailureRetryUtc = now.AddSeconds(30);
        }
    }
    internal static class MetadataLookupBudget
    {
        internal const int MaximumLookups = 8;
        internal const int SoftMilliseconds = 20;
        internal static bool CanStart(int count,long elapsedTicks)
        { return count>=0 && count<MaximumLookups && elapsedTicks>=0 && elapsedTicks < System.Diagnostics.Stopwatch.Frequency * (SoftMilliseconds / 1000.0); }
    }
    internal sealed class ExecutableMetadataCache
    {
        private sealed class Entry { public ExecutableMetadata Value; public DateTime Expires, Used; }
        private readonly Dictionary<string, Entry> entries = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
        public int Count { get { return entries.Count; } }
        public bool TryGet(string path, DateTime now, out ExecutableMetadata value)
        {
            Entry entry;
            if (entries.TryGetValue(path,out entry) && now < entry.Expires)
            { entry.Used = now; value = entry.Value; return true; }
            value = null; return false;
        }
        public void Put(string path, ExecutableMetadata value, bool success, DateTime now, ScanCounters counters)
        {
            if (string.IsNullOrEmpty(path)) return;
            if (entries.Count >= 512 && !entries.ContainsKey(path))
            {
                string oldest = null; DateTime oldestDate = DateTime.MaxValue;
                foreach (KeyValuePair<string,Entry> item in entries)
                    if (item.Value.Used < oldestDate) { oldest = item.Key; oldestDate = item.Value.Used; }
                if (oldest != null) { entries.Remove(oldest); counters.MetadataEvictions++; }
            }
            entries[path] = new Entry { Value = value, Used = now, Expires = now.AddSeconds(success ? 600 : 30) };
        }
        public void Trim(DateTime now, ScanCounters counters)
        {
            List<string> stale = new List<string>();
            foreach (KeyValuePair<string,Entry> item in entries) if (item.Value.Expires <= now) stale.Add(item.Key);
            foreach (string key in stale) { entries.Remove(key); counters.MetadataEvictions++; }
        }
    }
    internal static class ProcessGroupIdentity
    {
        public static string PathKey(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return "";
            using (SHA256 sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(path.ToUpperInvariant()))).Replace("-", "");
        }
        public static string Key(string name, string pathKey, string serviceText)
        {
            if (string.IsNullOrEmpty(pathKey)) return "pws3:unknown:" + name;
            return "pws3:path:" + pathKey + (string.IsNullOrEmpty(serviceText) ? "" : "|svc:" + serviceText);
        }
        public static bool CanUseServiceMapping(long creation, DateTime mappingStartUtc)
        { return creation > 0 && mappingStartUtc != DateTime.MinValue && creation <= mappingStartUtc.ToFileTimeUtc(); }
    }
}
