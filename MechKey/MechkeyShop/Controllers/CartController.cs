using Application.Users.Queries;
using MechkeyShop.Models;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace MechkeyShop.Controllers
{
    public class CartController : Controller
    {
        private readonly ISender _sender;

        public CartController(ISender sender)
        {
            _sender = sender;
        }

        public IActionResult Index()
        {
            return View();
        }

        [HttpGet]
        public async Task<IActionResult> Checkout(CancellationToken cancellationToken = default)
        {
            var user = HttpContext.User;
            var id = user.FindFirst("Id")?.Value;

            var infoUser = await _sender.Send(new GetUserByIdQuery { Id = Guid.Parse(id) }, cancellationToken);

            var model = new CheckoutViewModel
            {
                User = new UserModel
                {
                    Id = infoUser.Data.Id,
                    Name = infoUser.Data.Name,
                    Email = infoUser.Data.Email,
                    Phone = infoUser.Data.Phones,
                    Address = infoUser.Data.Address
                }
            };

            return View(model);
        }


        //[HttpPost]
        //[Authorize(Roles = "2")]
        //public async Task<IActionResult> SubmitOrder(CreateOrderModel model)
        //{
        //    try
        //    {
        //        var user = HttpContext.User;
        //        var id = user.FindFirst("Id")?.Value;
        //        var infoUser = await applicaionUserService.GetByIdAsync(Guid.Parse(id));

        //        model.UserId = Guid.Parse(id);

        //        return Ok();
        //    }
        //    catch (BaseException ex)
        //    {
        //        return BadRequest(ex.Message);
        //    }
        //}
    }
}
