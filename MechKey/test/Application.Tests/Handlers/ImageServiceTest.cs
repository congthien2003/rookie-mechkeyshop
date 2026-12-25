using Application.Comoon;
using Application.Events;
using Application.Interfaces.IApiClient.Supabase;
using Application.Services;
using Domain.Exceptions;
using EventBus;
using Moq;
using Shared.ViewModels.ImageUpload;

namespace Application.Test.Handlers;

public class ImageServiceTest
{
    private readonly Mock<ISupabaseService> _supabase = new();
    private readonly Mock<IEventBus> _eventBus = new();

    private ImageService Service => new(_supabase.Object, _eventBus.Object);

    [Fact]
    public async Task UploadAsync_DecodesDataUri()
    {
        var uploaded = new UploadFileResponseModel { PublicUrl = "https://cdn/x" };
        _supabase.Setup(s => s.UploadImage(It.Is<byte[]>(b => b.SequenceEqual(new byte[] { 1, 2, 3 }))))
            .ReturnsAsync(Result<UploadFileResponseModel>.Success("ok", uploaded));

        Assert.Same(uploaded, await Service.UploadAsync("data:image/png;base64,AQID"));
    }

    [Fact]
    public async Task UploadAsync_Throws_ForInvalidDataUri_OrFailedUpload()
    {
        _supabase.Setup(s => s.UploadImage(It.IsAny<byte[]>()))
            .ReturnsAsync(Result<UploadFileResponseModel>.Failure("no", null!));

        await Assert.ThrowsAsync<InvalidDataException>(() => Service.UploadAsync("AQID"));
        await Assert.ThrowsAsync<ProductImageHandleFailedException>(() => Service.UploadAsync("data:image/png;base64,AQID"));
    }

    [Fact]
    public async Task RequestDeleteAsync_PublishesDeleteImageEvent()
    {
        await Service.RequestDeleteAsync("https://cdn/x");

        _eventBus.Verify(b => b.PublishAsync(
            It.Is<DeleteImageEvent>(e => e.Url == "https://cdn/x"), It.IsAny<CancellationToken>()), Times.Once);
    }
}
