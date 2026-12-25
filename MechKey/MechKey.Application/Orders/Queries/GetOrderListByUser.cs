using Application.Comoon;
using Application.Interfaces;
using Domain.Entity;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Common;
using Shared.Mapping.Interfaces;
using Shared.ViewModels.Order;

namespace Application.Orders.Queries;

public class GetOrderListByUserQuery : PaginationRequest, IRequest<Result<IEnumerable<OrderModel>>>
{
    public Guid UserId { get; init; }
    public string SortCol { get; init; } = "";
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

        if (!string.IsNullOrEmpty(request.Search))
        {
            query = query.Where(o => o.User.Name.Contains(request.Search));
        }

        query = request.SortCol switch
        {
            "createdAt" => request.Asc ? query.OrderBy(o => o.CreatedAt) : query.OrderByDescending(o => o.CreatedAt),
            "total" => request.Asc ? query.OrderBy(o => o.TotalAmount) : query.OrderByDescending(o => o.TotalAmount),
            _ => query.OrderBy(o => o.Id)
        };

        var orders = await query
            .Paginate(request)
            .ToListAsync(ct);

        return Result<IEnumerable<OrderModel>>.Success("Get list order success", _orderMapping.ToListOrderModel(orders));
    }
}
