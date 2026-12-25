using Application.Orders.Commands;
using Application.Orders.Queries;
using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Shared.ViewModels.Order;

namespace WebAPI.Controllers
{
    [ApiVersion(1)]
    [Route("api/v{v:apiVersion}/orders")]
    [ApiController]
    public class OrderController : ControllerBase
    {
        private readonly ISender _sender;

        public OrderController(ISender sender)
        {
            _sender = sender;
        }

        [HttpGet("list")]
        public async Task<IActionResult> GetList(
            int page = 1,
            int pageSize = 10,
            string searchTerm = "",
            string startDate = "",
            string endDate = "",
            string sortCol = "",
            bool asc = true,
            CancellationToken cancellationToken = default)
        {
            var result = await _sender.Send(new GetOrderListQuery
            {
                PageNumber = page,
                PageSize = pageSize,
                Search = searchTerm,
                StartDate = startDate,
                EndDate = endDate,
                SortCol = sortCol,
                Asc = asc
            }, cancellationToken);
            return Ok(result);
        }

        [HttpGet("{id:guid}")]
        public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken = default)
        {
            var result = await _sender.Send(new GetOrderByIdQuery { Id = id }, cancellationToken);
            return Ok(result.Data);
        }

        [HttpPut]
        public async Task<IActionResult> Update(UpdateInfoOrderModel model, CancellationToken cancellationToken = default)
        {
            var result = await _sender.Send(new UpdateOrderCommand
            {
                Id = model.Id,
                Status = model.Status,
                Address = model.Address,
                Phone = model.Phone
            }, cancellationToken);
            return Ok(result.Data);
        }

        [HttpDelete("{id:guid}")]
        public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken = default)
        {
            var result = await _sender.Send(new DeleteOrderCommand { Id = id }, cancellationToken);
            return Ok(result.IsSuccess);
        }
    }
}
