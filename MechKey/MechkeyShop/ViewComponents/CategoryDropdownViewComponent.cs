using Application.Catalog.Categories.Queries;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Shared.ViewModels.Category;

public class CategoryDropdownViewComponent : ViewComponent
{
    private readonly ISender _sender;

    public CategoryDropdownViewComponent(ISender sender)
    {
        _sender = sender;
    }

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var categoriesResult = await _sender.Send(new GetCategoryListQuery(), HttpContext.RequestAborted);
        if (!categoriesResult.IsSuccess)
        {
            return View(new List<CategoryModel>()); // fallback
        }

        return View(categoriesResult.Data.Items);
    }
}
