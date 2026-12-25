using Application.Interfaces.IServices;
using Application.Services;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Shared.Mapping.Implementations;
using Shared.Mapping.Interfaces;

namespace Application
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddApplication(this IServiceCollection service)
        {
            // Register mapping services
            service.AddScoped<IApplicationUserMapping, ApplicationUserMapping>();
            service.AddScoped<IProductMapping, ProductMapping>();
            service.AddScoped<IProductRatingMapping, ProductRatingMapping>();
            service.AddScoped<IOrderItemMapping, OrderItemMapping>();
            service.AddScoped<IOrderMapping, OrderMapping>();
            service.AddScoped<ICategoryMapping, CategoryMapping>();

            // Shared services used by command/query handlers
            service.AddScoped<IJwtManager, JwtManager>();
            service.AddScoped<IImageService, ImageService>();
            service.AddScoped<IProductSalesTracker, ProductSalesTracker>();

            // Register MediatR from this assembly
            service.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly));

            return service;
        }
    }
}
