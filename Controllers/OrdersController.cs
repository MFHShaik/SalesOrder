using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SalesOrders.Models;
using SalesOrders.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace SalesOrders.Controllers
{
    public class OrdersController : Controller
    {
        private readonly ApplicationDbContext context;

        public OrdersController(ApplicationDbContext context)
        {
            this.context = context;
        }

        public async Task<IActionResult> Index(string searchTerm, int page = 1)
        {
            const int pageSize = 10;
            ViewData["CurrentFilter"] = searchTerm;

            var query = context.Orders.AsQueryable();

            if (!string.IsNullOrEmpty(searchTerm))
            {
                var termLower = searchTerm.ToLower();
                if (int.TryParse(searchTerm, out int searchId))
                    query = query.Where(o =>
                        o.Id == searchId ||
                        o.CustomerName.ToLower().Contains(termLower) ||
                        o.Status.ToLower().Contains(termLower));
                else
                    query = query.Where(o =>
                        o.CustomerName.ToLower().Contains(termLower) ||
                        o.Status.ToLower().Contains(termLower));
            }

            var totalCount = await query.CountAsync();
            var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
            page = Math.Max(1, Math.Min(page, totalPages));

            var orders = await query
                .OrderByDescending(o => o.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(order => new OrdersDto
                {
                    Id = order.Id,
                    CustomerName = order.CustomerName ?? "Unknown Customer",
                    OrderDate = order.OrderDate,
                    Status = order.Status ?? OrderStatus.Pending,
                    TotalAmount = order.TotalAmount
                })
                .ToListAsync();

            ViewData["TotalPages"] = totalPages;
            ViewData["CurrentPage"] = page;

            return View(orders);
        }

        public IActionResult Create(int? Id)
        {
            var products = context.Products.Select(p => new ProductDto
            {
                Id = p.Id,
                Name = p.Name,
                SalesPrice = p.SalesPrice,
                StockQuantity = p.StockQuantity
            }).ToList();

            ViewBag.Products = new SelectList(products, "Id", "Name");

            var ordersDto = new OrdersDto();
            if (!Id.HasValue)
            {
                var lastOrder = context.Orders.OrderByDescending(o => o.Id).FirstOrDefault();
                ordersDto.Id = (lastOrder?.Id ?? 0) + 1;
            }
            else
            {
                ordersDto.Id = Id.Value;
            }

            return View(ordersDto);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(OrdersDto ordersDto)
        {
            if (!ModelState.IsValid)
                return View(ordersDto);

            var order = new Order
            {
                CustomerName = ordersDto.CustomerName,
                OrderDate = ordersDto.OrderDate,
                Status = ordersDto.Status ?? OrderStatus.Pending,
                TotalAmount = 0
            };

            await context.Orders.AddAsync(order);
            await context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Order created successfully!";
            return RedirectToAction("Index");
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var order = await context.Orders
                .Include(o => o.OrdersProducts)
                .ThenInclude(op => op.Product)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (order == null) return NotFound();

            ViewBag.StatusOptions = new SelectList(OrderStatus.All);

            var orderDto = new OrdersDto
            {
                Id = order.Id,
                CustomerName = order.CustomerName,
                OrderDate = order.OrderDate,
                Status = order.Status,
                TotalAmount = order.TotalAmount,
                OrderProducts = order.OrdersProducts.Select(op => new OrdersProductDto
                {
                    ProductId = op.ProductId,
                    ProductName = op.Product.Name,
                    Quantity = op.Quantity,
                    SalesPrice = op.Product.SalesPrice
                }).ToList()
            };

            return View(orderDto);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(OrdersDto ordersDto)
        {
            if (!ModelState.IsValid)
            {
                ViewBag.StatusOptions = new SelectList(OrderStatus.All);
                return View(ordersDto);
            }

            using var transaction = await context.Database.BeginTransactionAsync();
            try
            {
                var order = await context.Orders
                    .Include(o => o.OrdersProducts)
                    .ThenInclude(op => op.Product)
                    .FirstOrDefaultAsync(o => o.Id == ordersDto.Id);

                if (order == null) return NotFound();

                order.CustomerName = ordersDto.CustomerName;
                order.OrderDate = ordersDto.OrderDate;
                order.Status = ordersDto.Status;

                var submittedIds = (ordersDto.OrderProducts ?? new List<OrdersProductDto>())
                    .Select(p => p.ProductId).ToHashSet();

                // Remove products no longer in the order and restore their stock
                var toRemove = order.OrdersProducts.Where(op => !submittedIds.Contains(op.ProductId)).ToList();
                foreach (var op in toRemove)
                {
                    op.Product.StockQuantity += op.Quantity;
                    context.OrdersProducts.Remove(op);
                }

                decimal totalAmount = 0;

                foreach (var dto in ordersDto.OrderProducts ?? new List<OrdersProductDto>())
                {
                    var existing = order.OrdersProducts.FirstOrDefault(p => p.ProductId == dto.ProductId);

                    if (existing != null)
                    {
                        var diff = dto.Quantity - existing.Quantity;
                        if (diff > 0 && existing.Product.StockQuantity < diff)
                            return BadRequest($"Not enough stock for {existing.Product.Name}. Available: {existing.Product.StockQuantity}, need {diff} more.");

                        existing.Product.StockQuantity -= diff;
                        existing.Quantity = dto.Quantity;
                        totalAmount += existing.Quantity * existing.Product.SalesPrice;
                    }
                    else
                    {
                        var product = await context.Products.FindAsync(dto.ProductId);
                        if (product == null || product.StockQuantity < dto.Quantity)
                            return BadRequest($"Not enough stock for product. Available: {product?.StockQuantity ?? 0}, requested: {dto.Quantity}.");

                        product.StockQuantity -= dto.Quantity;
                        await context.OrdersProducts.AddAsync(new OrdersProduct
                        {
                            OrderId = order.Id,
                            ProductId = dto.ProductId,
                            Quantity = dto.Quantity
                        });
                        totalAmount += dto.Quantity * product.SalesPrice;
                    }
                }

                order.TotalAmount = totalAmount;
                await context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["SuccessMessage"] = "Order updated successfully!";
                return RedirectToAction("Index");
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }

        [HttpGet]
        public async Task<IActionResult> Delete(int id)
        {
            var order = await context.Orders
                .Include(o => o.OrdersProducts)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (order == null) return NotFound();
            return View(order);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var order = await context.Orders
                .Include(o => o.OrdersProducts)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (order == null) return NotFound("Order not found.");

            if (order.OrdersProducts?.Any() == true)
                context.OrdersProducts.RemoveRange(order.OrdersProducts);

            context.Orders.Remove(order);
            await context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Order deleted successfully!";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var order = await context.Orders
                .Include(o => o.OrdersProducts)
                .ThenInclude(op => op.Product)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (order == null) return NotFound("Order not found.");

            var orderDto = new OrdersDto
            {
                Id = order.Id,
                CustomerName = order.CustomerName,
                OrderDate = order.OrderDate,
                Status = order.Status,
                TotalAmount = order.TotalAmount,
                OrderProducts = order.OrdersProducts.Select(op => new OrdersProductDto
                {
                    ProductId = op.ProductId,
                    ProductName = op.Product.Name,
                    Quantity = op.Quantity,
                    SalesPrice = op.Product.SalesPrice
                }).ToList()
            };

            return View(orderDto);
        }
    }
}
