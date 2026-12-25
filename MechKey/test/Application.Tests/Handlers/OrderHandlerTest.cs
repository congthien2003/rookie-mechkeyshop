using Application.Events;
using Application.Interfaces;
using Application.Interfaces.IServices;
using Application.Orders.Commands;
using Application.Orders.Queries;
using Application.Services;
using Domain.Entity;
using Domain.Enum;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Moq;
using Shared.Mapping.Implementations;
using Shared.ViewModels.Order;

namespace Application.Test.Handlers;

public class OrderHandlerTest : HandlerTestBase
{
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly Mock<IProductSalesTracker> _salesTracker = new();

    private CreateOrderHandler CreateHandler() =>
        new(Db, _unitOfWork.Object, EventBus.Object, OrderMapping, new OrderItemMapping());

    private static CreateOrderCommand NewOrder(Guid userId, Guid productId, int quantity = 2) => new()
    {
        UserId = userId,
        TotalAmount = 200,
        Phone = "0900000000",
        Address = "HCM",
        OrderItems = [new CreateOrderItemViewModel { ProductId = productId, Quantity = quantity, TotalAmount = 200 }]
    };

    [Fact]
    public async Task CreateOrder_PersistsOrder_CommitsAndPublishesEventWithCustomerInfo()
    {
        var user = AddUser();
        var product = AddProduct(AddCategory());
        OrderCreatedEvent? published = null;
        EventBus.Setup(b => b.PublishAsync(It.IsAny<OrderCreatedEvent>(), It.IsAny<CancellationToken>()))
            .Callback<OrderCreatedEvent, CancellationToken>((e, _) => published = e);

        var result = await CreateHandler().Handle(NewOrder(user.Id, product.Id), default);

        Assert.True(result.IsSuccess);
        Assert.Equal(OrderStatus.Pending, result.Data.Status);
        Assert.Equal(1, await Db.OrderItems.CountAsync(i => i.OrderId == result.Data.Id));
        Assert.Equal(user.Email, published!.OrderModel.Email);
        _unitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreateOrder_RollsBack_WhenPublishFails()
    {
        var user = AddUser();
        var product = AddProduct(AddCategory());
        EventBus.Setup(b => b.PublishAsync(It.IsAny<OrderCreatedEvent>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new TimeoutException());

        await Assert.ThrowsAsync<TimeoutException>(() => CreateHandler().Handle(NewOrder(user.Id, product.Id), default));

        _unitOfWork.Verify(u => u.RollbackAsync(It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateOrder_Throws_ForInsufficientStock_UnknownProduct_AndEmptyCart()
    {
        var user = AddUser();
        var product = AddProduct(AddCategory(), stock: 1);

        await Assert.ThrowsAsync<InsufficientStockException>(() =>
            CreateHandler().Handle(NewOrder(user.Id, product.Id), default));
        await Assert.ThrowsAsync<ProductNotFoundException>(() =>
            CreateHandler().Handle(NewOrder(user.Id, Guid.NewGuid()), default));
        await Assert.ThrowsAsync<OrderValidateFailedException>(() =>
            CreateHandler().Handle(new CreateOrderCommand { UserId = user.Id }, default));
        Assert.Empty(Db.Orders);
    }

    [Fact]
    public async Task UpdateOrder_TracksSales_OnlyWhenBecomingAccepted()
    {
        var order = AddOrder(AddUser(), AddProduct(AddCategory()));
        var handler = new UpdateOrderHandler(Db, _salesTracker.Object, OrderMapping);
        var command = new UpdateOrderCommand { Id = order.Id, Status = (int)OrderStatus.Accepted, Address = "HN", Phone = "0911111111" };

        var result = await handler.Handle(command, default);
        await handler.Handle(command, default);

        Assert.Equal(OrderStatus.Accepted, result.Data.Status);
        Assert.Equal("HN", (await Db.Orders.AsNoTracking().SingleAsync()).Address);
        _salesTracker.Verify(t => t.ProductIncreaseSellCount(
            It.IsAny<IEnumerable<OrderItem>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UpdateOrder_WhenAccepted_SavesStockAndSellCount_SkippingDeletedProducts()
    {
        var category = AddCategory();
        var product = AddProduct(category, stock: 10, sellCount: 3);
        var deleted = AddProduct(category, "Deleted", isDeleted: true, stock: 10);
        var order = AddOrder(AddUser(), product, quantity: 2);
        order.OrderItems.Add(new OrderItem { ProductId = product.Id, Quantity = 1 });
        order.OrderItems.Add(new OrderItem { ProductId = deleted.Id, Quantity = 5 });
        await Db.SaveChangesAsync();
        Db.ChangeTracker.Clear();

        await new UpdateOrderHandler(Db, new ProductSalesTracker(Db), OrderMapping).Handle(
            new UpdateOrderCommand { Id = order.Id, Status = (int)OrderStatus.Accepted, Address = "HN", Phone = "0911111111" }, default);

        var products = await Db.Products.AsNoTracking().ToDictionaryAsync(p => p.Id);
        Assert.Equal((7, 6), (products[product.Id].Stock, products[product.Id].SellCount));
        Assert.Equal(10, products[deleted.Id].Stock);
    }

    [Fact]
    public async Task DeleteOrder_SoftDeletes_AndThrowsOnSecondCall()
    {
        var order = AddOrder(AddUser(), AddProduct(AddCategory()));
        var handler = new DeleteOrderHandler(Db);

        Assert.True((await handler.Handle(new DeleteOrderCommand { Id = order.Id }, default)).IsSuccess);

        Assert.True((await Db.Orders.AsNoTracking().SingleAsync()).IsDeleted);
        await Assert.ThrowsAsync<OrderNotFoundException>(() =>
            handler.Handle(new DeleteOrderCommand { Id = order.Id }, default));
    }

    [Fact]
    public async Task GetOrderById_ReturnsItemsWithProduct_AndThrowsWhenMissing()
    {
        var user = AddUser();
        var product = AddProduct(AddCategory());
        var order = AddOrder(user, product);
        Db.ChangeTracker.Clear();
        var handler = new GetOrderByIdHandler(Db, OrderMapping);

        var result = await handler.Handle(new GetOrderByIdQuery { Id = order.Id }, default);

        Assert.Equal(user.Email, result.Data.Email);
        Assert.Equal(product.Name, Assert.Single(result.Data.OrderItems).ProductName);
        await Assert.ThrowsAsync<OrderNotFoundException>(() =>
            handler.Handle(new GetOrderByIdQuery { Id = Guid.NewGuid() }, default));
    }

    [Fact]
    public async Task GetOrderList_FiltersSortsAndPages()
    {
        var product = AddProduct(AddCategory());
        var alice = AddUser("alice@test.com", "0911111111", "Alice");
        var bob = AddUser("bob@test.com", "0922222222", "Bob");
        AddOrder(alice, product, total: 100);
        AddOrder(alice, product, total: 300);
        AddOrder(alice, product, total: 900, isDeleted: true);
        AddOrder(bob, product, total: 200);

        var result = await new GetOrderListHandler(Db).Handle(new GetOrderListQuery
        {
            SearchTerm = "Alice",
            SortCol = "amount",
            Asc = false,
            PageSize = 1
        }, default);

        Assert.Equal(300, Assert.Single(result.Data.Items).TotalAmount);
        Assert.Equal(2, result.Data.TotalItems);
        Assert.Equal(2, result.Data.TotalPages);
    }

    [Fact]
    public async Task GetOrderListByUser_ReturnsOnlyThatUsersOrders()
    {
        var product = AddProduct(AddCategory());
        var alice = AddUser("alice@test.com");
        var bob = AddUser("bob@test.com");
        var order = AddOrder(alice, product);
        AddOrder(bob, product);

        var result = await new GetOrderListByUserHandler(Db, OrderMapping)
            .Handle(new GetOrderListByUserQuery { UserId = alice.Id, SortCol = "createdAt", Asc = false }, default);

        Assert.Equal(order.Id, Assert.Single(result.Data).Id);
    }
}
