using Application.Comoon;
using Application.Interfaces;
using Application.Interfaces.IApiClient.Redis;
using Domain.Entity;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Common;
using Shared.Mapping.Interfaces;
using Shared.ViewModels.Product;

namespace Application.Catalog.Products.Queries;

public class GetProductListQuery : PaginationRequest, IRequest<Result<PagedResult<ProductModel>>>
{
    public string CategoryId { get; init; } = "";
    public string SortCol { get; init; } = "";
}

public class GetProductListHandler : IRequestHandler<GetProductListQuery, Result<PagedResult<ProductModel>>>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IRedisService _redisService;
    private readonly IProductMapping _productMapping;

    public GetProductListHandler(
        IApplicationDbContext dbContext,
        IRedisService redisService,
        IProductMapping productMapping)
    {
        _dbContext = dbContext;
        _redisService = redisService;
        _productMapping = productMapping;
    }

    public async Task<Result<PagedResult<ProductModel>>> Handle(GetProductListQuery request, CancellationToken ct)
    {
        string key = $"product-{request.PageNumber}-{request.PageSize}-{request.CategoryId}-{request.Search}-{request.SortCol}-{request.Asc}";
        var data = _redisService.Get<PagedResult<ProductModel>>(key);
        if (data is not null)
        {
            return Result<PagedResult<ProductModel>>.Success("Get list product from cache", data);
        }

        IQueryable<Product> query = _dbContext.Products
            .AsNoTracking()
            .Where(p => !p.IsDeleted)
            .Include(p => p.Category)
            .Include(p => p.ProductRatings);

        if (!string.IsNullOrEmpty(request.CategoryId))
        {
            query = query.Where(q => q.Category.Id.ToString() == request.CategoryId);
        }

        if (!string.IsNullOrEmpty(request.Search))
        {
            query = query.Where(u => u.Name.Contains(request.Search));
        }

        query = request.SortCol switch
        {
            "price" => request.Asc ? query.OrderBy(p => p.Price) : query.OrderByDescending(p => p.Price),
            "createdAt" => request.Asc ? query.OrderBy(p => p.CreatedAt) : query.OrderByDescending(p => p.CreatedAt),
            _ => query.OrderBy(p => p.Id)
        };

        var totalCount = await query.CountAsync(ct);
        var items = await query
            .Paginate(request)
            .ToListAsync(ct);

        data = PagedResult<ProductModel>.Create(_productMapping.ToListProductModel(items), totalCount, request);

        await _redisService.Set(key, data, 15);

        return Result<PagedResult<ProductModel>>.Success("Get list product success", data);
    }
}
