using Application.Interfaces;
using Application.Interfaces.IServices;
using Domain.Entity;
using Microsoft.EntityFrameworkCore;

namespace Application.Services
{
    public class ProductSalesTracker : IProductSalesTracker
    {
        private readonly IApplicationDbContext _dbContext;

        public ProductSalesTracker(IApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task ProductIncreaseSellCount(IEnumerable<OrderItem> orderItems, CancellationToken cancellationToken = default)
        {
            var items = orderItems.ToList();
            var productIds = items.Select(item => item.ProductId).Distinct().ToList();
            var products = await _dbContext.Products
                .Where(p => productIds.Contains(p.Id) && !p.IsDeleted)
                .ToDictionaryAsync(p => p.Id, cancellationToken);

            foreach (var item in items)
            {
                if (!products.TryGetValue(item.ProductId, out var product)) continue;

                product.IncreaseSellCount(item.Quantity);
                product.LastUpdatedAt = DateTime.UtcNow;
            }
        }
    }
}
