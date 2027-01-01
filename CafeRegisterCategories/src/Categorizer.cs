using System;
using System.Linq;

namespace CafeRegisterCategories
{
    internal static class Categorizer
    {
        internal static readonly string[] Order = { "All", "Hot Coffee", "Iced Coffee", "Cold Drinks", "Juices", "Pastries", "Desserts", "Ice Cream", "Milkshakes", "Meals", "Other" };
        internal static string Category(string product, string native)
        {
            product = product ?? "";
            // Native Bakery includes cakes; expose those separately in the register.
            if (product.IndexOf("Cake", StringComparison.OrdinalIgnoreCase) >= 0 && product.IndexOf("Cupcake", StringComparison.OrdinalIgnoreCase) < 0 || product == "Brownie") return "Desserts";
            switch (native)
            {
                case "Coffee": return product.StartsWith("Iced", StringComparison.OrdinalIgnoreCase) ? "Iced Coffee" : "Hot Coffee";
                case "SoftDrink": return "Cold Drinks";
                case "Juice": return "Juices";
                case "Bakery": return "Pastries";
                case "Dessert": return "Desserts";
                case "IceCream": return "Ice Cream";
                case "Milkshake": return "Milkshakes";
                case "Hamburger": case "Pizza": case "Salad": case "Meat": return "Meals";
            }
            if (product.IndexOf("IceCream", StringComparison.OrdinalIgnoreCase) >= 0 || product == "Affogato") return "Ice Cream";
            if (product.IndexOf("Milkshake", StringComparison.OrdinalIgnoreCase) >= 0) return "Milkshakes";
            if (product.StartsWith("Iced", StringComparison.OrdinalIgnoreCase)) return "Iced Coffee";
            if (new[] { "Espresso", "Latte", "Mocha", "Americano", "Cappuccino" }.Any(s => product.IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0)) return "Hot Coffee";
            if (product.EndsWith("Can", StringComparison.OrdinalIgnoreCase)) return "Cold Drinks";
            if (product.IndexOf("Juice", StringComparison.OrdinalIgnoreCase) >= 0 || product == "Lemonade") return "Juices";
            if (new[] { "Donut", "Croissant", "Muffin", "Cupcake" }.Any(s => product.IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0)) return "Pastries";
            if (product.IndexOf("Cake", StringComparison.OrdinalIgnoreCase) >= 0 || product == "Brownie") return "Desserts";
            return "Other";
        }
        internal static bool Matches(string category, string query, string name, string key, string productCategory)
        {
            if (category != "All" && category != productCategory) return false;
            string q = (query ?? "").Trim();
            return q.Length == 0 || (name ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 ||
                (key ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
