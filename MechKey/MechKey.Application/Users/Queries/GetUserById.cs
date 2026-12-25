using Application.Comoon;
using Application.Interfaces;
using Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Mapping.Interfaces;
using Shared.ViewModels.Auth;

namespace Application.Users.Queries;

public class GetUserByIdQuery : IRequest<Result<ApplicationUserModel>>
{
    public Guid Id { get; init; }
}

public class GetUserByIdHandler : IRequestHandler<GetUserByIdQuery, Result<ApplicationUserModel>>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IApplicationUserMapping _userMapping;

    public GetUserByIdHandler(IApplicationDbContext dbContext, IApplicationUserMapping userMapping)
    {
        _dbContext = dbContext;
        _userMapping = userMapping;
    }

    public async Task<Result<ApplicationUserModel>> Handle(GetUserByIdQuery request, CancellationToken ct)
    {
        var entity = await _dbContext.ApplicationUsers
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == request.Id && !u.IsDeleted, ct)
            ?? throw new UserNotFoundException();

        return Result<ApplicationUserModel>.Success("Get user by id success", _userMapping.ToApplicationUserModel(entity));
    }
}
