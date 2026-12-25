using Application.Comoon;
using Application.Events;
using Application.Interfaces;
using Application.Services.Common;
using Domain.Entity;
using Domain.Exceptions;
using EventBus;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.Auth.Commands;

public class RegisterUserCommand : IRequest<Result>
{
    public string Name { get; init; } = default!;
    public string Email { get; init; } = default!;
    public string Password { get; init; } = default!;
    public string ConfirmPassword { get; init; } = default!;
    public string Phones { get; init; } = default!;
    public string Address { get; init; } = default!;
}

public class RegisterUserValidator
{
    public static void Validate(RegisterUserCommand command)
    {
        if (command is null)
            throw new ArgumentNullException(nameof(command));

        if (string.IsNullOrWhiteSpace(command.Name))
            throw new UserValidateFailedException("Name is required");

        if (string.IsNullOrWhiteSpace(command.Email))
            throw new UserValidateFailedException("Email is required");

        if (!command.Email.Contains('@'))
            throw new UserValidateFailedException("Email format is invalid");

        if (string.IsNullOrWhiteSpace(command.Password))
            throw new UserValidateFailedException("Password is required");

        if (command.Password.Length < 6)
            throw new UserValidateFailedException("Password must be at least 6 characters");

        if (command.Password != command.ConfirmPassword)
            throw new UserValidateFailedException("Passwords do not match");

        if (string.IsNullOrWhiteSpace(command.Phones))
            throw new UserValidateFailedException("Phone number is required");

        if (string.IsNullOrWhiteSpace(command.Address))
            throw new UserValidateFailedException("Address is required");
    }
}

public class RegisterUserHandler : IRequestHandler<RegisterUserCommand, Result>
{
    // Registration is public, so the role is never taken from the request
    private const int CustomerRoleId = 2;

    private readonly IApplicationDbContext _dbContext;
    private readonly IEventBus _eventBus;

    public RegisterUserHandler(IApplicationDbContext dbContext, IEventBus eventBus)
    {
        _dbContext = dbContext;
        _eventBus = eventBus;
    }

    public async Task<Result> Handle(RegisterUserCommand request, CancellationToken ct)
    {
        RegisterUserValidator.Validate(request);

        if (await _dbContext.ApplicationUsers.AnyAsync(u => u.Phones == request.Phones, ct))
            throw new UserPhoneExistsException();

        if (await _dbContext.ApplicationUsers.AnyAsync(u => u.Email == request.Email && !u.IsDeleted, ct))
            throw new UserEmailExistsException();

        var entity = new ApplicationUser
        {
            Name = request.Name,
            Email = request.Email,
            Password = Hashing.HashPasword(request.Password, out var salt),
            Salting = Convert.ToBase64String(salt),
            Phones = request.Phones,
            Address = request.Address,
            RoleId = CustomerRoleId
        };

        _dbContext.ApplicationUsers.Add(entity);
        await _dbContext.SaveChangesAsync(ct);

        await _eventBus.PublishAsync(new RegisterSuccessEvent
        {
            UserId = entity.Id,
            Email = entity.Email
        }, ct);

        return Result.Success("Register success");
    }
}
