using Application.Comoon;
using Application.Interfaces;
using Application.Interfaces.IApiClient.Redis;
using Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Application.Catalog.Products.Commands;

public class DeleteProductCommand : IRequest<Result>
{
    public Guid Id { get; init; }
}

public class DeleteProductHandler : IRequestHandler<DeleteProductCommand, Result>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IRedisService _redisService;
    private readonly ILogger<DeleteProductHandler> _logger;

    public DeleteProductHandler(
        IApplicationDbContext dbContext,
        IRedisService redisService,
        ILogger<DeleteProductHandler> logger)
    {
        _dbContext = dbContext;
        _redisService = redisService;
        _logger = logger;
    }

    public async Task<Result> Handle(DeleteProductCommand request, CancellationToken ct)
    {
        var entity = await _dbContext.Products.FirstOrDefaultAsync(p => p.Id == request.Id && !p.IsDeleted, ct);
        if (entity == null)
        {
            _logger.LogWarning("Product not found in {Method}. ProductId: {ProductId}", nameof(Handle), request.Id);
            throw new ProductNotFoundException();
        }

        entity.IsDeleted = true;
        entity.LastUpdatedAt = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync(ct);
        await _redisService.RemoveByPrefixAsync("product", ct);

        return Result.Success("Delete product success");
    }
}
