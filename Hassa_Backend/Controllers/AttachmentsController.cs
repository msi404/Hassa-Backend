using Hassa_Backend.ActionFilters;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Services.Attachment;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

using System.ComponentModel.DataAnnotations;
using System.Security.Claims;

namespace Hassa_Backend.Controllers
{
    [Route("api/[controller]")]
    [ApiController]

    public class AttachmentsController : ControllerBase
    {
        private IAttachmentsService _attachmentsService;

        public AttachmentsController(IAttachmentsService attachmentsService)
        {
            _attachmentsService = attachmentsService;
        }
        [SwaggerGroup("app", "Dashboard")]
        [Authorize]
        [ServiceFilter(typeof(DynamicAuthActionFilter))]
        [HttpPost("Image")]
        public async Task<ActionResult<BaseResponse<string>>> UploadImage([Required] IFormFile file)
        {
            try
            {
                string result = await _attachmentsService.UploadImages(file);
                var response = BaseResponse<string>.Success(result);
                return StatusCode(response.StateCode, response);
            }
            catch (ArgumentException ex)
            {
                var response = BaseResponse<string>.Fail(ex.Message, StatusCodes.Status400BadRequest);
                return StatusCode(response.StateCode, response);
            }

        }
        [SwaggerGroup("app", "Dashboard")]
        [Authorize]
        [ServiceFilter(typeof(DynamicAuthActionFilter))]
        [HttpPost("file")]
        public async Task<ActionResult<BaseResponse<string>>> UploadFile([Required] IFormFile file)
        {
            try
            {
                string result = await _attachmentsService.UploadFiles(file);
                var response = BaseResponse<string>.Success(result);
                return StatusCode(response.StateCode, response);
            }
            catch (ArgumentException ex)
            {
                var response = BaseResponse<string>.Fail(ex.Message, StatusCodes.Status400BadRequest);
                return StatusCode(response.StateCode, response);
            }

        }
      



        
    }
}
