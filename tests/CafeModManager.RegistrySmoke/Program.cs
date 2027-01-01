using System;
using System.Linq;
using CafeModManager;

internal static class Program
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
    private static void Main()
    {
        bool delivery = true, placement = false;
        int closeCount = 0;
        SettingsRegistry.RegisterPage("delivery", "Delivery", "7", () => delivery = true, () => closeCount++);
        SettingsRegistry.AddToggle("delivery", "Delivery", "Redirect", "Test", () => delivery, v => delivery = v, () => true);
        SettingsRegistry.AddStatus("delivery", "Delivery", "Anchor", () => "native");
        SettingsRegistry.RegisterPage("placement", "Placement", "2", () => placement = false, null);
        SettingsRegistry.AddToggle("placement", "Placement", "Allow overlap", "Test", () => placement, v => placement = v, () => true);
        var pages = SettingsRegistry.Pages();
        Check(pages.Length == 2 && pages[0].Title == "Delivery", "Two independent sorted pages");
        pages[1].Rows[0].Set(true);
        pages[0].Rows[0].Set(false);
        pages[0].RestoreDefaults();
        Check(delivery && placement, "Restore affects only selected mod");
        pages[0].OnClose();
        Check(closeCount == 1 && pages[0].Rows[1].Status() == "native", "Callbacks work");
        SettingsRegistry.RegisterPage("placement", "Placement", "new version", null, null);
        Check(SettingsRegistry.Pages().Length == 2 && SettingsRegistry.Pages()[1].Rows.Count == 0, "Same ID replaces page rather than duplicating");
        SettingsRegistry.UnregisterPage("placement");
        Check(SettingsRegistry.RegisteredIds().SequenceEqual(new[] { "delivery" }), "Unregister");
        SettingsRegistry.UnregisterPage("delivery");
        Check(SettingsRegistry.RegisteredIds().Length == 0, "Manager supports no installed providers");
        Console.WriteLine("Provider registry smoke tests passed.");
    }
}
