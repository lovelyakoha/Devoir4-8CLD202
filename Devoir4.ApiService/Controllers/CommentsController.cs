using MVC.Data;
using MVC.Models;
using Microsoft.AspNetCore.Mvc;

namespace Devoir4.ApiService.Controllers
{
    [ApiController]
    [Route("api/posts/{postId}/comments")]
    public class CommentsController : ControllerBase
    {
        private readonly IRepositoryAPI _repository;

        public CommentsController(IRepositoryAPI repository)
        {
            _repository = repository;
        }

        [HttpGet]
        public async Task<IResult> Index(Guid postId)
            => (await _repository.GetAPIComment(postId)).Result;

        [HttpPost]
        public async Task<IResult> Create([FromBody] CommentCreateDTO comment)
            => (await _repository.CreateAPIComment(comment)).Result;

        [HttpPost("{commentId}/like")]
        public async Task<IResult> Like(Guid postId, Guid commentId)
            => (await _repository.APIIncrementCommentLike(commentId)).Result;

        [HttpPost("{commentId}/dislike")]
        public async Task<IResult> Dislike(Guid postId, Guid commentId)
            => (await _repository.APIIncrementCommentDislike(commentId)).Result;
    }
}