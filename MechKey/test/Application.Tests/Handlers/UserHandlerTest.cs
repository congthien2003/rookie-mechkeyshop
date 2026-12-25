using Application.Auth.Commands;
using Application.Events;
using Application.Interfaces.IServices;
using Application.Services.Common;
using Application.Users.Commands;
using Application.Users.Queries;
using Domain.Entity;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Moq;
using Shared.ViewModels.Auth;

namespace Application.Test.Handlers;

public class UserHandlerTest : HandlerTestBase
{
    private readonly Mock<IJwtManager> _jwtManager = new();

    private static RegisterUserCommand NewRegistration(string email = "new@test.com", string phone = "0933333333") => new()
    {
        Name = "New User", Email = email, Password = "secret1", ConfirmPassword = "secret1", Phones = phone, Address = "HCM"
    };

    private ApplicationUser AddLoginUser(bool confirmed = true, bool deleted = false)
    {
        var user = AddUser("login@test.com", isDeleted: deleted);
        user.Password = Hashing.HashPasword("secret1", out var salt);
        user.Salting = Convert.ToBase64String(salt);
        user.IsEmailConfirmed = confirmed;
        Db.SaveChanges();
        return user;
    }

    private Task<Comoon.Result<LoginResultModel>> Login(string password = "secret1") =>
        new LoginUserHandler(Db, _jwtManager.Object, UserMapping)
            .Handle(new LoginUserCommand { Email = "login@test.com", Password = password }, default);

    [Fact]
    public async Task Register_PersistsWholeProfileAsCustomer_AndPublishesEvent()
    {
        var result = await new RegisterUserHandler(Db, EventBus.Object).Handle(NewRegistration(), default);

        Assert.True(result.IsSuccess);
        var user = await Db.ApplicationUsers.AsNoTracking().SingleAsync();
        Assert.Equal(("New User", "0933333333", "HCM", 2), (user.Name, user.Phones, user.Address, user.RoleId));
        Assert.True(Hashing.VerifyPassword("secret1", user.Password, Convert.FromBase64String(user.Salting)));
        EventBus.Verify(b => b.PublishAsync(
            It.Is<RegisterSuccessEvent>(e => e.UserId == user.Id && e.Email == user.Email), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Register_Throws_ForDuplicatesAndInvalidInput()
    {
        AddUser("taken@test.com", "0911111111");
        var handler = new RegisterUserHandler(Db, EventBus.Object);

        await Assert.ThrowsAsync<UserEmailExistsException>(() => handler.Handle(NewRegistration(email: "taken@test.com"), default));
        await Assert.ThrowsAsync<UserPhoneExistsException>(() => handler.Handle(NewRegistration(phone: "0911111111"), default));
        await Assert.ThrowsAsync<UserValidateFailedException>(() => handler.Handle(NewRegistration(email: "invalid"), default));
    }

    [Fact]
    public async Task Login_ReturnsUserAndToken()
    {
        var user = AddLoginUser();
        _jwtManager.Setup(j => j.GenerateToken(It.Is<ApplicationUserModel>(m => m.Id == user.Id))).Returns("jwt");

        var result = await Login();

        Assert.Equal("jwt", result.Data.AccessToken);
        Assert.Equal(user.Id, result.Data.User.Id);
    }

    [Fact]
    public async Task Login_Throws_WhenPasswordIsWrong()
    {
        AddLoginUser();
        await Assert.ThrowsAsync<UserInvalidLoginException>(() => Login("wrong-password"));
    }

    [Fact]
    public async Task Login_Throws_WhenEmailNotConfirmed()
    {
        AddLoginUser(confirmed: false);
        await Assert.ThrowsAsync<UserNotConfirmEmailException>(() => Login());
    }

    [Fact]
    public async Task Login_Throws_WhenUserIsDeleted()
    {
        AddLoginUser(deleted: true);
        await Assert.ThrowsAsync<UserInvalidLoginException>(() => Login());
    }

    [Fact]
    public async Task UpdateUser_And_ConfirmEmail_PersistChanges()
    {
        var user = AddUser();

        var updated = await new UpdateUserHandler(Db, UserMapping).Handle(new UpdateUserCommand
        {
            Id = user.Id, Name = "Renamed", Email = "renamed@test.com", Phones = "0944444444", Address = "HN", RoleId = 1
        }, default);
        await new ConfirmUserEmailHandler(Db).Handle(new ConfirmUserEmailCommand { Id = user.Id }, default);

        Assert.Equal("Renamed", updated.Data.Name);
        var saved = await Db.ApplicationUsers.AsNoTracking().SingleAsync();
        Assert.Equal(1, saved.RoleId);
        Assert.True(saved.IsEmailConfirmed);
    }

    [Fact]
    public async Task DeleteUser_SoftDeletes_AndHidesUserFromQueries()
    {
        var user = AddUser("gone@test.com");
        AddUser("stay@test.com");

        await new DeleteUserHandler(Db).Handle(new DeleteUserCommand { Id = user.Id }, default);

        var list = await new GetUserListHandler(Db, UserMapping).Handle(new GetUserListQuery { SearchTerm = "test.com" }, default);
        Assert.Equal("stay@test.com", Assert.Single(list.Data.Items).Email);
        await Assert.ThrowsAsync<UserNotFoundException>(() =>
            new GetUserByIdHandler(Db, UserMapping).Handle(new GetUserByIdQuery { Id = user.Id }, default));
    }
}
