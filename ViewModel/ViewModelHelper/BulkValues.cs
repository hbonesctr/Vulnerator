using System;
using System.Collections.Generic;

namespace Vulnerator.ViewModel.ViewModelHelper
{
    /// <summary>What was filled in on a Bulk Process panel. A field left alone is absent (null): it is not changed.</summary>
    public sealed class BulkValues
    {
        private readonly Dictionary<string, object> values = new Dictionary<string, object>();

        /// <summary>The changes in words, for the confirmation.</summary>
        public List<string> Summary { get; } = new List<string>();

        public void Add(string key, object value, string summary)
        {
            values[key] = value;
            Summary.Add(summary);
        }

        public string Text(string key)
        { return values.TryGetValue(key, out object value) ? Convert.ToString(value) : null; }

        public DateTime? Date(string key)
        { return values.TryGetValue(key, out object value) ? value as DateTime? : null; }

        public long? Number(string key)
        { return values.TryGetValue(key, out object value) ? Convert.ToInt64(value) : (long?)null; }
    }
}
