using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalesOrders.Models;
using SalesOrders.Services;
using System.Linq;
using System.Threading.Tasks;

namespace SalesOrders.Controllers
{
    public class OrdersProductController : Controller
    {
        private readonly ApplicationDbContext context;

        public OrdersProductController(ApplicationDbContext context)
        {
            this.context = context;
        }

        public async Task<IActionResult> Index()
        {
            var orderProducts = await context.OrdersProducts
                .Include(op => op.Product)
                .Select(op => new OrdersProductDto
                {
                    OrderId = op.OrderId,
                    ProductId = op.ProductId,
                    ProductName = op.Product.Name,
                    Quantity = op.Quantity,
                    SalesPrice = op.Product.SalesPrice
                })
                .ToListAsync();

            return View(orderProducts);
        }

        [HttpGet]
        public async Task<IActionResult> AddProductsToOrder(int orderId)
        {
            if (orderId == 0)
                return BadRequest("Invalid order ID.");

            var order = await context.Orders.FindAsync(orderId);
            if (order == null)
                return NotFound("Order not found.");

            var productDtos = await context.Products
                .Select(p => new ProductDto
                {
                    Id = p.Id,
                    Name = p.Name,
                    SalesPrice = p.SalesPrice,
                    StockQuantity = p.StockQuantity
                })
                .ToListAsync();

            ViewBag.OrderId = orderId;
            return View(productDtos);
        }

        [HttpPost]
        public async Task<IActionResult> AddProductsToOrder(int orderId, int[] productIds, int[] quantities)
        {
            if (productIds.Length != quantities.Length)
                return BadRequest("Product IDs and quantities do not match.");

            using var transaction = await context.Database.BeginTransactionAsync();
            try
            {
                for (int i = 0; i < productIds.Length; i++)
                {
                    int productId = productIds[i];
                    int quantity = quantities[i];

                    if (quantity <= 0) continue;

                    var product = await context.Products.FirstOrDefaultAsync(p => p.Id == productId);
                    if (product == null)
                        return BadRequest($"Product with ID {productId} not found.");

                    if (product.StockQuantity < quantity)
                        return BadRequest($"Not enough stock for {product.Name}. Available: {product.StockQuantity}, requested: {quantity}.");

                    product.StockQuantity -= quantity;

                    var existing = await context.OrdersProducts
                        .FirstOrDefaultAsync(op => op.OrderId == orderId && op.ProductId == productId);

                    if (existing != null)
                        existing.Quantity += quantity;
                    else
                        await context.OrdersProducts.AddAsync(new OrdersProduct
                        {
                            OrderId = orderId,
                            ProductId = productId,
                            Quantity = quantity
                        });
                }

                await context.SaveChangesAsync();

                // Recalculate order total
                var totalAmount = await context.OrdersProducts
                    .Where(op => op.OrderId == orderId)
                    .Join(context.Products, op => op.ProductId, p => p.Id,
                        (op, p) => op.Quantity * p.SalesPrice)
                    .SumAsync();

                var order = await context.Orders.FindAsync(orderId);
                if (order != null)
                    order.TotalAmount = totalAmount;

                await context.SaveChangesAsync();
                await transaction.CommitAsync();
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }

            TempData["SuccessMessage"] = "Products added to order successfully!";
            return RedirectToAction("Index", "Orders");
        }
    }
}
