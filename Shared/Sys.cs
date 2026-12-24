using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Text;
using System.Text.RegularExpressions;

namespace AnimaTools
{
    /// <summary>
    /// The questions this app asks Windows. Both programs use these: the app itself, and the small one that looks deeper.
    /// It's all reading. Nothing here can change a setting or a file.
    /// </summary>
    static class Sys
    {
        static readonly EnumerationOptions Patience = new EnumerationOptions { Timeout = TimeSpan.FromSeconds(30), ReturnImmediately = true, Rewindable = false };

        /// <summary>Asks Windows' management service (WMI). Only the named fields are asked for.</summary>
        public static List<Row> Ask(string what, string fields, string where, string space)
        {
            using (var search = new ManagementObjectSearcher(new ManagementScope(space), new SelectQuery("SELECT " + fields + " FROM " + what + (where == null ? "" : " WHERE " + where)), Patience))
            using (var found = search.Get())
                return found.Cast<ManagementObject>().Select(ToRow).ToList();
        }

        /// <summary>
        /// The wear and error counters that belong to each drive. Windows only answers this as admin. A counter the drive doesn't
        /// share is left out, so it can't look like a 0. State is "none" if a drive has no counters, or "denied" or "failed".
        /// </summary>
        public static List<Row> DriveCounters()
        {
            var rows = new List<Row>();
            using (var search = new ManagementObjectSearcher(new ManagementScope(@"root\Microsoft\Windows\Storage"), new SelectQuery("SELECT * FROM MSFT_PhysicalDisk"), Patience))
            using (var disks = search.Get())
                foreach (ManagementObject disk in disks)
                    using (disk)
                    {
                        var values = new Dictionary<string, object> { { "Name", disk["FriendlyName"] }, { "State", "none" } };
                        try
                        {
                            using (var counters = disk.GetRelated("MSFT_StorageReliabilityCounter"))
                                foreach (ManagementObject counter in counters)
                                    using (counter)
                                    {
                                        values["State"] = "ok";
                                        foreach (var field in new[] { "Wear", "Temperature", "TemperatureMax", "PowerOnHours", "ReadErrorsUncorrected", "WriteErrorsUncorrected" })
                                            try { values[field] = counter[field]; } catch (ManagementException) { }
                                    }
                        }
                        catch (Exception problem) { values["State"] = Denied(problem) ? "denied" : "failed"; }
                        rows.Add(new Row(values));
                    }
            return rows;
        }

        /// <summary>True if Windows said no, instead of something going wrong.</summary>
        public static bool Denied(Exception problem)
        {
            var management = problem as ManagementException;
            return problem is UnauthorizedAccessException || management != null && management.ErrorCode == ManagementStatus.AccessDenied;
        }

        static Row ToRow(ManagementObject found)
        {
            var values = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            using (found)
                foreach (PropertyData field in found.Properties)
                    values[field.Name] = field.Type == CimType.DateTime ? Date(field.Value as string) : field.Value;
            return new Row(values);
        }

        /// <summary>Windows writes dates like 20190128000000.000000+000. Without a time it's just a day, so the time zone must not move it.</summary>
        public static object Date(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            DateTime day;
            if (Regex.IsMatch(text, @"^\d{8}000000\.000000") && DateTime.TryParseExact(text.Substring(0, 8), "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out day)) return day;
            try { return ManagementDateTimeConverter.ToDateTime(text); } catch { return null; }
        }

        /// <summary>Runs one of Windows' own programs from its System32 folder and gives back what it said.</summary>
        public static string Run(string program, string arguments, int seconds)
        {
            var start = new ProcessStartInfo
            {
                FileName = Path.Combine(Environment.SystemDirectory, program), Arguments = arguments, WorkingDirectory = Environment.SystemDirectory,
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
            };
            try { start.StandardOutputEncoding = Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.OEMCodePage); } catch { }
            using (var process = Process.Start(start))
            {
                var said = process.StandardOutput.ReadToEndAsync();
                var ignored = process.StandardError.ReadToEndAsync();
                if (!process.WaitForExit(seconds * 1000))
                {
                    try { process.Kill(); } catch { }
                    throw new TimeoutException();
                }
                return said.Wait(5000) ? said.Result : "";
            }
        }

        /// <summary>Records of the last days, newest first, up to Record.Most. No such list or no records means an empty list.</summary>
        public static List<Record> Records(string list, string source, int[] ids, int[] levels, int days, string field = null)
        {
            var tests = new List<string> { "Provider[@Name='" + source + "']" };
            if (ids != null) tests.Add("(" + string.Join(" or ", ids.Select(i => "EventID=" + i)) + ")");
            if (levels != null) tests.Add("(" + string.Join(" or ", levels.Select(l => "Level=" + l)) + ")");
            tests.Add("TimeCreated[timediff(@SystemTime) <= " + (long)days * 86400000 + "]");
            var records = new List<Record>();
            try
            {
                using (var reader = new EventLogReader(new EventLogQuery(list, PathType.LogName, "*[System[" + string.Join(" and ", tests) + "]]") { ReverseDirection = true }))
                    for (var found = reader.ReadEvent(); found != null && records.Count < Record.Most; found = reader.ReadEvent())
                        using (found)
                            records.Add(new Record
                            {
                                When = found.TimeCreated ?? DateTime.Now, Id = found.Id,
                                Values = field == null ? found.Properties.Select(p => Convert.ToString(p.Value, CultureInfo.InvariantCulture)).ToArray() : new[] { Field(found.ToXml(), field) }
                            });
            }
            catch (EventLogNotFoundException) { }
            return records;
        }

        static string Field(string xml, string name)
        {
            var found = Regex.Match(xml, "<Data Name=['\"]" + name + "['\"]>([^<]*)</Data>");
            return found.Success ? found.Groups[1].Value : "";
        }
    }
}
