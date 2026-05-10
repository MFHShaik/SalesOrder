using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalesOrders.Models;
using SalesOrders.Services;
using System.Linq;
using System.Threading.Tasks;

namespace SalesOrders.Controllers
{
    public class ProductsController : Controller
    {
        private readonly ApplicationDbContext context;

        public ProductsController(ApplicationDbContext context)
        {
            this.context = context;
        }

        public async Task<IActionResult> Index(string searchTerm, int page = 1)
        {
            const int pageSize = 10;
            ViewData["CurrentFilter"] = searchTerm;

            var query = context.Products.AsQueryable();

            if (!string.IsNullOrEmpty(searchTerm))
            {
                var term = searchTerm.ToLower();
                query = query.Where(p =>
                    p.Name.ToLower().Contains(term) ||
                    p.ProductCode.ToLower().Contains(term) ||
                    p.ProductType.ToLower().Contains(term));
            }

            var totalCount = await query.CountAsync();
            var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
            page = Math.Max(1, Math.Min(page, totalPages));

            var products = await query
                .OrderBy(p => p.Name)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            ViewData["TotalPages"] = totalPages;
            ViewData["CurrentPage"] = page;

            return View(products);
        }

        public IActionResult Create()
        {
            ViewBag.ProductTypes = ProductTypes.All;
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(ProductDto productDto)
        {
            if (!ModelState.IsValid)
            {
                ViewBag.ProductTypes = ProductTypes.All;
                return View(productDto);
            }

            var product = new Product
            {
                Name = productDto.Name,
                Description = productDto.Description,
                ProductCode = productDto.ProductCode,
                ProductType = productDto.ProductType,
                CostPrice = productDto.CostPrice,
                SalesPrice = productDto.SalesPrice,
                StaffDiscountedPrice = productDto.StaffDiscountedPrice,
                StockQuantity = productDto.StockQuantity,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            await context.Products.AddAsync(product);
            await context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Product created successfully!";
            return RedirectToAction("Index");
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var product = await context.Products.FindAsync(id);
            if (product == null) return NotFound();

            ViewBag.ProductTypes = ProductTypes.All;

            var productDto = new ProductDto
            {
                Id = product.Id,
                Name = product.Name,
                Description = product.Description,
                ProductCode = product.ProductCode,
                ProductType = product.ProductType,
                CostPrice = product.CostPrice,
                SalesPrice = product.SalesPrice,
                StaffDiscountedPrice = product.StaffDiscountedPrice,
                StockQuantity = product.StockQuantity
            };

            return View(productDto);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(ProductDto productDto)
        {
            if (!ModelState.IsValid)
            {
                ViewBag.ProductTypes = ProductTypes.All;
                return View(productDto);
            }

            var product = await context.Products.FindAsync(productDto.Id);
            if (product == null) return NotFound();

            product.Name = productDto.Name;
            product.Description = productDto.Description;
            product.ProductCode = productDto.ProductCode;
            product.ProductType = productDto.ProductType;
            product.CostPrice = productDto.CostPrice;
            product.SalesPrice = productDto.SalesPrice;
            product.StaffDiscountedPrice = productDto.StaffDiscountedPrice;
            product.StockQuantity = productDto.StockQuantity;
            product.UpdatedAt = DateTime.UtcNow;

            await context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Product updated successfully!";
            return RedirectToAction("Index");
        }

        [HttpGet]
        public async Task<IActionResult> DeleteProduct(int id)
        {
            var product = await context.Products.FindAsync(id);
            if (product == null) return NotFound();
            return View(product);
        }

        [HttpPost]
        [ActionName("DeleteProduct")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteProductConfirmed(int id)
        {
            var product = await context.Products.FindAsync(id);
            if (product == null) return NotFound();

            context.Products.Remove(product);
            await context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Product deleted successfully!";
            return RedirectToAction("Index");
        }
    }
}
