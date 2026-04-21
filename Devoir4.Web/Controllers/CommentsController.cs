using Microsoft.AspNetCore.Mvc;
using MVC.Models;
using System.Net.Http.Json;

namespace Devoir4.Web.Controllers
{
    public class CommentsController : Controller
    {
        private readonly IHttpClientFactory _httpClientFactory;

        public CommentsController(IHttpClientFactory httpClientFactory)
        {
            _httpClientFactory = httpClientFactory;
        }

        public async Task<IActionResult> Index(Guid id)
        {
            var client = _httpClientFactory.CreateClient("api");
            var comments = await client.GetFromJsonAsync<List<CommentReadDTO>>($"api/posts/{id}/comments");
            return View(comments ?? new List<CommentReadDTO>());
        }

        [HttpGet]
        public IActionResult Create(Guid PostId)
        {
            ViewData["PostId"] = PostId;
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Commentaire,User,PostId")] CommentCreateDTO comment)
        {
            if (ModelState.IsValid)
            {
                var client = _httpClientFactory.CreateClient("api");
                await client.PostAsJsonAsync($"api/posts/{comment.PostId}/comments", comment);
            }
            return RedirectToAction(nameof(Index), new { id = comment.PostId });
        }

        [HttpPost]
        public async Task<IActionResult> Like(Guid CommentId, Guid PostId)
        {
            var client = _httpClientFactory.CreateClient("api");
            await client.PostAsync($"api/posts/{PostId}/comments/{CommentId}/like", null);
            return RedirectToAction(nameof(Index), new { id = PostId });
        }

        [HttpPost]
        public async Task<IActionResult> Dislike(Guid CommentId, Guid PostId)
        {
            var client = _httpClientFactory.CreateClient("api");
            await client.PostAsync($"api/posts/{PostId}/comments/{CommentId}/dislike", null);
            return RedirectToAction(nameof(Index), new { id = PostId });
        }
    }
}