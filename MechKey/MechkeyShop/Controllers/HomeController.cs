using Application.Catalog.Categories.Queries;
using Application.Catalog.Products.Queries;
using MechkeyShop.Models;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using System.Diagnostics;

namespace MechkeyShop.Controllers
{
    public class HomeController : Controller
    {
        private readonly ISender _sender;

        public HomeController(ISender sender)
        {
            _sender = sender;
        }

        public async Task<IActionResult> Index(CancellationToken cancellationToken = default)
        {
            var resultListProduct = await _sender.Send(new GetProductListQuery(), cancellationToken);
            var resultListCategory = await _sender.Send(new GetCategoryListQuery(), cancellationToken);
            var resultListBestSeller = await _sender.Send(new GetBestSellerProductsQuery(), cancellationToken);
            if (resultListProduct.IsSuccess)
            {
                ViewBag.listCategory = resultListCategory.Data.Items;
                ViewBag.listBestSeller = resultListBestSeller.Data;
                return View(resultListProduct.Data.Items);
            }
            return View();
        }

        public IActionResult Privacy()
        {
            return View();
        }

        public IActionResult Download()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }

        [HttpGet("/access-denied")]
        public IActionResult AccessDenied()
        {
            return View();
        }
    }
}
