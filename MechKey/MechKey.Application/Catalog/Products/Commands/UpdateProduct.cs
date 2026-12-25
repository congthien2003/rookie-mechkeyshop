using Application.Comoon;
using Application.Interfaces;
using Application.Interfaces.IApiClient.Redis;
using Application.Interfaces.IServices;
using Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using Shared.Mapping.Interfaces;
using Shared.ViewModels.Product;

namespace Application.Catalog.Products.Commands;

public class UpdateProductCommand : IRequest<Result<ProductModel>>
{
    public Guid Id { get; init; }
    public string Name { get; init; } = default!;
    public string Description { get; init; } = string.Empty;
    public double Price { get; init; }
    public string? ImageUrl { get; init; }
    public string? ImageData { get; init; }
    public Guid CategoryId { get; init; }
    public List<VariantAttribute> Variants { get; init; } = new();
    public bool IsDeleted { get; init; }
}

public class UpdateProductValidator
{
    public static void Validate(UpdateProductCommand command)
    {
        if (command is null)
            throw new ArgumentNullException(nameof(command));

        if (Guid.Equals(command.Id, Guid.Empty))
            throw new ProductInvalidDataException("Product Id is required");

        if (string.IsNullOrWhiteSpace(command.Name))
            throw new ProductInvalidDataException("Product's name is required");

        if (command.Price < 0)
            throw new ProductInvalidDataException("Price must be positive");

        if (Guid.Equals(command.CategoryId, Guid.Empty))
            throw new ProductInvalidDataException("CategoryId is required");
    }
}

public class UpdateProductHandler : IRequestHandler<UpdateProductCommand, Result<ProductModel>>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IRedisService _redisService;
    private readonly IImageService _imageService;
    private readonly IProductMapping _productMapping;
    private readonly ILogger<UpdateProductHandler> _logger;

    public UpdateProductHandler(
        IApplicationDbContext dbContext,
        IRedisService redisService,
        IImageService imageService,
        IProductMapping productMapping,
        ILogger<UpdateProductHandler> logger)
    {
        _dbContext = dbContext;
        _redisService = redisService;
        _imageService = imageService;
        _productMapping = productMapping;
        _logger = logger;
    }

    public async Task<Result<ProductModel>> Handle(UpdateProductCommand request, CancellationToken ct)
    {
        UpdateProductValidator.Validate(request);

        var entity = await _dbContext.Products
            .Include(p => p.Category)
            .Include(p => p.ProductRatings)
            .FirstOrDefaultAsync(p => p.Id == request.Id && !p.IsDeleted, ct);
        if (entity == null)
        {
            _logger.LogWarning("Product not found in {Method}. ProductId: {ProductId}", nameof(Handle), request.Id);
            throw new ProductNotFoundException();
        }

        string? replacedImageUrl = null;
        if (!string.IsNullOrEmpty(request.ImageData))
        {
            var uploadedImage = await _imageService.UploadAsync(request.ImageData);
            replacedImageUrl = entity.ImageUrl;
            entity.ImageUrl = uploadedImage.PublicUrl;
        }

        entity.Name = request.Name;
        entity.Description = request.Description;
        entity.Price = request.Price;
        entity.LastUpdatedAt = DateTime.UtcNow;
        entity.Variants = JsonConvert.SerializeObject(request.Variants);
        entity.IsDeleted = request.IsDeleted;

        await _dbContext.SaveChangesAsync(ct);
        await _redisService.RemoveByPrefixAsync("product", ct);

        // Only once the new URL is saved, so a failed update never loses the current image
        if (!string.IsNullOrEmpty(replacedImageUrl))
            await _imageService.RequestDeleteAsync(replacedImageUrl, ct);

        return Result<ProductModel>.Success("Update product success", _productMapping.ToProductModel(entity));
    }
}
