using Application.Comoon;
using Application.Users.Commands;
using Application.Users.Queries;
using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Shared.Common;
using Shared.ViewModels.Auth;

namespace WebAPI.Controllers
{
    [ApiVersion(1)]
    [Route("api/v{v:apiVersion}/users")]
    [ApiController]
    public class ApplicationUserController : ControllerBase
    {
        private readonly ISender _sender;

        public ApplicationUserController(ISender sender)
        {
            _sender = sender;
        }


        [HttpGet("list")]
        /*[Authorize(Roles = "1")]*/
        public async Task<Result<PagedResult<ApplicationUserModel>>> GetListUser(int page = 1, int pageSize = 10, string searchTerm = "", bool isDeleted = false, CancellationToken cancellationToken = default)
        {
            return await _sender.Send(new GetUserListQuery
            {
                PageNumber = page,
                PageSize = pageSize,
                Search = searchTerm
            }, cancellationToken);
        }

        [HttpGet("{id:guid}")]
        public async Task<Result<ApplicationUserModel>> GetById(Guid id, CancellationToken cancellationToken = default)
        {
            return await _sender.Send(new GetUserByIdQuery { Id = id }, cancellationToken);
        }

        [HttpPut("{id:guid}")]
        public async Task<Result<ApplicationUserModel>> UpdateById(Guid id, ApplicationUserModel model, CancellationToken cancellationToken = default)
        {
            return await _sender.Send(new UpdateUserCommand
            {
                Id = model.Id,
                Name = model.Name,
                Email = model.Email,
                Phones = model.Phones,
                Address = model.Address,
                RoleId = model.RoleId,
                IsDeleted = model.IsDeleted
            }, cancellationToken);
        }

        [HttpDelete("{id:guid}")]
        public async Task<Result> DeleteById(Guid id, CancellationToken cancellationToken = default)
        {
            return await _sender.Send(new DeleteUserCommand { Id = id }, cancellationToken);
        }

    }
}
