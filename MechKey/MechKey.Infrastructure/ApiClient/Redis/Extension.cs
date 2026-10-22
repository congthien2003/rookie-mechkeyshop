using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using StackExchange.Redis;

namespace Infrastructure.ApiClient.Redis
{
    public static class Extension
    {
        public static IHostApplicationBuilder AddRedisCache(this IHostApplicationBuilder builder)
        {
            var connectionString = builder.Configuration.GetConnectionString("Redis")
                ?? throw new KeyNotFoundException("Not found Redis Connection in Mechkey Infrastructure");

            builder.Services.AddSingleton<IConnectionMultiplexer>(
                _ => ConnectionMultiplexer.Connect(connectionString));

            builder.Services.AddStackExchangeRedisCache(options =>
            {
                options.Configuration = connectionString;
            });

            return builder;
        }
    }
}
