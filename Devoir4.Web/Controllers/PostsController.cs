using Microsoft.AspNetCore.Mvc;
using MVC.Models;
using System.Net.Http.Json;

namespace Devoir4.Web.Controllers
{
    public class PostsController : Controller
    {
        private readonly IHttpClientFactory _httpClientFactory;

        public PostsController(IHttpClientFactory httpClientFactory)
        {
            _httpClientFactory = httpClientFactory;
        }

        public async Task<IActionResult> Index(int pageNumber = 1, int pageSize = 10)
        {
            var client = _httpClientFactory.CreateClient("api");
            var posts = await client.GetFromJsonAsync<List<PostReadDTO>>($"api/posts?pageNumber={pageNumber}&pageSize={pageSize}")
                        ?? new List<PostReadDTO>();

            var viewModel = new PostIndexViewModel
            {
                Posts = posts.Select(p => new Post
                {
                    Id = p.Id,
                    Title = p.Title ?? "",
                    Category = p.Category,
                    User = p.User ?? "",
                    BlobImage = null,
                    Url = p.Url ?? ""
                }).ToList(),
                CurrentPage = pageNumber,
                PageSize = pageSize,
                TotalPages = 1
            };

            return View(viewModel);
        }

        public IActionResult Create() => View();

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Title,Category,User,FileToUpload")] PostForm postForm)
        {
            ModelState.Remove(nameof(PostForm.BlobImage));
            ModelState.Remove(nameof(PostForm.Url));
            if (!ModelState.IsValid) return View(postForm);

            var client = _httpClientFactory.CreateClient("api");
            using var content = new MultipartFormDataContent();
            content.Add(new StringContent(postForm.Title ?? ""), "Title");
            content.Add(new StringContent(postForm.Category.ToString()), "Category");
            content.Add(new StringContent(postForm.User ?? ""), "User");

            if (postForm.FileToUpload != null)
            {
                var streamContent = new StreamContent(postForm.FileToUpload.OpenReadStream());
                content.Add(streamContent, "Image", postForm.FileToUpload.FileName);
            }

            await client.PostAsync("api/posts", content);
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        public async Task<IActionResult> Like(Guid id)
        {
            var client = _httpClientFactory.CreateClient("api");
            await client.PostAsync($"api/posts/{id}/like", null);
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        public async Task<IActionResult> Dislike(Guid id)
        {
            var client = _httpClientFactory.CreateClient("api");
            await client.PostAsync($"api/posts/{id}/dislike", null);
            return RedirectToAction(nameof(Index));
        }
    }
}