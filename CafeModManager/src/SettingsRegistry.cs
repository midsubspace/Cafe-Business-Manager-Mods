using System;
using System.Collections.Generic;
using System.Linq;

namespace CafeModManager
{
    // Public ABI v1. Only standard .NET types cross the provider boundary.
    // A mod may register through reflection or reference this assembly with
    // Private=false; the manager never references any individual mod.
    public static class SettingsRegistry
    {
        public const int ApiVersion = 1;
        private static readonly Dictionary<string, SettingsPage> pages =
            new Dictionary<string, SettingsPage>(StringComparer.Ordinal);

        public static void RegisterPage(string id, string title, string version, Action restoreDefaults, Action onClose)
        {
            if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(title)) throw new ArgumentException("Page id and title required.");
            pages[id] = new SettingsPage { Id = id, Title = title, Version = version ?? "", RestoreDefaults = restoreDefaults, OnClose = onClose };
        }

        public static void AddToggle(string id, string section, string label, string description,
            Func<bool> get, Action<bool> set, Func<bool> available)
        {
            if (get == null || set == null) throw new ArgumentNullException("Toggle callbacks");
            Page(id).Rows.Add(new Row { Kind = RowKind.Toggle, Section = section, Label = label, Detail = description, Get = get, Set = set, Available = available });
        }

        public static void AddAction(string id, string section, string label, string description,
            Action execute, Func<bool> available)
        {
            if (execute == null) throw new ArgumentNullException(nameof(execute));
            Page(id).Rows.Add(new Row { Kind = RowKind.Action, Section = section, Label = label, Detail = description, Execute = execute, Available = available });
        }

        public static void AddStatus(string id, string section, string label, Func<string> text)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            Page(id).Rows.Add(new Row { Kind = RowKind.Status, Section = section, Label = label, Status = text });
        }

        public static void AddNote(string id, string section, string text)
        {
            Page(id).Rows.Add(new Row { Kind = RowKind.Note, Section = section, Detail = text });
        }

        public static void UnregisterPage(string id) { pages.Remove(id); }
        public static string[] RegisteredIds() => pages.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray();
        internal static SettingsPage[] Pages() => pages.Values.OrderBy(p => p.Title, StringComparer.OrdinalIgnoreCase).ThenBy(p => p.Id, StringComparer.Ordinal).ToArray();
        private static SettingsPage Page(string id)
        {
            SettingsPage page;
            if (!pages.TryGetValue(id, out page)) throw new InvalidOperationException("Register the page before adding settings: " + id);
            return page;
        }
    }

    internal enum RowKind { Toggle, Action, Status, Note }
    internal sealed class Row
    {
        internal RowKind Kind;
        internal string Section, Label, Detail;
        internal Func<bool> Get, Available;
        internal Action<bool> Set;
        internal Func<string> Status;
        internal Action Execute;
    }
    internal sealed class SettingsPage
    {
        internal string Id, Title, Version;
        internal Action RestoreDefaults, OnClose;
        internal readonly List<Row> Rows = new List<Row>();
    }
}
