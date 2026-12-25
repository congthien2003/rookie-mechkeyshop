using Application.Comoon;
using Application.Interfaces;
using Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.Orders.Commands;

public class DeleteOrderCommand : IRequest<Result>
{
    public Guid Id { get; init; }
}

public class DeleteOrderHandler : IRequestHandler<DeleteOrderCommand, Result>
{
    private readonly IApplicationDbContext _dbContext;

    public DeleteOrderHandler(IApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<Result> Handle(DeleteOrderCommand request, CancellationToken ct)
    {
        var order = await _dbContext.Orders.FirstOrDefaultAsync(o => o.Id == request.Id && !o.IsDeleted, ct)
            ?? throw new OrderNotFoundException();

        order.IsDeleted = true;
        order.LastUpdatedAt = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync(ct);

        return Result.Success("Delete order success");
    }
}
