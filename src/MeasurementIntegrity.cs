using System;
namespace RamLight
{
    internal enum MemoryBasis { Unavailable, PrivateWorkingSet, PrivateBytes, WorkingSet }
    internal enum PwsFailure { None, Unsupported, AccessDenied, ProcessUnavailable, NativeFailure, InvalidValue }
    internal struct ProcessMemoryReading
    {
        public MemoryBasis Basis; public ulong Bytes; public PwsFailure Failure;
        public ulong? PrivateCommit, ResidentSet;
        public ProcessMemoryReading(MemoryBasis basis, ulong bytes, PwsFailure failure) { Basis = basis; Bytes = bytes; Failure = failure; PrivateCommit = basis == MemoryBasis.PrivateBytes ? (ulong?)bytes : null; ResidentSet = basis == MemoryBasis.WorkingSet ? (ulong?)bytes : null; }
    }
    internal static class MeasurementIntegrity
    {
        public static ulong Add(ulong a, ulong b) { return ulong.MaxValue - a < b ? ulong.MaxValue : a + b; }
        public static bool Multiply(ulong a, ulong b, out ulong value) { value = 0; if (b == 0 || a > ulong.MaxValue / b) return false; value = a * b; return true; }
        public static void AddReading(ProcessGroupSample group, ProcessMemoryReading reading, bool eligible)
        {
            group.InstanceCount++;
            if(reading.PrivateCommit.HasValue) { group.CommitCount++; group.CommitBytes=Add(group.CommitBytes,reading.PrivateCommit.Value); }
            if(reading.ResidentSet.HasValue) { group.ResidentCount++; group.ResidentBytes=Add(group.ResidentBytes,reading.ResidentSet.Value); }
            if(reading.Failure!=PwsFailure.None) { group.PwsFailures[(int)reading.Failure]++; }
            switch (reading.Basis)
            {
                case MemoryBasis.PrivateWorkingSet:
                    group.PwsCount++; group.LiveBytes = Add(group.LiveBytes, reading.Bytes);
                    if (eligible) { group.AccountingInstanceCount++; group.AccountingPrivateBytes = Add(group.AccountingPrivateBytes, reading.Bytes); } break;
                case MemoryBasis.PrivateBytes: group.PrivateBytesCount++; group.FallbackPrivateBytes = Add(group.FallbackPrivateBytes, reading.Bytes); break;
                case MemoryBasis.WorkingSet: group.WorkingSetCount++; group.FallbackWorkingSet = Add(group.FallbackWorkingSet, reading.Bytes); break;
                default: group.UnavailableCount++; break;
            }
        }
        public static bool AddCompleteSample(AggregateStat stat, ProcessGroupSample group)
        {
            if (group.PwsCount == 0 || group.PwsCount != group.InstanceCount) return false;
            stat.Samples++; stat.SumBytes += group.LiveBytes; if (group.LiveBytes > stat.PeakBytes) stat.PeakBytes = group.LiveBytes; return true;
        }
    }
    internal sealed class AccountingQuality
    {
        public bool SystemValid, KernelValid;
        public ulong Live, RawProcess, RawKernel, RawPaged, RawNonPaged, Process, Kernel, Residual;
        public int Seen, Pws, PrivateBytes, WorkingSet, Unavailable, CompleteGroups, PartialGroups, NoPwsGroups;
        public readonly int[] Failures = new int[6];
        public DateTime ProcessStartedUtc, ProcessCompletedUtc, SystemUtc, CalculatedUtc;
        public bool Adjusted { get { return SystemValid && (RawProcess != Process || (KernelValid && RawKernel != Kernel)); } }
        public static AccountingQuality Calculate(MemorySnapshot mem, ulong raw)
        {
            AccountingQuality q = new AccountingQuality { RawProcess = raw, RawKernel = mem.KernelTotal, RawPaged = mem.KernelPaged, RawNonPaged = mem.KernelNonPaged, SystemValid = mem.PhysicalValid && mem.AvailablePhysical <= mem.TotalPhysical && mem.TotalPhysical > 0, KernelValid = mem.KernelValid, SystemUtc = mem.TimestampUtc };
            if (!q.SystemValid) return q;
            q.Live = mem.TotalPhysical - mem.AvailablePhysical; q.Process = Math.Min(raw, q.Live);
            q.Kernel = q.KernelValid ? Math.Min(q.RawKernel, q.Live - q.Process) : 0; q.Residual = q.Live - q.Process - q.Kernel; return q;
        }
        public string Status(DateTime now, int intervalMs)
        {
            if (!SystemValid || ProcessCompletedUtc == DateTime.MinValue) return "Measurement unavailable";
            double age = (now - ProcessCompletedUtc).TotalSeconds;
            if (age < 0 || age > Math.Max(3, intervalMs / 1000.0 * 2 + 1)) return "Stale snapshot";
            if (Adjusted) return "Adjusted accounting";
            if (!KernelValid || Pws < Seen) return "Partial coverage";
            return "Normal";
        }
    }
}
