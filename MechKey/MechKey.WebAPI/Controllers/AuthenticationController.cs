using Application.Auth.Commands;
using Application.Comoon;
using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Shared.ViewModels.Auth;
namespace WebAPI.Controllers
{
    [ApiVersion(1)]
    [Route("api/v{v:apiVersion}/auth")]
    [ApiController]

    public class AuthenticationController : ControllerBase
    {
        private readonly ISender _sender;

        public AuthenticationController(ISender sender)
        {
            _sender = sender;
        }

        [HttpPost("register")]
        public async Task<Result> Register(RegisterModel model, CancellationToken cancellationToken = default)
        {
            if (model is null)
            {
                return Result.Failure("Model is null");
            }
            return await _sender.Send(new RegisterUserCommand
            {
                Name = model.Name,
                Email = model.Email,
                Password = model.Password,
                ConfirmPassword = model.ConfirmPassword,
                Phones = model.Phones,
                Address = model.Address
            }, cancellationToken);
        }

        [HttpPost("login")]
        public async Task<ActionResult<Result>> Login(LoginModel model, CancellationToken cancellationToken = default)
        {
            if (model is null)
            {
                throw new InvalidDataException("Missing login data");
            }
            var result = await _sender.Send(new LoginUserCommand
            {
                Email = model.Email,
                Password = model.Password
            }, cancellationToken);

            // Add Token into Cookies
            Response.Cookies.Append("accessToken", result.Data.AccessToken, new CookieOptions
            {
                HttpOnly = true,  // Prevent JavaScript access
                Secure = true,    // Only send over HTTPS
                Expires = DateTime.UtcNow.AddMinutes(15) // Expiration time
            });

            var user = result.Data.User;
            return Ok(Result<ApplicationUserModel>.Success("Login Success", new ApplicationUserModel()
            {
                Id = user.Id,
                Email = user.Email,
                Name = user.Name,
                Phones = user.Phones,
                Address = user.Address,
                RoleId = user.RoleId,
            }));
        }

        [HttpPost("logout")]
        public async Task<ActionResult<Result>> LogOut(CancellationToken cancellationToken = default)
        {
            Response.Cookies.Delete("accessToken");
            return Ok(Result.Success("Logout Success"));
        }
    }
}