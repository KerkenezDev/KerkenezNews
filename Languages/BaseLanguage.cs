using System;
using System.Collections.Generic;

namespace KerkenezNews.Languages
{
    public abstract class BaseLanguage : ILanguage
    {
        public abstract string Code { get; }
        public abstract string Name { get; }

        protected readonly Dictionary<string, string> Strings = new(StringComparer.OrdinalIgnoreCase);

        public string GetString(string key)
        {
            if (string.IsNullOrEmpty(key)) return string.Empty;
            return Strings.TryGetValue(key, out var val) ? val : key;
        }

        public bool HasString(string key)
        {
            return !string.IsNullOrEmpty(key) && Strings.ContainsKey(key);
        }

        public IReadOnlyDictionary<string, string> AllStrings => Strings;
    }
}
