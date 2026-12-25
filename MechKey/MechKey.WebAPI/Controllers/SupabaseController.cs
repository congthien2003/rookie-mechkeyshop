using Application.Images.Commands;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace WebAPI.Controllers
{
    [Route("api/v1/[controller]")]
    [ApiController]
    public class SupabaseController : ControllerBase
    {
        private readonly ISender _sender;

        public SupabaseController(ISender sender)
        {
            _sender = sender;
        }

        [HttpPost]
        public async Task<IActionResult> CreateImage([FromBody] UploadFileModel model, CancellationToken cancellationToken = default)
        {
            var result = await _sender.Send(new UploadImageCommand { Base64String = model.Base64String }, cancellationToken);
            return Ok(result);
        }

        [HttpPost("delete-image")]
        public async Task<IActionResult> DeleteImage(string url, CancellationToken cancellationToken = default)
        {
            var result = await _sender.Send(new DeleteImageCommand { Url = url }, cancellationToken);
            return Ok(result.IsSuccess);
        }

        public class UploadFileModel
        {
            public string Base64String { get; set; }
        }
    }
}
