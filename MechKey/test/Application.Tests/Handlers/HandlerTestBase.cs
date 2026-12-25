using Abstraction;
using Application.Interfaces.IApiClient.Redis;
using Domain.Entity;
using EventBus;
using Moq;
using Shared.Mapping.Implementations;

namespace Application.Test.Handlers;

/// <summary>Real mappings and an in-memory DbContext; only external systems are mocked.</summary>
public abstract class HandlerTestBase : IDisposable
{
    protected readonly InMemoryApplicationDbContext Db = InMemoryDbContextFactory.Create();
    protected readonly Mock<IRedisService> Redis = new();
    protected readonly Mock<IEventBus> EventBus = new();
    protected readonly ProductMapping ProductMapping = new();
    protected readonly CategoryMapping CategoryMapping = new();
    protected readonly ApplicationUserMapping UserMapping = new();
    protected readonly OrderMapping OrderMapping = new(new OrderItemMapping());

    protected Category AddCategory(string name = "Keyboards", bool isDeleted = false)
    {
        var category = new Category { Name = name, IsDeleted = isDeleted };
        Db.Categories.Add(category);
        Db.SaveChanges();
        return category;
    }

    protected Product AddProduct(Category category, string name = "GMK67", bool isDeleted = false, int stock = 10, long sellCount = 0)
    {
        var product = new Product
        {
            Name = name,
            Price = 100,
            CategoryId = category.Id,
            IsDeleted = isDeleted,
            Stock = stock,
            SellCount = sellCount
        };
        Db.Products.Add(product);
        Db.SaveChanges();
        return product;
    }

    protected ApplicationUser AddUser(
        string email = "user@test.com", string phone = "0900000000", string name = "Test User", bool isDeleted = false)
    {
        var user = new ApplicationUser
        {
            Name = name,
            Email = email,
            Password = "hash",
            Salting = "salt",
            Phones = phone,
            Address = "HCM",
            RoleId = 2,
            IsDeleted = isDeleted
        };
        Db.ApplicationUsers.Add(user);
        Db.SaveChanges();
        return user;
    }

    protected Order AddOrder(
        ApplicationUser user, Product product, int quantity = 2, bool isDeleted = false, double total = 200)
    {
        var order = new Order
        {
            UserId = user.Id,
            Phone = user.Phones,
            Address = "HCM",
            TotalAmount = total,
            IsDeleted = isDeleted,
            OrderItems = [new OrderItem { ProductId = product.Id, Quantity = quantity, TotalAmount = total }]
        };
        Db.Orders.Add(order);
        Db.SaveChanges();
        return order;
    }

    protected void AddRating(Product product, ApplicationUser user, int stars)
    {
        Db.ProductRatings.Add(new ProductRating { ProductId = product.Id, UserId = user.Id, Stars = stars, Comment = "ok" });
        Db.SaveChanges();
    }

    public void Dispose()
    {
        Db.Dispose();
        GC.SuppressFinalize(this);
    }
}
