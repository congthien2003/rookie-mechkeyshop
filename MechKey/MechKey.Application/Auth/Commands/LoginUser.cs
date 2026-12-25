using Application.Comoon;
using Application.Interfaces;
using Application.Interfaces.IServices;
using Application.Services.Common;
using Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Mapping.Interfaces;
using Shared.ViewModels.Auth;

namespace Application.Auth.Commands;

public class LoginUserCommand : IRequest<Result<LoginResultModel>>
{
    public string Email { get; init; } = default!;
    public string Password { get; init; } = default!;
}

public class LoginUserValidator
{
    public static void Validate(LoginUserCommand command)
    {
        if (command is null)
            throw new ArgumentNullException(nameof(command));

        if (string.IsNullOrWhiteSpace(command.Email))
            throw new UserValidateFailedException("Email is required");

        if (string.IsNullOrWhiteSpace(command.Password))
            throw new UserValidateFailedException("Password is required");

        if (!command.Email.Contains('@'))
            throw new UserValidateFailedException("Email format is invalid");
    }
}

public class LoginUserHandler : IRequestHandler<LoginUserCommand, Result<LoginResultModel>>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IJwtManager _jwtManager;
    private readonly IApplicationUserMapping _userMapping;

    public LoginUserHandler(
        IApplicationDbContext dbContext,
        IJwtManager jwtManager,
        IApplicationUserMapping userMapping)
    {
        _dbContext = dbContext;
        _jwtManager = jwtManager;
        _userMapping = userMapping;
    }

    public async Task<Result<LoginResultModel>> Handle(LoginUserCommand request, CancellationToken ct)
    {
        LoginUserValidator.Validate(request);

        var entity = await _dbContext.ApplicationUsers
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Email == request.Email && !u.IsDeleted, ct);

        if (entity is null || !Hashing.VerifyPassword(request.Password, entity.Password, Convert.FromBase64String(entity.Salting)))
            throw new UserInvalidLoginException();

        if (!entity.IsEmailConfirmed)
            throw new UserNotConfirmEmailException();

        var user = _userMapping.ToApplicationUserModel(entity);

        return Result<LoginResultModel>.Success("Login success", new LoginResultModel
        {
            User = user,
            AccessToken = _jwtManager.GenerateToken(user)
        });
    }
}
