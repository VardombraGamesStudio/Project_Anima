using System;
using System.Collections.Generic;

namespace AnimaTools
{
    /// <summary>One answer from Windows, as names and values.</summary>
    class Row
    {
        readonly Dictionary<string, object> values;
        public Row(Dictionary<string, object> values) { this.values = values; }
        public object this[string name] { get { object v; return values.TryGetValue(name, out v) ? v : null; } }
        public string Text(string name) { var v = this[name]; return v == null ? "" : Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture); }
        public bool Has(string name) { return this[name] != null; }
        public double Number(string name) { var v = this[name]; return v == null ? 0 : Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture); }
        public DateTime? Date(string name) { return this[name] as DateTime?; }
        public string[] Words(string name) { return this[name] as string[] ?? new string[0]; }
    }

    /// <summary>One record from Windows' own lists of problems. Only the parts that get used. Never more than Most at once.</summary>
    class Record { public const int Most = 2000; public DateTime When; public int Id; public string[] Values = new string[0]; }
}
