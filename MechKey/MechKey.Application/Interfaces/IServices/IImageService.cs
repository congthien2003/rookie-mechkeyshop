using Shared.ViewModels.ImageUpload;

namespace Application.Interfaces.IServices
{
    /// <summary>Image storage logic shared by command handlers.</summary>
    public interface IImageService
    {
        /// <summary>Uploads an image given as a data URI (<c>data:image/png;base64,...</c>).</summary>
        Task<UploadFileResponseModel> UploadAsync(string base64DataUri);

        /// <summary>Queues deletion of an uploaded image; a consumer removes it from the storage.</summary>
        Task RequestDeleteAsync(string url, CancellationToken cancellationToken = default);
    }
}
