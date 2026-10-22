using EventBus;
using MassTransit;
using Notifcation.Api;
using Notifcation.Infrastructure;
using Notification.Application.Common;
using Notification.Consumer;
using Notification.Core.Interfaces;
using Notification.Core.Services;
using Notification.Domain.IRepository;
using Notification.Infrastructure.Mappers;
using Notification.Infrastructure.MongoDb.DataContext;
using Notification.Infrastructure.MongoDb.Repository;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddSingleton<IMongoDbContext, MongoDbContext>();

builder.Services.AddEventBus();

builder.Services.AddScoped<IEmailService, EmailService>();

builder.Services.AddScoped<INotificationRepository, NotificationRepository>();
builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddScoped<INotificationMapper, NotificationMapper>();

builder.Services.AddMassTransit(busConfigurator =>
{
    busConfigurator.SetKebabCaseEndpointNameFormatter();

    busConfigurator.AddConsumer<RegisterSuccessConsumer>();
    busConfigurator.AddConsumer<OrderCreatedConsumer>();

    busConfigurator.UsingRabbitMq((context, config) =>
    {

        var connectionString = builder.Configuration.GetConnectionString("rabbitmq")
            ?? "amqp://guest:guest@localhost:5672/";
        config.Host(new Uri(connectionString), _ => { });

        config.ReceiveEndpoint("email", e =>
        {
            e.ConfigureConsumer<RegisterSuccessConsumer>(context);
        });

        config.ReceiveEndpoint("order", e =>
        {
            e.ConfigureConsumer<OrderCreatedConsumer>(context);
        });

    });

});

var app = builder.Build();

app.MapDefaultEndpoints();

app.MapNotificationApi();

app.Run();
