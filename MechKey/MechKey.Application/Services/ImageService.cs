using Application.Events;
using Application.Interfaces.IApiClient.Supabase;
using Application.Interfaces.IServices;
using Domain.Exceptions;
using EventBus;
using Shared.ViewModels.ImageUpload;

namespace Application.Services
{
    public class ImageService : IImageService
    {
        private readonly ISupabaseService _supabaseService;
        private readonly IEventBus _eventBus;

        public ImageService(ISupabaseService supabaseService, IEventBus eventBus)
        {
            _supabaseService = supabaseService;
            _eventBus = eventBus;
        }

        public async Task<UploadFileResponseModel> UploadAsync(string base64DataUri)
        {
            var base64Parts = base64DataUri.Split(',');
            if (base64Parts.Length != 2)
                throw new InvalidDataException("Base64 is invalid");

            var result = await _supabaseService.UploadImage(Convert.FromBase64String(base64Parts[1]));
            if (!result.IsSuccess)
                throw new ProductImageHandleFailedException();

            return result.Data;
        }

        public Task RequestDeleteAsync(string url, CancellationToken cancellationToken = default)
        {
            return _eventBus.PublishAsync(new DeleteImageEvent
            {
                Id = Guid.NewGuid(),
                CreatedAt = DateTime.UtcNow,
                Url = url
            }, cancellationToken);
        }
    }
}
