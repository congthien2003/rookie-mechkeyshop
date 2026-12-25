using Application.Interfaces.IApiClient.Redis;
using Application.Interfaces.IApiClient.Smtp;
using Application.Orders.Commands;
using Application.Orders.Queries;
using Asp.Versioning;
using Constracts.Events;
using EventBus;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Shared.ViewModels.Order;
using Shared.ViewModels.Product;

namespace WebAPI.Controllers
{
    [ApiVersion(1)]
    [Route("api/v{v:apiVersion}/test")]
    [ApiController]
    public class TestController : ControllerBase
    {
        private readonly ISender sender;
        private readonly IEmailService emailService;
        private readonly IRedisService redisService;
        private readonly IEventBus eventBus;

        public TestController(ISender sender, IEmailService emailService, IRedisService redisService, IEventBus eventBus)
        {
            this.sender = sender;
            this.emailService = emailService;
            this.redisService = redisService;
            this.eventBus = eventBus;
        }

        [MapToApiVersion(1)]
        [HttpPost]
        public IActionResult CreateProduct(ProductModel model)
        {
            return Ok(model);
        }

        [HttpPost("createOrder")]
        [Authorize(Roles = "2")]
        public async Task<IActionResult> CreateOrder(CreateOrderModel model, CancellationToken cancellationToken = default)
        {
            var user = HttpContext.User;
            var id = user.FindFirst("Id")?.Value;

            model.UserId = Guid.Parse(id);

            await sender.Send(new CreateOrderCommand
            {
                UserId = model.UserId,
                OrderDate = model.OrderDate,
                TotalAmount = model.TotalAmount,
                Address = model.Address,
                Phone = model.Phone,
                OrderItems = model.OrderItems.ToList()
            }, cancellationToken);
            return Ok(model);
        }

        [HttpPost("updateOrder")]
        public async Task<IActionResult> UpdateOrder(UpdateInfoOrderModel model, CancellationToken cancellationToken = default)
        {
            await sender.Send(new UpdateOrderCommand
            {
                Id = model.Id,
                Status = model.Status,
                Address = model.Address,
                Phone = model.Phone
            }, cancellationToken);
            return Ok(model);
        }

        [MapToApiVersion(1)]
        [HttpGet("getOrder")]
        public async Task<IActionResult> GetOrder(Guid id, CancellationToken cancellationToken = default)
        {
            var result = await sender.Send(new GetOrderByIdQuery { Id = id }, cancellationToken);
            return Ok(result.Data);
        }

        [HttpPost("email")]
        public async Task<IActionResult> SendEmail(CancellationToken cancellationToken = default)
        {
            var result = emailService.SendEmailConfirm("buicongthien.01@gmail.com", "123456");
            return Ok(result);
        }

        [HttpPost("order-created")]
        public async Task<IActionResult> SendEmail(OrderModel order, CancellationToken cancellationToken = default)
        {
            var result = emailService.SendEmailOrder("buicongthien.01@gmail.com", order);
            return Ok(result);
        }

        [HttpPost("clear-cache")]
        public async Task<IActionResult> Clear(string key, CancellationToken token = default)
        {
            await redisService.RemoveByPrefixAsync(key, token);
            return Ok();
        }

        [HttpGet("test-event")]
        public async Task<IActionResult> TestEmailRegister(CancellationToken token)
        {
            await eventBus.PublishAsync(new RegisterSuccessEvent
            {
                CreatedAt = DateTime.Now,
                Email = "nhoccuthien0538@gmail.com",
                Id = Guid.NewGuid(),
                UserId = Guid.NewGuid()
            }, token);

            return Ok();
        }
    }
}
