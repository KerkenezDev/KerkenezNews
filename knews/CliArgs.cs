using System;
using System.Collections.Generic;

namespace KerkenezNews.Cli
{
    internal sealed class ParsedCliArgs
    {
        public bool Json { get; set; }
        public bool Help { get; set; }
        public bool Version { get; set; }
        public bool Skill { get; set; }
        public string? DataDir { get; set; }
        public List<string> Positionals { get; } = new List<string>();
        public Dictionary<string, List<string?>> Options { get; } = new Dictionary<string, List<string?>>(StringComparer.OrdinalIgnoreCase);

        public bool HasFlag(string name) => Options.ContainsKey(name);

        public string? GetOption(string name)
        {
            if (Options.TryGetValue(name, out var list) && list.Count > 0)
            {
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    if (list[i] != null) return list[i];
                }
            }
            return null;
        }

        public int? GetIntOption(string name)
        {
            string? raw = GetOption(name);
            return int.TryParse(raw, out int val) ? val : null;
        }
    }

    internal static class CliArgsParser
    {
        private static readonly HashSet<string> ValueOptions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "data-dir", "count", "max-age", "mode", "timeout", "limit", "sort", "feed", "category",
            "name", "signal", "endpoint", "model", "backend", "llama-idle-seconds"
        };

        public static ParsedCliArgs Parse(string[] args, out string? error)
        {
            error = null;
            var parsed = new ParsedCliArgs();
            if (args == null) return parsed;

            bool endOfFlags = false;
            for (int i = 0; i < args.Length; i++)
            {
                string arg = args[i];
                if (endOfFlags)
                {
                    parsed.Positionals.Add(arg);
                    continue;
                }

                if (arg == "--")
                {
                    endOfFlags = true;
                    continue;
                }

                if (arg == "-h" || arg.Equals("--help", StringComparison.OrdinalIgnoreCase))
                {
                    parsed.Help = true;
                    continue;
                }

                if (arg == "-v" || arg.Equals("--version", StringComparison.OrdinalIgnoreCase))
                {
                    parsed.Version = true;
                    continue;
                }

                if (arg.Equals("--skill", StringComparison.OrdinalIgnoreCase))
                {
                    parsed.Skill = true;
                    continue;
                }

                if (arg.Equals("--json", StringComparison.OrdinalIgnoreCase))
                {
                    parsed.Json = true;
                    continue;
                }

                if (arg.StartsWith("--", StringComparison.Ordinal))
                {
                    string body = arg.Substring(2);
                    string key;
                    string? inlineVal = null;
                    int eqIdx = body.IndexOf('=');
                    if (eqIdx > 0)
                    {
                        key = body.Substring(0, eqIdx);
                        inlineVal = body.Substring(eqIdx + 1);
                    }
                    else
                    {
                        key = body;
                    }

                    if (key.Equals("data-dir", StringComparison.OrdinalIgnoreCase))
                    {
                        if (inlineVal != null)
                        {
                            parsed.DataDir = inlineVal;
                        }
                        else if (i + 1 < args.Length)
                        {
                            parsed.DataDir = args[++i];
                        }
                        else
                        {
                            error = "Missing value for --data-dir.";
                            return parsed;
                        }
                        continue;
                    }

                    if (!parsed.Options.TryGetValue(key, out var values))
                    {
                        values = new List<string?>();
                        parsed.Options[key] = values;
                    }

                    if (inlineVal != null)
                    {
                        values.Add(inlineVal);
                    }
                    else if (ValueOptions.Contains(key))
                    {
                        if (i + 1 >= args.Length)
                        {
                            error = $"Missing value for --{key}.";
                            return parsed;
                        }
                        values.Add(args[++i]);
                    }
                    else
                    {
                        values.Add(null);
                    }
                    continue;
                }

                parsed.Positionals.Add(arg);
            }

            return parsed;
        }
    }
}
