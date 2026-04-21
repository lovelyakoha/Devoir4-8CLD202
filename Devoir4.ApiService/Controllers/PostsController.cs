using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using MVC.Business;
using MVC.Data;
using MVC.Models;

namespace Devoir4.ApiService.Controllers
{
    [ApiController]
    [Route("api/posts")]
    public class PostsController : ControllerBase
    {
        private readonly IRepositoryAPI _repository;

        public PostsController(IRepositoryAPI repository)
        {
            _repository = repository;
        }

        [HttpGet]
        public async Task<IResult> Index(int pageNumber = 1, int pageSize = 10)
            => (await _repository.GetAPIPostsIndex()).Result;

        [HttpGet("{id}")]
        public async Task<IResult> Get(Guid id)
            => (await _repository.GetAPIPost(id)).Result;

        [HttpPost]
        public async Task<IResult> Create([FromBody] Post post)
            => (await _repository.CreateAPIPost(post)).Result;

        [HttpPost("{id}/like")]
        public async Task<IResult> Like(Guid id)
            => (await _repository.APIIncrementPostLike(id)).Result;

        [HttpPost("{id}/dislike")]
        public async Task<IResult> Dislike(Guid id)
            => (await _repository.APIIncrementPostDislike(id)).Result;

        [HttpGet("{id}/image")]
        public async Task<IActionResult> GetImage(Guid id, [FromServices] BlobController blobController)
        {
            try
            {
                var post = await _repository.GetAPIPost(id);
                var postResult = post.Result as Ok<PostReadDTO>;
                if (postResult?.Value?.BlobImage == null)
                    return NotFound();

                var stream = await blobController.GetImageFromBlob(postResult.Value.BlobImage.ToString()!);
                if (stream == null)
                    return NotFound();

                return File(stream, "image/png");
            }
            catch
            {
                return NotFound();
            }
        }
    }
}