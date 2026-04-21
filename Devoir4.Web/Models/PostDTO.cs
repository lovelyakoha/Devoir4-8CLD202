using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace MVC.Models
{
    /// <summary>
    /// DTO used to read post data.
    /// </summary>
    public class PostReadDTO
    {
        /// <summary>
        /// Post identifier.
        /// </summary>
        public Guid Id { get; init; }

        /// <summary>
        /// Post title.
        /// </summary>
        public string? Title { get; init; }

        /// <summary>
        /// Post category.
        /// </summary>
        public Category Category { get; init; }

        /// <summary>
        /// User who submitted the post.
        /// </summary>
        public string? User { get; init; }

        /// <summary>
        /// Number of likes.
        /// </summary>
        public int Like { get; init; }

        /// <summary>
        /// Number of dislikes.
        /// </summary>
        public int Dislike { get; init; }

        /// <summary>
        /// Creation date.
        /// </summary>
        public DateTime Created { get; init; }

        /// <summary>
        /// URL of the post image.
        /// </summary>
        public string? Url { get; init; }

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
        }
    }

    /// <summary>
    /// DTO used to create posts via the API.
    /// </summary>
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

