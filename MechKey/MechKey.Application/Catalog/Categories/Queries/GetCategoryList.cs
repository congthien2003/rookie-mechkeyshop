using Application.Comoon;
using Application.Interfaces;
using Application.Interfaces.IApiClient.Redis;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Common;
using Shared.Mapping.Interfaces;
using Shared.ViewModels.Category;

namespace Application.Catalog.Categories.Queries;

public class GetCategoryListQuery : PaginationRequest, IRequest<Result<PagedResult<CategoryModel>>>;

public class GetCategoryListHandler : IRequestHandler<GetCategoryListQuery, Result<PagedResult<CategoryModel>>>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IRedisService _redisService;
    private readonly ICategoryMapping _categoryMapping;

    public GetCategoryListHandler(
        IApplicationDbContext dbContext,
        IRedisService redisService,
        ICategoryMapping categoryMapping)
    {
        _dbContext = dbContext;
        _redisService = redisService;
        _categoryMapping = categoryMapping;
    }

    public async Task<Result<PagedResult<CategoryModel>>> Handle(GetCategoryListQuery request, CancellationToken ct)
    {
        string key = $"category-{request.PageNumber}-{request.PageSize}-{request.Search}-{request.Asc}";
        var data = _redisService.Get<PagedResult<CategoryModel>>(key);

        if (data is null)
        {
            var query = _dbContext.Categories.AsNoTracking().Where(c => !c.IsDeleted);

            if (!string.IsNullOrEmpty(request.Search))
            {
                query = query.Where(c => c.Name.Contains(request.Search));
            }

            int totalCount = await query.CountAsync(ct);

            query = request.Asc ? query.OrderBy(c => c.Name) : query.OrderByDescending(c => c.Name);

            var items = await query
                .Paginate(request)
                .ToListAsync(ct);

            data = PagedResult<CategoryModel>.Create(_categoryMapping.ToListCategoryModel(items), totalCount, request);

            await _redisService.Set(key, data, 120);
        }

        return Result<PagedResult<CategoryModel>>.Success("Get category list success", data);
    }
}
