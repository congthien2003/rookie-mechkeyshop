using Infrastructure.ApiClient.MassTransit.Consumer;
using MassTransit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace Infrastructure.ApiClient.MassTransit
{
    public static class Extension
    {
        public static IHostApplicationBuilder AddMassTransit(this IHostApplicationBuilder builder)
        {
            builder.Services.AddMassTransit(busConfigurator =>
            {
                busConfigurator.SetKebabCaseEndpointNameFormatter();

                busConfigurator.AddConsumer<DeleteImageConsumer>();


                busConfigurator.UsingRabbitMq((context, config) =>
                {

                    var connectionString = builder.Configuration.GetConnectionString("rabbitmq")
                        ?? "amqp://guest:guest@localhost:5672/";
                    config.Host(new Uri(connectionString), _ => { });

                    config.ReceiveEndpoint("delete-image", e =>
                    {
                        e.ConfigureConsumer<DeleteImageConsumer>(context);
                    });

                });

            });

            return builder;
        }
    }
}
