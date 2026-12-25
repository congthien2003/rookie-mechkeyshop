using Application.Comoon;
using Application.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Common;
using Shared.Mapping.Interfaces;
using Shared.ViewModels.Auth;

namespace Application.Users.Queries;

public class GetUserListQuery : PaginationRequest, IRequest<Result<PagedResult<ApplicationUserModel>>>;

public class GetUserListHandler : IRequestHandler<GetUserListQuery, Result<PagedResult<ApplicationUserModel>>>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IApplicationUserMapping _userMapping;

    public GetUserListHandler(IApplicationDbContext dbContext, IApplicationUserMapping userMapping)
    {
        _dbContext = dbContext;
        _userMapping = userMapping;
    }

    public async Task<Result<PagedResult<ApplicationUserModel>>> Handle(GetUserListQuery request, CancellationToken ct)
    {
        var query = _dbContext.ApplicationUsers.AsNoTracking().Where(u => !u.IsDeleted);

        if (!string.IsNullOrEmpty(request.Search))
        {
            query = query.Where(u => u.Name.Contains(request.Search) || u.Email.Contains(request.Search));
        }

        query = request.Asc
            ? query.OrderBy(u => u.Name).ThenBy(u => u.Id)
            : query.OrderByDescending(u => u.Name).ThenBy(u => u.Id);

        var totalCount = await query.CountAsync(ct);
        var items = await query
            .Paginate(request)
            .ToListAsync(ct);

        return Result<PagedResult<ApplicationUserModel>>.Success("Get List user success",
            PagedResult<ApplicationUserModel>.Create(_userMapping.ToListApplicationUserModel(items), totalCount, request));
    }
}
