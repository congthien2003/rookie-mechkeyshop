using Application.Comoon;
using Application.Interfaces;
using Application.Interfaces.IServices;
using Domain.Enum;
using Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Mapping.Interfaces;
using Shared.ViewModels.Order;

namespace Application.Orders.Commands;

public class UpdateOrderCommand : IRequest<Result<OrderModel>>
{
    public Guid Id { get; init; }
    public int Status { get; init; }
    public string Address { get; init; } = default!;
    public string Phone { get; init; } = default!;
}

public class UpdateOrderValidator
{
    public static void Validate(UpdateOrderCommand command)
    {
        if (command is null)
            throw new ArgumentNullException(nameof(command));

        if (Guid.Equals(command.Id, Guid.Empty))
            throw new OrderValidateFailedException("Order Id is required");
    }
}

public class UpdateOrderHandler : IRequestHandler<UpdateOrderCommand, Result<OrderModel>>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IProductSalesTracker _productSalesTracker;
    private readonly IOrderMapping _orderMapping;

    public UpdateOrderHandler(
        IApplicationDbContext dbContext,
        IProductSalesTracker productSalesTracker,
        IOrderMapping orderMapping)
    {
        _dbContext = dbContext;
        _productSalesTracker = productSalesTracker;
        _orderMapping = orderMapping;
    }

    public async Task<Result<OrderModel>> Handle(UpdateOrderCommand request, CancellationToken ct)
    {
        UpdateOrderValidator.Validate(request);

        var order = await _dbContext.Orders
            .Include(o => o.User)
            .Include(o => o.OrderItems).ThenInclude(oi => oi.Product)
            .FirstOrDefaultAsync(o => o.Id == request.Id && !o.IsDeleted, ct)
            ?? throw new OrderNotFoundException();

        if (order.Status != OrderStatus.Accepted && request.Status == (int)OrderStatus.Accepted)
        {
            await _productSalesTracker.ProductIncreaseSellCount(order.OrderItems, ct);
        }

        order.ChangeStatus(request.Status);
        order.Address = request.Address;
        order.Phone = request.Phone;
        order.LastUpdatedAt = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync(ct);

        return Result<OrderModel>.Success("Update order success", _orderMapping.ToOrderModel(order));
    }
}
