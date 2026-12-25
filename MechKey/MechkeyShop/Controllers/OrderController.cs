using Application.Orders.Commands;
using Application.Orders.Queries;
using Domain.Common;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Shared.ViewModels.Order;

namespace MechkeyShop.Controllers
{
    public class OrderController : Controller
    {
        private readonly ISender _sender;

        public OrderController(ISender sender)
        {
            _sender = sender;
        }

        [HttpPost("/api/Order/createOrder")]
        [Authorize(Roles = "2")]
        public async Task<IActionResult> CreateOrder([FromBody] CreateOrderModel model, CancellationToken cancellationToken = default)
        {
            try
            {
                var user = HttpContext.User;
                var id = user.FindFirst("Id")?.Value;

                var result = await _sender.Send(new CreateOrderCommand
                {
                    UserId = Guid.Parse(id),
                    OrderDate = DateTime.UtcNow,
                    TotalAmount = model.TotalAmount,
                    Address = model.Address,
                    Phone = model.Phone,
                    OrderItems = model.OrderItems.ToList()
                }, cancellationToken);
                return Ok(result);
            }
            catch (BaseException ex)
            {
                return BadRequest(ex.Message);
            }

        }

        [HttpGet("/Order/Detail/{id:Guid}")]
        [Authorize(Roles = "2")]
        public async Task<IActionResult> Detail(Guid id, CancellationToken cancellationToken = default)
        {
            var result = await _sender.Send(new GetOrderByIdQuery { Id = id }, cancellationToken);

            return View(result.Data);
        }

        [HttpGet]
        [Authorize(Roles = "2")]
        public async Task<IActionResult> Index(CancellationToken cancellationToken = default)
        {
            var user = HttpContext.User;
            var userId = user.FindFirst("Id")?.Value;

            var result = await _sender.Send(new GetOrderListByUserQuery
            {
                UserId = Guid.Parse(userId),
                SortCol = "createdAt",
                Asc = false
            }, cancellationToken);

            return View(result.Data);
        }
    }
}
