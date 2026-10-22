var builder = DistributedApplication.CreateBuilder(args);

// ===================================
// PARAMETERS / SECRETS
// ===================================

var postgresPassword = builder.AddParameter(
    "postgres-password", secret: true);

var mongoUsername = builder.AddParameter(
    "mongo-username");

var mongoPassword = builder.AddParameter(
    "mongo-password", secret: true);

var sqlPassword = builder.AddParameter(
    "sql-password", secret: true);

var redisPassword = builder.AddParameter(
    "redis-password", secret: true);

var rabbitUsername = builder.AddParameter(
    "rabbit-username");

var rabbitPassword = builder.AddParameter(
    "rabbit-password", secret: true);

// 1. PostgreSQL
var postgres = builder.AddPostgres("postgres")
    .WithHostPort(5432)
    .WithDataVolume()
    .WithPassword(postgresPassword)
    .WithLifetime(ContainerLifetime.Persistent);

var ordersDb = postgres.AddDatabase("ordersdb");

// 2. MongoDB
var mongo = builder.AddMongoDB(
        "mongo",
        port: 27017,
        userName: mongoUsername,
        password: mongoPassword)
    .WithDataVolume()
    .WithLifetime(ContainerLifetime.Persistent);

var notificationDb = mongo.AddDatabase("notificationdb");
var ordersReadDb = mongo.AddDatabase("orders-read-db", "ordersread");

// 3. SQL Server
var sqlServer = builder.AddSqlServer(
        "sqlserver",
        password: sqlPassword)
    .WithHostPort(1433)
    .WithDataVolume()
    .WithLifetime(ContainerLifetime.Persistent);

var mechkeyshopDb = sqlServer.AddDatabase("mechkeyshop");

// 4. Redis
var redis = builder.AddRedis(
        "redis",
        port: 6379,
        password: redisPassword)
    .WithDataVolume()
    .WithPersistence(
        interval: TimeSpan.FromMinutes(5),
        keysChangedThreshold: 100)
    .WithLifetime(ContainerLifetime.Persistent);

// ===================================
// RABBITMQ
// ===================================

var rabbitmq = builder.AddRabbitMQ(
        "rabbitmq",
        userName: rabbitUsername,
        password: rabbitPassword,
        port: 5672)
    .WithDataVolume()
    .WithLifetime(ContainerLifetime.Persistent)
    .WithManagementPlugin(port: 15672);

// ===================================
// KAFKA
// ===================================

var kafka = builder.AddKafka(
        "kafka",
        port: 9092)
    .WithDataVolume()
    .WithLifetime(ContainerLifetime.Persistent)
    .WithKafkaUI(
        ui => ui.WithHostPort(9100));

builder.AddProject<Projects.Mechkey_Gateway>("ReverseProxy");

builder.AddProject<Projects.MechkeyShop>("App")
    .WithReference(mechkeyshopDb, "DefaultConnection")
    .WithReference(redis, "Redis")
    .WithReference(rabbitmq)
    .WaitFor(mechkeyshopDb)
    .WaitFor(redis)
    .WaitFor(rabbitmq);

builder.AddProject<Projects.WebAPI>("Api")
    .WithReference(mechkeyshopDb, "DefaultConnection")
    .WithReference(redis, "Redis")
    .WithReference(rabbitmq)
    .WaitFor(mechkeyshopDb)
    .WaitFor(redis)
    .WaitFor(rabbitmq);

builder.AddProject<Projects.Notifcation_Api>("notifcation-api")
    .WithReference(notificationDb)
    .WithEnvironment("MongoSettings__ConnectionString", mongo.Resource.ConnectionStringExpression)
    .WithEnvironment("MongoSettings__Database", notificationDb.Resource.DatabaseName)
    .WithReference(rabbitmq)
    .WaitFor(notificationDb)
    .WaitFor(rabbitmq);

builder.AddProject<Projects.Order_Api>("order-api")
    .WithReference(ordersDb, "DefaultConnection")
    .WithReference(ordersReadDb)
    .WithEnvironment("MongoSettings__ConnectionString", mongo.Resource.ConnectionStringExpression)
    .WithEnvironment("MongoSettings__Database", ordersReadDb.Resource.DatabaseName)
    .WithReference(rabbitmq)
    .WaitFor(ordersDb)
    .WaitFor(ordersReadDb)
    .WaitFor(rabbitmq);

builder.AddProject<Projects.Invoice_Service_API>("invoice-api");

builder.AddProject<Projects.GenAI_API>("gen-ai-api");

builder.Build().Run();
