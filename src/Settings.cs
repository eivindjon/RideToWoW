using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace RideToWoW
{
    internal sealed class Settings
    {
        private static readonly string DirectoryName = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RideToWoW");
        private static readonly string FileName = Path.Combine(DirectoryName, "settings.ini");
        private const string KeyboardBindingVersion = "2";
        internal string GameNames = "Wow, WowClassic, WowForever, WowClassicT, WowClassicB, WowT, WowB";
        internal readonly Dictionary<string, string> Keys = new Dictionary<string, string>();
        private readonly Dictionary<string, KeyBinding> bindings = new Dictionary<string, KeyBinding>();
        internal string LoadWarning;

        internal string KeyText(BindingRow row, bool layer)
        {
            string value;
            if (Keys.TryGetValue(KeyName(row, layer), out value)) return value;
            return layer ? row.Layer ?? KeyText(row, false) : row.Normal;
        }

        internal KeyBinding Binding(BindingRow row, bool layer)
        {
            return bindings[KeyName(row, layer)];
        }

        internal static string KeyName(BindingRow row, bool layer) { return (layer ? "Layer." : "Key.") + row.Button; }

        internal Settings Copy()
        {
            var copy = new Settings { GameNames = GameNames };
            foreach (var binding in Keys) copy.Keys.Add(binding.Key, binding.Value);
            return copy;
        }

        private void Compile()
        {
            foreach (var row in KeyboardOutput.Rows)
                foreach (bool layer in new[] { false, true })
                    bindings[KeyName(row, layer)] = KeyBinding.Parse(KeyText(row, layer));
        }

        internal static Settings Load()
        {
            var settings = new Settings();
            try
            {
                if (File.Exists(FileName))
                {
                    bool current = false;
                    bool cleared = false;
                    foreach (string line in File.ReadLines(FileName))
                    {
                        int split = line.IndexOf('=');
                        if (split <= 0) continue;
                        string key = line.Substring(0, split), value = line.Substring(split + 1);
                        switch (key)
                        {
                            case "BindingVersion": current = value == KeyboardBindingVersion; break;
                            case "GameNames": settings.GameNames = value; break;
                            default:
                                if (!key.StartsWith("Key.", StringComparison.Ordinal) &&
                                    !key.StartsWith("Layer.", StringComparison.Ordinal)) break;
                                try { KeyBinding.Parse(value); }
                                catch (FormatException) { value = ""; cleared = true; }
                                settings.Keys[key] = value;
                                break;
                        }
                    }
                    if (!current)
                    {
                        foreach (var name in new[] { "Key.Left", "Key.Right", "Layer.Left", "Layer.Right" })
                        {
                            string value;
                            if (settings.Keys.TryGetValue(name, out value) &&
                                (string.Equals(value.Trim(), "Q", StringComparison.OrdinalIgnoreCase) ||
                                 string.Equals(value.Trim(), "E", StringComparison.OrdinalIgnoreCase)))
                                settings.Keys.Remove(name);
                        }
                    }
                    if (cleared) settings.LoadWarning = "Unsupported old bindings were cleared. Use the button map to rebind them.";
                    settings.ProcessNames();
                }
                settings.Compile();
                return settings;
            }
            catch (Exception error)
            {
                settings = new Settings { LoadWarning = "Using default settings. " + error.Message };
                settings.Compile();
                return settings;
            }
        }

        internal HashSet<string> ProcessNames()
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string raw in GameNames.Split(','))
            {
                string name = raw.Trim();
                if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) name = name.Substring(0, name.Length - 4);
                if (name.Length != 0)
                {
                    if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                        throw new FormatException("Use comma-separated process names.");
                    names.Add(name);
                }
            }
            if (names.Count == 0) throw new FormatException("Enter at least one game process name.");
            return names;
        }

        internal void Save()
        {
            Compile();
            ProcessNames();
            Directory.CreateDirectory(DirectoryName);
            var lines = new[] { "BindingVersion=" + KeyboardBindingVersion, "GameNames=" + GameNames };
            string staged = FileName + ".tmp";
            File.WriteAllLines(staged, lines.Concat(Keys.Select(pair => pair.Key + "=" + pair.Value)));
            if (File.Exists(FileName)) File.Replace(staged, FileName, null);
            else File.Move(staged, FileName);
        }
    }
}
