using Application.Comoon;
using Application.Interfaces.IApiClient.Supabase;
using MediatR;

namespace Application.Images.Commands;

public class DeleteImageCommand : IRequest<Result>
{
    public string Url { get; init; } = default!;
}

public class DeleteImageHandler : IRequestHandler<DeleteImageCommand, Result>
{
    private readonly ISupabaseService _supabaseService;

    public DeleteImageHandler(ISupabaseService supabaseService)
    {
        _supabaseService = supabaseService;
    }

    public async Task<Result> Handle(DeleteImageCommand request, CancellationToken ct)
    {
        return await _supabaseService.DeleteImage(request.Url)
            ? Result.Success("Delete image success")
            : Result.Failure("Delete image failed");
    }
}
