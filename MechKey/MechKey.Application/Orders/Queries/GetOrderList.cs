using Application.Comoon;
using Application.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using Shared.Common;
using Shared.ViewModels.Order;

namespace Application.Orders.Queries;

public class GetOrderListQuery : IRequest<Result<PagedResult<OrderModel>>>
{
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 10;
    public string SearchTerm { get; init; } = "";
    public string StartDate { get; init; } = "";
    public string EndDate { get; init; } = "";
    public string SortCol { get; init; } = "";
    public bool Asc { get; init; } = true;
}

public class GetOrderListHandler : IRequestHandler<GetOrderListQuery, Result<PagedResult<OrderModel>>>
{
    private readonly IApplicationDbContext _dbContext;

    public GetOrderListHandler(IApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<Result<PagedResult<OrderModel>>> Handle(GetOrderListQuery request, CancellationToken ct)
    {
        var query = _dbContext.Orders.AsNoTracking().Where(o => !o.IsDeleted);

        if (!string.IsNullOrEmpty(request.StartDate))
        {
            var startDate = DateTime.Parse(request.StartDate);
            query = query.Where(o => o.CreatedAt >= startDate);
        }

        if (!string.IsNullOrEmpty(request.EndDate))
        {
            var endDate = DateTime.Parse(request.EndDate).AddDays(1);
            query = query.Where(o => o.CreatedAt <= endDate);
        }

        if (!string.IsNullOrEmpty(request.SearchTerm))
        {
            query = query.Where(o => o.User.Name.Contains(request.SearchTerm)
                || o.User.Email.Contains(request.SearchTerm)
                || o.Phone.Contains(request.SearchTerm));
        }

        if (!string.IsNullOrEmpty(request.SortCol))
        {
            query = request.SortCol switch
            {
                "date" => request.Asc ? query.OrderBy(o => o.CreatedAt) : query.OrderByDescending(o => o.CreatedAt),
                "amount" => request.Asc ? query.OrderBy(o => o.TotalAmount) : query.OrderByDescending(o => o.TotalAmount),
                _ => query.OrderBy(o => o.Id)
            };
        }

        var totalCount = await query.CountAsync(ct);
        var items = await query
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(o => new OrderModel
            {
                Id = o.Id,
                UserId = o.UserId,
                Name = o.User.Name,
                OrderDate = o.CreatedAt,
                Email = o.User.Email,
                Phone = o.Phone,
                Address = o.Address,
                TotalAmount = o.TotalAmount,
                Status = o.Status,
                OrderItems = o.OrderItems.Select(oi => new OrderItemModel
                {
                    Id = oi.Id,
                    OrderId = oi.OrderId,
                    ProductId = oi.ProductId,
                    ProductName = oi.Product.Name,
                    Price = oi.Product.Price * oi.Quantity,
                    Quantity = oi.Quantity,
                    ImageUrl = oi.Product.ImageUrl,
                    Option = oi.Option.Length > 0 ? JsonConvert.DeserializeObject<OrderItemVariant>(oi.Option) : null
                })
            })
            .ToListAsync(ct);

        return Result<PagedResult<OrderModel>>.Success("Get list order success", new PagedResult<OrderModel>
        {
            Items = items,
            TotalItems = totalCount,
            Page = request.Page,
            PageSize = request.PageSize,
            TotalPages = (int)Math.Ceiling(totalCount / (double)request.PageSize)
        });
    }
}
