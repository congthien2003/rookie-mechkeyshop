using Application.Catalog.Categories.Queries;
using Application.Catalog.Products.Commands;
using Application.Catalog.Products.Queries;
using Application.Users.Queries;
using Domain.Common;
using MechkeyShop.Constant;
using MechkeyShop.Models;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MechkeyShop.Controllers
{
    public class ProductController : Controller
    {
        private readonly ISender _sender;

        public ProductController(ISender sender)
        {
            _sender = sender;
        }

        public async Task<IActionResult> IndexAsync(ProductPageViewModel model, CancellationToken cancellationToken = default)
        {
            var resultListProduct = await _sender.Send(new GetProductListQuery
            {
                PageNumber = model.Page,
                PageSize = model.PageSize,
                Search = model.SearchTerm ?? "",
                CategoryId = model.CategoryId ?? "",
                SortCol = model.SortCol ?? "",
                Asc = model.AscendingOrder == 1
            }, cancellationToken);

            var resultListCategory = await _sender.Send(new GetCategoryListQuery(), cancellationToken);

            int totalPages = (int)Math.Ceiling(resultListProduct.Data.TotalItems / (double)resultListProduct.Data.PageSize);

            // Check if the result is successful and contains data
            if (resultListProduct.IsSuccess && resultListCategory.IsSuccess)
            {
                // Set the title based on the selected category or default to "Product List"
                if (model.CategoryId is not null)
                {
                    ViewBag.Title = resultListCategory.Data.Items.FirstOrDefault(c => c.Id.ToString() == model.CategoryId)?.Name ?? "Product List";
                }

                model.Products = resultListProduct.Data.Items;
                model.Categories = resultListCategory.Data.Items;
                model.Page = resultListProduct.Data.Page;
                model.PageSize = resultListProduct.Data.PageSize;
                model.TotalPages = totalPages;
                model.SearchTerm = model.SearchTerm ?? "";
                model.CategoryId = model.CategoryId ?? "";
                return View(model);
            }
            return View();
        }

        [HttpGet("/Product/Detail/{id:guid}")]
        public async Task<IActionResult> Detail(Guid id, CancellationToken cancellationToken = default)
        {
            var result = await _sender.Send(new GetProductByIdQuery { Id = id }, cancellationToken);
            return View(result.Data);
        }

        [HttpPost("/Product/SubmitRating/{id:guid}")]
        [Authorize(Roles = "2")]
        public async Task<IActionResult> SubmitRating(Guid id, int score, string comment, CancellationToken cancellationToken = default)
        {
            try
            {
                var user = HttpContext.User;
                var userId = user.FindFirst("Id")?.Value;

                var infoUser = await _sender.Send(new GetUserByIdQuery { Id = Guid.Parse(userId) }, cancellationToken);

                await _sender.Send(new CreateProductRatingCommand
                {
                    Stars = score,
                    Comment = comment ?? "",
                    UserId = Guid.Parse(userId),
                    ProductId = id,
                    Name = infoUser.Data.Name
                }, cancellationToken);

                return Redirect($"/Product/Detail/{id}");
            }
            catch (BaseException ex)
            {
                // show toast
                TempData[Toast.KEY] = "Rating failed";
                TempData[Toast.MESSAGE] = ex.Message;
                TempData[Toast.TYPE] = Toast.ERROR_TYPE;
                return Redirect($"/Product/Detail/{id}");
            }
        }
    }
}
