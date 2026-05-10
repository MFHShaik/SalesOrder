namespace SalesOrders.Models
{
    public static class OrderStatus
    {
        public const string Pending = "Pending";
        public const string Shipped = "Shipped";
        public const string Completed = "Completed";
        public const string Cancelled = "Cancelled";

        public static readonly IReadOnlyList<string> All = new[] { Pending, Shipped, Completed, Cancelled };
    }
}
