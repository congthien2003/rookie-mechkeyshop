using Application.Comoon;
using Application.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Common;
using Shared.Mapping.Interfaces;
using Shared.ViewModels.Auth;

namespace Application.Users.Queries;

public class GetUserListQuery : IRequest<Result<PagedResult<ApplicationUserModel>>>
{
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 10;
    public string SearchTerm { get; init; } = "";
}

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

        if (!string.IsNullOrEmpty(request.SearchTerm))
        {
            query = query.Where(u => u.Name.Contains(request.SearchTerm) || u.Email.Contains(request.SearchTerm));
        }

        var totalCount = await query.CountAsync(ct);
        var items = await query
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(ct);

        return Result<PagedResult<ApplicationUserModel>>.Success("Get List user success", new PagedResult<ApplicationUserModel>
        {
            Items = _userMapping.ToListApplicationUserModel(items),
            TotalItems = totalCount,
            Page = request.Page,
            PageSize = request.PageSize,
            TotalPages = (int)Math.Ceiling(totalCount / (double)request.PageSize)
        });
    }
}
