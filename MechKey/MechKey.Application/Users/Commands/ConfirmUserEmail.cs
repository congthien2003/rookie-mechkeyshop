using Application.Comoon;
using Application.Interfaces;
using Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.Users.Commands;

public class ConfirmUserEmailCommand : IRequest<Result>
{
    public Guid Id { get; init; }
}

public class ConfirmUserEmailHandler : IRequestHandler<ConfirmUserEmailCommand, Result>
{
    private readonly IApplicationDbContext _dbContext;

    public ConfirmUserEmailHandler(IApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<Result> Handle(ConfirmUserEmailCommand request, CancellationToken ct)
    {
        var entity = await _dbContext.ApplicationUsers.FirstOrDefaultAsync(u => u.Id == request.Id && !u.IsDeleted, ct)
            ?? throw new UserNotFoundException();

        entity.ChangeEmailConfirm(true);
        entity.LastUpdatedAt = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync(ct);

        return Result.Success("Confirm email success");
    }
}
