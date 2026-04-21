using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MVC.Models
{
    public enum Category
    {
        Humour = 0,
        Nouvelle = 1,
        Inconnue = 2,
    }

    public class Post
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public Guid Id { get; set; }

        [Required]
        [MaxLength(128)]
        public required string Title { get; init; }

        [EnumDataType(typeof(Category))]
        public Category Category { get; init; }

        [Required]
        [MaxLength(128)]
        public required string User { get; init; }

        public int Like { get; set; } = 0;
        public int Dislike { get; set; } = 0;
        public DateTime Created { get; init; } = DateTime.Now;
        public bool? IsApproved { get; set; } = null;
        public bool? IsDeleted { get; set; } = false;
        public required Guid? BlobImage { get; set; }
        public required string Url { get; set; }

        [NotMapped]
        public ICollection<Comment> Comments { get; set; } = new List<Comment>();

        public void IncrementLike() => Like++;
        public void IncrementDislike() => Dislike++;
        public void Approve() => IsApproved = true;
        public void Delete() => IsDeleted = true;
    }
}