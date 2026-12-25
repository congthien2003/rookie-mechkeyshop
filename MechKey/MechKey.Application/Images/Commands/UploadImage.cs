using Application.Comoon;
using Application.Interfaces.IServices;
using MediatR;
using Shared.ViewModels.ImageUpload;

namespace Application.Images.Commands;

public class UploadImageCommand : IRequest<Result<UploadFileResponseModel>>
{
    public string Base64String { get; init; } = default!;
}

public class UploadImageValidator
{
    public static void Validate(UploadImageCommand command)
    {
        if (command is null)
            throw new ArgumentNullException(nameof(command));

        if (string.IsNullOrWhiteSpace(command.Base64String))
            throw new InvalidDataException("Image data is required");
    }
}

public class UploadImageHandler : IRequestHandler<UploadImageCommand, Result<UploadFileResponseModel>>
{
    private readonly IImageService _imageService;

    public UploadImageHandler(IImageService imageService)
    {
        _imageService = imageService;
    }

    public async Task<Result<UploadFileResponseModel>> Handle(UploadImageCommand request, CancellationToken ct)
    {
        UploadImageValidator.Validate(request);

        var image = await _imageService.UploadAsync(request.Base64String);

        return Result<UploadFileResponseModel>.Success("Get success", image);
    }
}
