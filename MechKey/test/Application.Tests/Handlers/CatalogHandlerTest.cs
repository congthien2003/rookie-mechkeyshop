using Application.Catalog.Categories.Commands;
using Application.Catalog.Categories.Queries;
using Application.Catalog.Products.Commands;
using Application.Catalog.Products.Queries;
using Application.Catalog.Queries;
using Application.Interfaces;
using Application.Interfaces.IServices;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shared.Common;
using Shared.Mapping.Implementations;
using Shared.ViewModels.Category;
using Shared.ViewModels.ImageUpload;

namespace Application.Test.Handlers;

public class CatalogHandlerTest : HandlerTestBase
{
    [Fact]
    public async Task CreateThenUpdateCategory_PersistsAndClearsCache()
    {
        var created = await new CreateCategoryHandler(Db, Redis.Object, CategoryMapping)
            .Handle(new CreateCategoryCommand { Name = "Keyboards" }, default);
        await new UpdateCategoryHandler(Db, Redis.Object, CategoryMapping, NullLogger<UpdateCategoryHandler>.Instance)
            .Handle(new UpdateCategoryCommand { Id = created.Data.Id, Name = "Switches" }, default);

        var loaded = await new GetCategoryByIdHandler(Db, CategoryMapping, NullLogger<GetCategoryByIdHandler>.Instance)
            .Handle(new GetCategoryByIdQuery { Id = created.Data.Id }, default);

        Assert.Equal("Keyboards", created.Data.Name);
        Assert.Equal("Switches", loaded.Data.Name);
        Redis.Verify(r => r.RemoveByPrefixAsync("category", It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task GetCategoryList_FiltersBySearchTermAndPages()
    {
        AddCategory("Keyboard A");
        AddCategory("Keyboard B");
        AddCategory("Switch");

        var result = await new GetCategoryListHandler(Db, Redis.Object, CategoryMapping)
            .Handle(new GetCategoryListQuery { Search = "Keyboard", PageNumber = 2, PageSize = 1 }, default);

        Assert.Equal("Keyboard B", Assert.Single(result.Data.Items).Name);
        Assert.Equal(2, result.Data.TotalPages);
    }

    [Fact]
    public void CategoryValidators_Throw_WhenNameIsEmpty()
    {
        Assert.Throws<CategoryInvalidDataException>(() => CreateCategoryValidator.Validate(new() { Name = "" }));
        Assert.Throws<CategoryInvalidDataException>(() => UpdateCategoryValidator.Validate(new() { Id = Guid.NewGuid(), Name = "" }));
    }

    [Theory]
    [InlineData("", 1, "data", "Product's name is required")]
    [InlineData("GMK67", 1, "", "Product's image data is required")]
    [InlineData("GMK67", -1, "data", "Price must be positive")]
    public void CreateProductValidator_Throws_ForInvalidData(string name, double price, string imageData, string message)
    {
        var exception = Assert.Throws<ProductInvalidDataException>(() => CreateProductValidator.Validate(new()
        {
            Name = name, Price = price, ImageData = imageData, CategoryId = Guid.NewGuid()
        }));

        Assert.Equal(message, exception.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public void CreateProductRatingValidator_Throws_ForInvalidStars(int stars)
    {
        Assert.Throws<ProductRatingInvalidDataException>(() => CreateProductRatingValidator.Validate(new()
        {
            Stars = stars, Comment = "ok", Name = "Alice", ProductId = Guid.NewGuid(), UserId = Guid.NewGuid()
        }));
    }

    [Fact]
    public async Task CreateProductRating_PersistsRating()
    {
        var product = AddProduct(AddCategory());
        var user = AddUser();

        var result = await new CreateProductRatingHandler(Db).Handle(new CreateProductRatingCommand
        {
            ProductId = product.Id, UserId = user.Id, Name = user.Name, Stars = 5, Comment = "great"
        }, default);

        Assert.True(result.IsSuccess);
        Assert.Equal(5, (await Db.ProductRatings.AsNoTracking().SingleAsync()).Stars);
    }

    [Fact]
    public async Task DeleteCategory_SoftDeletes_AndKeepsProducts()
    {
        var category = AddCategory();
        AddProduct(category);
        var handler = new DeleteCategoryHandler(Db, Redis.Object, NullLogger<DeleteCategoryHandler>.Instance);

        await handler.Handle(new DeleteCategoryCommand { Id = category.Id }, default);

        Assert.True((await Db.Categories.AsNoTracking().SingleAsync()).IsDeleted);
        Assert.Equal(1, await Db.Products.CountAsync());
        Redis.Verify(r => r.RemoveByPrefixAsync("category", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CategoryByIdHandlers_Throw_WhenCategoryIsSoftDeleted()
    {
        var id = AddCategory(isDeleted: true).Id;

        await Assert.ThrowsAsync<CategoryNotFoundException>(() =>
            new GetCategoryByIdHandler(Db, CategoryMapping, NullLogger<GetCategoryByIdHandler>.Instance)
                .Handle(new GetCategoryByIdQuery { Id = id }, default));
        await Assert.ThrowsAsync<CategoryNotFoundException>(() =>
            new UpdateCategoryHandler(Db, Redis.Object, CategoryMapping, NullLogger<UpdateCategoryHandler>.Instance)
                .Handle(new UpdateCategoryCommand { Id = id, Name = "x" }, default));
        await Assert.ThrowsAsync<CategoryNotFoundException>(() =>
            new DeleteCategoryHandler(Db, Redis.Object, NullLogger<DeleteCategoryHandler>.Instance)
                .Handle(new DeleteCategoryCommand { Id = id }, default));
    }

    [Fact]
    public async Task GetCategoryList_TotalItems_ExcludesSoftDeleted()
    {
        AddCategory("A");
        AddCategory("B", isDeleted: true);

        var result = await new GetCategoryListHandler(Db, Redis.Object, CategoryMapping)
            .Handle(new GetCategoryListQuery(), default);

        Assert.Equal("A", Assert.Single(result.Data.Items).Name);
        Assert.Equal(1, result.Data.TotalItems);
    }

    [Fact]
    public async Task GetProductList_ExcludesSoftDeleted_AndIncludesCategoryAndRating()
    {
        var category = AddCategory();
        var product = AddProduct(category);
        AddProduct(category, "Deleted", isDeleted: true);
        AddRating(product, AddUser(), stars: 4);
        Db.ChangeTracker.Clear();

        var result = await new GetProductListHandler(Db, Redis.Object, ProductMapping)
            .Handle(new GetProductListQuery(), default);

        var item = Assert.Single(result.Data.Items);
        Assert.Equal(category.Name, item.CategoryName);
        Assert.Equal(4, item.TotalRating);
        Assert.Equal(1, result.Data.TotalItems);
    }

    [Fact]
    public async Task GetBestSeller_ExcludesSoftDeleted_AndIncludesRating()
    {
        var category = AddCategory();
        var product = AddProduct(category);
        AddProduct(category, "Deleted", isDeleted: true, sellCount: 99);
        AddRating(product, AddUser(), stars: 5);
        Db.ChangeTracker.Clear();

        var result = await new GetBestSellerProductsHandler(Db, ProductMapping, NullLogger<GetBestSellerProductsHandler>.Instance)
            .Handle(new GetBestSellerProductsQuery(), default);

        var item = Assert.Single(result.Data);
        Assert.Equal(product.Id, item.Id);
        Assert.Equal(5, item.TotalRating);
    }

    [Fact]
    public async Task GetProductById_IncludesRating_AndThrowsWhenSoftDeleted()
    {
        var category = AddCategory();
        var product = AddProduct(category);
        var deleted = AddProduct(category, "Deleted", isDeleted: true);
        AddRating(product, AddUser(), stars: 3);
        Db.ChangeTracker.Clear();
        var handler = new GetProductByIdHandler(Db, ProductMapping, NullLogger<GetProductByIdHandler>.Instance);

        var result = await handler.Handle(new GetProductByIdQuery { Id = product.Id }, default);

        Assert.Equal(3, result.Data.TotalRating);
        Assert.Equal(category.Name, result.Data.CategoryName);
        await Assert.ThrowsAsync<ProductNotFoundException>(() =>
            handler.Handle(new GetProductByIdQuery { Id = deleted.Id }, default));
    }

    [Fact]
    public async Task DeleteProduct_SoftDeletes()
    {
        var product = AddProduct(AddCategory());

        await new DeleteProductHandler(Db, Redis.Object, NullLogger<DeleteProductHandler>.Instance)
            .Handle(new DeleteProductCommand { Id = product.Id }, default);

        Assert.True((await Db.Products.AsNoTracking().SingleAsync()).IsDeleted);
    }

    [Fact]
    public async Task UpdateProduct_WithNewImage_DeletesOldImageNotNewOne()
    {
        var product = AddProduct(AddCategory());
        product.ImageUrl = "https://cdn/old";
        await Db.SaveChangesAsync();
        var images = new Mock<IImageService>();
        images.Setup(i => i.UploadAsync("data:image/png;base64,AAAA"))
            .ReturnsAsync(new UploadFileResponseModel { PublicUrl = "https://cdn/new" });

        var result = await new UpdateProductHandler(
                Db, Redis.Object, images.Object, ProductMapping, NullLogger<UpdateProductHandler>.Instance)
            .Handle(new UpdateProductCommand
            {
                Id = product.Id,
                Name = "Renamed",
                Price = 5,
                CategoryId = product.CategoryId,
                ImageData = "data:image/png;base64,AAAA"
            }, default);

        Assert.Equal("https://cdn/new", result.Data.ImageUrl);
        Assert.Equal("Renamed", result.Data.Name);
        images.Verify(i => i.RequestDeleteAsync("https://cdn/old", It.IsAny<CancellationToken>()), Times.Once);
        images.Verify(i => i.RequestDeleteAsync("https://cdn/new", It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateProduct_PersistsWithUploadedImage_AndClearsCache()
    {
        var category = AddCategory();
        var images = NewImageService();

        var result = await new CreateProductHandler(
                Db, images.Object, Redis.Object, ProductMapping, NullLogger<CreateProductHandler>.Instance)
            .Handle(NewProduct(category.Id), default);

        Assert.Equal("https://cdn/new", (await Db.Products.AsNoTracking().SingleAsync(p => p.Id == result.Data.Id)).ImageUrl);
        Redis.Verify(r => r.RemoveByPrefixAsync("product", It.IsAny<CancellationToken>()), Times.Once);
        images.Verify(i => i.RequestDeleteAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateProduct_DeletesUploadedImage_WhenSaveFails()
    {
        var images = NewImageService();
        var failingDb = new Mock<IApplicationDbContext>();
        failingDb.Setup(d => d.Products).Returns(Db.Products);
        failingDb.Setup(d => d.SaveChangesAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new DbUpdateException());

        await Assert.ThrowsAsync<ProductHandleFailedException>(() => new CreateProductHandler(
                failingDb.Object, images.Object, Redis.Object, ProductMapping, NullLogger<CreateProductHandler>.Instance)
            .Handle(NewProduct(Guid.NewGuid()), default));

        images.Verify(i => i.RequestDeleteAsync("https://cdn/new", It.IsAny<CancellationToken>()), Times.Once);
    }

    private static CreateProductCommand NewProduct(Guid categoryId) => new()
    {
        Name = "GMK67", Price = 1, CategoryId = categoryId, ImageData = "data:image/png;base64,AAAA"
    };

    private static Mock<IImageService> NewImageService()
    {
        var images = new Mock<IImageService>();
        images.Setup(i => i.UploadAsync(It.IsAny<string>()))
            .ReturnsAsync(new UploadFileResponseModel { PublicUrl = "https://cdn/new" });
        return images;
    }

    [Fact]
    public async Task CreateProductRating_Throws_WhenUserAlreadyRated_OrProductDeleted()
    {
        var category = AddCategory();
        var product = AddProduct(category);
        var deleted = AddProduct(category, "Deleted", isDeleted: true);
        var user = AddUser();
        AddRating(product, user, 5);
        var handler = new CreateProductRatingHandler(Db);

        await Assert.ThrowsAsync<ProductRatingUserRatedException>(() => handler.Handle(NewRating(product.Id), default));
        await Assert.ThrowsAsync<ProductNotFoundException>(() => handler.Handle(NewRating(deleted.Id), default));

        CreateProductRatingCommand NewRating(Guid productId) => new()
        {
            ProductId = productId, UserId = user.Id, Name = user.Name, Stars = 4, Comment = "nice"
        };
    }

    [Fact]
    public async Task GetProductRatings_ReturnsUserName()
    {
        var product = AddProduct(AddCategory());
        AddRating(product, AddUser(name: "Alice"), 5);
        Db.ChangeTracker.Clear();

        var result = await new GetProductRatingsHandler(Db, new ProductRatingMapping())
            .Handle(new GetProductRatingsQuery { ProductId = product.Id }, default);

        Assert.Equal("Alice", Assert.Single(result.Data.Items).Name);
    }

    [Fact]
    public async Task GetProductRatings_DefaultsToFourNewestFirst_AndReturnsRequestedPage()
    {
        var product = AddProduct(AddCategory());
        for (var stars = 1; stars <= 5; stars++) AddRating(product, AddUser(), stars);
        var handler = new GetProductRatingsHandler(Db, new ProductRatingMapping());

        var first = await handler.Handle(new GetProductRatingsQuery { ProductId = product.Id }, default);
        var second = await handler.Handle(new GetProductRatingsQuery { ProductId = product.Id, PageNumber = 2 }, default);

        Assert.Equal([5, 4, 3, 2], first.Data.Items.Select(r => r.Stars));
        Assert.Equal(1, Assert.Single(second.Data.Items).Stars);
        Assert.Equal((2, 4, 5, 2), (second.Data.Page, second.Data.PageSize, second.Data.TotalItems, second.Data.TotalPages));
    }

    [Fact]
    public async Task GetCategoryList_CachesEachSearchAndDirectionSeparately()
    {
        var keys = new List<string>();
        Redis.Setup(r => r.Get<PagedResult<CategoryModel>>(It.IsAny<string>())).Callback<string>(keys.Add);
        AddCategory("A");
        AddCategory("B");
        var handler = new GetCategoryListHandler(Db, Redis.Object, CategoryMapping);

        await handler.Handle(new GetCategoryListQuery(), default);
        await handler.Handle(new GetCategoryListQuery { Search = "A" }, default);
        var descending = await handler.Handle(new GetCategoryListQuery { Asc = false }, default);

        Assert.Equal(["B", "A"], descending.Data.Items.Select(c => c.Name));
        Assert.Equal(3, keys.Distinct().Count());
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(-1, -5)]
    public void PaginationRequest_ClampsToFirstPageAndAtLeastOneItem(int pageNumber, int pageSize)
    {
        var query = new GetProductListQuery { PageNumber = pageNumber, PageSize = pageSize };

        Assert.Equal((1, 1), (query.PageNumber, query.PageSize));
    }

    [Fact]
    public async Task GetDashboard_ExcludesSoftDeleted()
    {
        var product = AddProduct(AddCategory());
        var user = AddUser();
        AddOrder(user, product, total: 200);
        AddOrder(user, product, total: 999, isDeleted: true);

        var result = await new GetDashboardHandler(Db, NullLogger<GetDashboardHandler>.Instance)
            .Handle(new GetDashboardQuery(), default);

        Assert.Equal(200, result.Data.TotalRevenue);
        Assert.Equal(1, result.Data.TotalOrderCount);
    }
}
