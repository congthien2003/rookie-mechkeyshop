using Application.Comoon;
using Application.Interfaces;
using Domain.Entity;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Mapping.Interfaces;
using Shared.ViewModels.Order;

namespace Application.Orders.Queries;

public class GetOrderListByUserQuery : IRequest<Result<IEnumerable<OrderModel>>>
{
    public Guid UserId { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 10;
    public string SearchTerm { get; init; } = "";
    public string SortCol { get; init; } = "";
    public bool Asc { get; init; } = true;
}

public class GetOrderListByUserHandler : IRequestHandler<GetOrderListByUserQuery, Result<IEnumerable<OrderModel>>>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IOrderMapping _orderMapping;

    public GetOrderListByUserHandler(IApplicationDbContext dbContext, IOrderMapping orderMapping)
    {
        _dbContext = dbContext;
        _orderMapping = orderMapping;
    }

    public async Task<Result<IEnumerable<OrderModel>>> Handle(GetOrderListByUserQuery request, CancellationToken ct)
    {
        IQueryable<Order> query = _dbContext.Orders
            .AsNoTracking()
            .Where(o => o.UserId == request.UserId && !o.IsDeleted)
            .Include(o => o.User)
            .Include(o => o.OrderItems).ThenInclude(oi => oi.Product);

        if (!string.IsNullOrEmpty(request.SearchTerm))
        {
            query = query.Where(o => o.User.Name.Contains(request.SearchTerm));
        }

        query = request.SortCol switch
        {
            "createdAt" => request.Asc ? query.OrderBy(o => o.CreatedAt) : query.OrderByDescending(o => o.CreatedAt),
            "total" => request.Asc ? query.OrderBy(o => o.TotalAmount) : query.OrderByDescending(o => o.TotalAmount),
            _ => query
        };

        var orders = await query
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(ct);

        return Result<IEnumerable<OrderModel>>.Success("Get list order success", _orderMapping.ToListOrderModel(orders));
    }
}
