using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace MVC.Models
{
    public class PostReadDTO
    {
        public Guid Id { get; init; }
        public string? Title { get; init; }
        public Category Category { get; init; }
        public string? User { get; init; }
        public int Like { get; init; }
        public int Dislike { get; init; }
        public DateTime Created { get; init; }
        public string? Url { get; init; }
        public Guid? BlobImage { get; init; }

        public PostReadDTO() { }

        public PostReadDTO(Post post)
        {
            Id = post.Id;
            Title = post.Title;
            Category = post.Category;
            User = post.User;
            Like = post.Like;
            Dislike = post.Dislike;
            Created = post.Created;
            Url = post.Url;
            BlobImage = post.BlobImage;
        }
    }

    public class PostCreateDTO
    {
        [FromForm(Name = "Title")]
        public string? Title { get; init; }

        [FromForm(Name = "Category")]
        public Category Category { get; init; }

        [FromForm(Name = "User")]
        public string? User { get; init; }

        [FromForm(Name = "Image")]
        public IFormFile? Image { get; init; }

        public PostCreateDTO() { }

        public PostCreateDTO(string title, string category, string user, IFormFile image)
        {
            Title = title;
            Category = (Category)Enum.Parse(typeof(Category), category);
            User = user;
            Image = image;
        }

        public PostCreateDTO(string title, Category category, string user, IFormFile image)
        {
            Title = title;
            Category = category;
            User = user;
            Image = image;
        }
    }
}