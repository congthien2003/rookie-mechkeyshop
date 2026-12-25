using Application.Comoon;
using Application.Interfaces;
using Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.Users.Commands;

public class DeleteUserCommand : IRequest<Result>
{
    public Guid Id { get; init; }
}

public class DeleteUserHandler : IRequestHandler<DeleteUserCommand, Result>
{
    private readonly IApplicationDbContext _dbContext;

    public DeleteUserHandler(IApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<Result> Handle(DeleteUserCommand request, CancellationToken ct)
    {
        var entity = await _dbContext.ApplicationUsers.FirstOrDefaultAsync(u => u.Id == request.Id && !u.IsDeleted, ct)
            ?? throw new UserNotFoundException();

        entity.IsDeleted = true;
        entity.LastUpdatedAt = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync(ct);

        return Result.Success("Delete user success");
    }
}
