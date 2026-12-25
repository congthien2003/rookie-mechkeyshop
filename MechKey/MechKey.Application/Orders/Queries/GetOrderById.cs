using Application.Comoon;
using Application.Interfaces;
using Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Mapping.Interfaces;
using Shared.ViewModels.Order;

namespace Application.Orders.Queries;

public class GetOrderByIdQuery : IRequest<Result<OrderModel>>
{
    public Guid Id { get; init; }
}

public class GetOrderByIdHandler : IRequestHandler<GetOrderByIdQuery, Result<OrderModel>>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IOrderMapping _orderMapping;

    public GetOrderByIdHandler(IApplicationDbContext dbContext, IOrderMapping orderMapping)
    {
        _dbContext = dbContext;
        _orderMapping = orderMapping;
    }

    public async Task<Result<OrderModel>> Handle(GetOrderByIdQuery request, CancellationToken ct)
    {
        var order = await _dbContext.Orders
            .AsNoTracking()
            .Include(o => o.User)
            .Include(o => o.OrderItems).ThenInclude(oi => oi.Product)
            .FirstOrDefaultAsync(o => o.Id == request.Id && !o.IsDeleted, ct)
            ?? throw new OrderNotFoundException();

        return Result<OrderModel>.Success("Get order by id success", _orderMapping.ToOrderModel(order));
    }
}
