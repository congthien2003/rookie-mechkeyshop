using Application.Comoon;
using Application.Events;
using Application.Interfaces;
using Application.Interfaces.IUnitOfWork;
using Domain.Entity;
using Domain.Enum;
using Domain.Exceptions;
using EventBus;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Mapping.Interfaces;
using Shared.ViewModels.Order;

namespace Application.Orders.Commands;

public class CreateOrderCommand : IRequest<Result<OrderModel>>
{
    public Guid UserId { get; init; }
    public DateTime OrderDate { get; init; } = DateTime.UtcNow;
    public double TotalAmount { get; init; }
    public string Address { get; init; } = default!;
    public string Phone { get; init; } = default!;
    public IReadOnlyList<CreateOrderItemViewModel> OrderItems { get; init; } = [];
}

public class CreateOrderValidator
{
    public static void Validate(CreateOrderCommand command)
    {
        if (command is null)
            throw new ArgumentNullException(nameof(command));

        if (Guid.Equals(command.UserId, Guid.Empty))
            throw new OrderValidateFailedException("UserId is required");

        if (command.OrderItems.Count == 0)
            throw new OrderValidateFailedException("Order must have at least one item");

        if (command.OrderItems.Any(item => item.Quantity < 1))
            throw new OrderValidateFailedException("Quantity must be at least 1");
    }
}

public class CreateOrderHandler : IRequestHandler<CreateOrderCommand, Result<OrderModel>>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IOrderUnitOfWork _unitOfWork;
    private readonly IEventBus _eventBus;
    private readonly IOrderMapping _orderMapping;
    private readonly IOrderItemMapping _orderItemMapping;

    public CreateOrderHandler(
        IApplicationDbContext dbContext,
        IOrderUnitOfWork unitOfWork,
        IEventBus eventBus,
        IOrderMapping orderMapping,
        IOrderItemMapping orderItemMapping)
    {
        _dbContext = dbContext;
        _unitOfWork = unitOfWork;
        _eventBus = eventBus;
        _orderMapping = orderMapping;
        _orderItemMapping = orderItemMapping;
    }

    public async Task<Result<OrderModel>> Handle(CreateOrderCommand request, CancellationToken ct)
    {
        CreateOrderValidator.Validate(request);

        // Tracked on purpose: EF links the user and products to the new order, which the mapping reads
        var user = await _dbContext.ApplicationUsers.FirstOrDefaultAsync(u => u.Id == request.UserId && !u.IsDeleted, ct)
            ?? throw new UserNotFoundException();

        var productIds = request.OrderItems.Select(item => item.ProductId).Distinct().ToList();
        var products = await _dbContext.Products
            .Where(p => productIds.Contains(p.Id) && !p.IsDeleted)
            .ToDictionaryAsync(p => p.Id, ct);

        foreach (var item in request.OrderItems)
        {
            if (!products.TryGetValue(item.ProductId, out var product))
                throw new ProductNotFoundException();

            if (product.Stock < item.Quantity)
                throw new InsufficientStockException(product.Name, item.Quantity, product.Stock);
        }

        var order = new Order
        {
            UserId = user.Id,
            Status = OrderStatus.Pending,
            TotalAmount = request.TotalAmount,
            OrderDate = request.OrderDate,
            Phone = request.Phone,
            Address = request.Address,
            LastUpdatedAt = DateTime.UtcNow,
            OrderItems = request.OrderItems.Select(_orderItemMapping.ToOrderItemFromCreatedOrderItemModel).ToList()
        };

        await _unitOfWork.BeginTransactionAsync(ct);
        try
        {
            _dbContext.Orders.Add(order);
            await _dbContext.SaveChangesAsync(ct);

            var data = _orderMapping.ToOrderModel(order);

            await _eventBus.PublishAsync(new OrderCreatedEvent
            {
                Id = Guid.NewGuid(),
                OrderModel = data,
                CreatedAt = DateTime.UtcNow
            }, ct);

            await _unitOfWork.CommitAsync(ct);

            return Result<OrderModel>.Success("Create order success", data);
        }
        catch
        {
            await _unitOfWork.RollbackAsync(CancellationToken.None);
            throw;
        }
    }
}
