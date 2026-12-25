using Application.Comoon;
using Application.Interfaces;
using Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Mapping.Interfaces;
using Shared.ViewModels.Auth;

namespace Application.Users.Commands;

public class UpdateUserCommand : IRequest<Result<ApplicationUserModel>>
{
    public Guid Id { get; init; }
    public string Name { get; init; } = default!;
    public string Email { get; init; } = default!;
    public string Phones { get; init; } = default!;
    public string? Address { get; init; }
    public int RoleId { get; init; }
    public bool IsDeleted { get; init; }
}

public class UpdateUserValidator
{
    public static void Validate(UpdateUserCommand command)
    {
        if (command is null)
            throw new ArgumentNullException(nameof(command));

        if (Guid.Equals(command.Id, Guid.Empty))
            throw new UserValidateFailedException("User Id is required");

        if (string.IsNullOrWhiteSpace(command.Name))
            throw new UserValidateFailedException("Name is required");

        if (string.IsNullOrWhiteSpace(command.Email))
            throw new UserValidateFailedException("Email is required");

        if (string.IsNullOrWhiteSpace(command.Phones))
            throw new UserValidateFailedException("Phone number is required");
    }
}

public class UpdateUserHandler : IRequestHandler<UpdateUserCommand, Result<ApplicationUserModel>>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IApplicationUserMapping _userMapping;

    public UpdateUserHandler(IApplicationDbContext dbContext, IApplicationUserMapping userMapping)
    {
        _dbContext = dbContext;
        _userMapping = userMapping;
    }

    public async Task<Result<ApplicationUserModel>> Handle(UpdateUserCommand request, CancellationToken ct)
    {
        UpdateUserValidator.Validate(request);

        var entity = await _dbContext.ApplicationUsers.FirstOrDefaultAsync(u => u.Id == request.Id && !u.IsDeleted, ct)
            ?? throw new UserNotFoundException();

        entity.Name = request.Name;
        entity.Email = request.Email;
        entity.Address = request.Address;
        entity.Phones = request.Phones;
        entity.RoleId = request.RoleId;
        entity.IsDeleted = request.IsDeleted;
        entity.LastUpdatedAt = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync(ct);

        return Result<ApplicationUserModel>.Success("Update user success", _userMapping.ToApplicationUserModel(entity));
    }
}
