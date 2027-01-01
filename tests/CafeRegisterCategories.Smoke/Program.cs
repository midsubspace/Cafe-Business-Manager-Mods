using System;
using CafeRegisterCategories;
class Program
{
    static void Check(bool ok, string name) { if (!ok) throw new Exception(name); Console.WriteLine("PASS "+name); }
    static void Main()
    {
        foreach(var test in new[] { ("Americano","Coffee","Hot Coffee"), ("IcedLatte","Coffee","Iced Coffee"), ("Cola","SoftDrink","Cold Drinks"), ("Orange","Juice","Juices"), ("Croissant","Bakery","Pastries"), ("Brownie","Dessert","Desserts"), ("Vanilla","IceCream","Ice Cream"), ("Strawberry","Milkshake","Milkshakes"), ("Burger","Hamburger","Meals"), ("Pizza","Pizza","Meals"), ("Unknown",null,"Other"), ("IcedMocha",null,"Iced Coffee") })
            Check(Categorizer.Category(test.Item1,test.Item2)==test.Item3,test.Item1);
        Check(Categorizer.Category("ChocolateCake","Bakery")=="Desserts","cake split from bakery");
        Check(Categorizer.Category("Cupcake","Bakery")=="Pastries","cupcake remains pastry");
        Check(Categorizer.Matches("All","","Unknown","Unknown","Other"),"All includes unknowns");
        Check(Categorizer.Matches("Hot Coffee"," latte ","Caffè Latte","Latte","Hot Coffee"),"case/whitespace search");
        Check(!Categorizer.Matches("Iced Coffee","latte","Latte","Latte","Hot Coffee"),"category and search");
        Check(Categorizer.Matches("All","latte","Localized product","IcedLatte","Iced Coffee"),"canonical key fallback");
        Check(!Categorizer.Matches("All","mocha","Cola","Cola","Cold Drinks"),"no match");
    }
}
