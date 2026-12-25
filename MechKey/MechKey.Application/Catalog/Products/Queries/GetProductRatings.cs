using Application.Comoon;
using Application.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Common;
using Shared.Mapping.Interfaces;
using Shared.ViewModels.Product;

namespace Application.Catalog.Products.Queries;

public class GetProductRatingsQuery : PaginationRequest, IRequest<Result<PagedResult<ProductRatingModel>>>
{
    public GetProductRatingsQuery()
    {
        PageSize = 4;
        Asc = false;
    }

    public Guid ProductId { get; init; }
}

public class GetProductRatingsHandler : IRequestHandler<GetProductRatingsQuery, Result<PagedResult<ProductRatingModel>>>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IProductRatingMapping _productRatingMapping;

    public GetProductRatingsHandler(
        IApplicationDbContext dbContext,
        IProductRatingMapping productRatingMapping)
    {
        _dbContext = dbContext;
        _productRatingMapping = productRatingMapping;
    }

    public async Task<Result<PagedResult<ProductRatingModel>>> Handle(GetProductRatingsQuery request, CancellationToken ct)
    {
        var query = _dbContext.ProductRatings
            .AsNoTracking()
            .Where(pr => pr.ProductId == request.ProductId);

        if (!string.IsNullOrEmpty(request.Search))
        {
            query = query.Where(pr => pr.Comment.Contains(request.Search));
        }

        if (request.Asc)
        {
            query = query.OrderBy(pr => pr.RatedAt);
        }
        else
        {
            query = query.OrderByDescending(pr => pr.Id);
        }

        var totalItems = await query.CountAsync(ct);
        var ratings = await query
            .Paginate(request)
            .Include(pr => pr.User)
            .ToListAsync(ct);

        var result = PagedResult<ProductRatingModel>.Create(
            _productRatingMapping.ToListProductRatingModel(ratings), totalItems, request);

        return Result<PagedResult<ProductRatingModel>>.Success("Get rating success", result);
    }
}
