using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
namespace RamLight
{
    internal static class StateIntegrity
    {
        private static readonly CultureInfo CI = CultureInfo.InvariantCulture;
        public static string Hash(string value) { using (SHA256 sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(value))).Replace("-", ""); }
        public static string[] Lines(string value) { return value.Replace("\r\n", "\n").Split(new char[] {'\n'}, StringSplitOptions.RemoveEmptyEntries); }
        public static string Seal(IEnumerable<string> lines) { string body = string.Join("\n", lines) + "\n"; return body + "CHECKSUM\t" + Hash(body) + "\n"; }
        public static bool ValidState(string content)
        {
            string[] lines = Lines(content); bool modern = lines.Length > 0 && lines[0] == "FORMAT\t3";
            if (modern && (lines.Length < 4 || lines[lines.Length-1] != "CHECKSUM\t" + Hash(string.Join("\n", lines.Take(lines.Length-1)) + "\n"))) return false;
            int dates = 0, systems = 0; HashSet<string> keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase); HashSet<DateTime> days = new HashSet<DateTime>();
            for (int i = modern ? 1 : 0; i < lines.Length - (modern ? 1 : 0); i++)
            {
                string[] p = lines[i].Split('\t'); DateTime d; long n; double sum; ulong min, max;
                if (p[0] == "DATE" && p.Length == 2 && DateTime.TryParseExact(p[1], "yyyy-MM-dd", CI, DateTimeStyles.None, out d)) { dates++; continue; }
                if (p[0] == "SYSTEM" && p.Length == 5 && long.TryParse(p[1], NumberStyles.Integer, CI, out n) && n >= 0 && double.TryParse(p[2], NumberStyles.Float, CI, out sum) && !double.IsNaN(sum) && !double.IsInfinity(sum) && sum >= 0 && ulong.TryParse(p[3], out min) && ulong.TryParse(p[4], out max) && min <= max && (n > 0 || (sum == 0 && min == 0 && max == 0))) { systems++; continue; }
                if (p[0] == (modern ? "PROCESS_PWS" : "PROCESS") && p.Length == 8 && long.TryParse(p[5], NumberStyles.Integer, CI, out n) && n >= 0 && double.TryParse(p[6], NumberStyles.Float, CI, out sum) && !double.IsNaN(sum) && !double.IsInfinity(sum) && sum >= 0 && ulong.TryParse(p[7], out max))
                { try { for (int j = 1; j <= 4; j++) Convert.FromBase64String(p[j]); if (!keys.Add(Encoding.UTF8.GetString(Convert.FromBase64String(p[1])))) return false; } catch { return false; } continue; }
                HistoryRow row; if (modern && p[0] == "PENDING" && TryHistory(string.Join("\t",p.Skip(1)), out row) && days.Add(row.Date)) continue;
                return false;
            }
            return dates == 1 && systems == 1;
        }
        public static bool TryHistory(string line, out HistoryRow row)
        {
            row = null; string[] p = line.Split('\t'); DateTime d; ulong avg, low, peak; long n;
            if (p.Length != 5 || !DateTime.TryParseExact(p[0], "yyyy-MM-dd", CI, DateTimeStyles.None, out d) || !ulong.TryParse(p[1], out avg) || !ulong.TryParse(p[2], out low) || !ulong.TryParse(p[3], out peak) || !long.TryParse(p[4], NumberStyles.Integer, CI, out n) || n <= 0 || low > avg || avg > peak) return false;
            row = new HistoryRow { Date=d, Average=avg, Low=low, Peak=peak, Samples=n }; return true;
        }
        public static string HistoryLine(HistoryRow row) { return row.Date.ToString("yyyy-MM-dd",CI)+"\t"+row.Average.ToString(CI)+"\t"+row.Low.ToString(CI)+"\t"+row.Peak.ToString(CI)+"\t"+row.Samples.ToString(CI); }
        public static bool ValidHistory(string content) { foreach (string line in Lines(content)) { HistoryRow row; if (!TryHistory(line,out row)) return false; } return true; }
        public static string ReadRecoverable(string path, Func<string,bool> validate, out string origin)
        {
            origin=null; Exception failure=null;
            foreach (string candidate in new string[] {path,path+".bak",path+".tmp"})
            { try { string text=File.ReadAllText(candidate,Encoding.UTF8); if (validate(text)) { origin=candidate; return text; } if (candidate != path+".tmp" || failure!=null) failure=new InvalidDataException("Invalid "+Path.GetFileName(candidate)); } catch (FileNotFoundException) {} catch (DirectoryNotFoundException) {} catch (Exception ex) { failure=ex; } }
            if (failure!=null) throw new IOException("No valid recoverable copy of "+Path.GetFileName(path),failure); return null;
        }
        public static void Replace(string path,string content,Func<string,bool> validate)
        {
            if (!validate(content)) throw new InvalidDataException("Replacement validation failed.");
            string temp=path+".tmp",origin; string old=ReadRecoverable(path,validate,out origin);
            if (old==null && File.Exists(temp)) File.Move(temp,path+".rejected-"+Guid.NewGuid().ToString("N"));
            if (old!=null && origin==temp)
            { if (File.Exists(path)) File.Replace(temp,path,path+".rejected-"+Guid.NewGuid().ToString("N")); else File.Move(temp,path); origin=path; }
            using (FileStream fs=new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None)) { byte[] b=new UTF8Encoding(false).GetBytes(content); fs.Write(b,0,b.Length); fs.Flush(true); }
            if (!validate(File.ReadAllText(temp,Encoding.UTF8))) throw new InvalidDataException("Temporary data validation failed.");
            if (File.Exists(path)) File.Replace(temp,path,origin==path?path+".bak":path+".rejected-"+Guid.NewGuid().ToString("N")); else File.Move(temp,path);
        }
        public static string MergeHistory(string existing,IEnumerable<HistoryRow> pending)
        {
            if (!ValidHistory(existing)) throw new InvalidDataException("Invalid history; no rewrite.");
            List<string> lines=Lines(existing).ToList(); HashSet<DateTime> days=new HashSet<DateTime>();
            foreach(string line in lines) { HistoryRow row; TryHistory(line,out row); days.Add(row.Date); }
            foreach(HistoryRow row in pending) if(days.Add(row.Date)) lines.Add(HistoryLine(row));
            return lines.Count==0?string.Empty:string.Join("\n",lines)+"\n";
        }
    }
}
