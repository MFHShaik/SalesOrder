namespace SalesOrders.Models
{
    public static class ProductTypes
    {
        public const string Apparel = "Apparel";
        public const string Parts = "Parts";
        public const string Equipment = "Equipment";
        public const string Motor = "Motor";

        public static readonly IReadOnlyList<string> All = new[] { Apparel, Parts, Equipment, Motor };
    }
}
