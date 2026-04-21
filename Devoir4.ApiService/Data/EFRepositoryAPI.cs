using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using MVC.Business;
using MVC.Models;

namespace MVC.Data
{
    public abstract class EFRepositoryAPI<TContext> : IRepositoryAPI where TContext : DbContext
    {
        protected readonly TContext _context;
        protected readonly EventHubController _eventHub;
        protected readonly ServiceBusController _serviceBus;
        protected readonly BlobController _blob;

        protected EFRepositoryAPI(TContext context, EventHubController eventHub, ServiceBusController serviceBus, BlobController blob)
        {
            _context = context;
            _eventHub = eventHub;
            _serviceBus = serviceBus;
            _blob = blob;
        }

        public virtual async Task<Results<Ok<List<PostReadDTO>>, InternalServerError>> GetAPIPostsIndex()
        {
            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                var posts = await _context.Set<Post>().ToListAsync(cts.Token);
                var postsDTO = posts.Select(x => new PostReadDTO(x)).ToList();
                return TypedResults.Ok(postsDTO);
            }
            catch
            {
                return TypedResults.Ok(new List<PostReadDTO>());
            }
        }

        public virtual async Task<Results<Ok<PostReadDTO>, NotFound, InternalServerError>> GetAPIPost(Guid id)
        {
            try
            {
                var post = await _context.Set<Post>().FindAsync(id);
                if (post == null) return TypedResults.NotFound();
                return TypedResults.Ok(new PostReadDTO(post));
            }
            catch
            {
                return TypedResults.InternalServerError();
            }
        }

        public virtual async Task<Results<Created<PostReadDTO>, BadRequest, InternalServerError>> CreateAPIPost(Post post)
        {
            try
            {
                // Publier vers Event Hubs
                await _eventHub.PublishPostCreatedAsync(new PostCreatedEvent
                {
                    PostId = post.Id,
                    Title = post.Title,
                    Category = post.Category,
                    User = post.User,
                    Created = post.Created,
                    BlobImage = post.BlobImage ?? Guid.Empty,
                    Url = post.Url
                });

                // Envoyer vers Service Bus pour traitement image
                if (post.BlobImage.HasValue && post.BlobImage.Value != Guid.Empty)
                    await _serviceBus.SendImageToResize(post.BlobImage.Value, post.Id);

                // Envoyer titre pour modération
                if (!string.IsNullOrEmpty(post.Title))
                    await _serviceBus.SendContentTextToValidation(post.Title, Guid.Empty, post.Id);

                return TypedResults.Created($"/Posts/{post.Id}", new PostReadDTO(post));
            }
            catch (Exception ex)
            {
                Console.WriteLine($"CreateAPIPost error: {ex.Message}");
                return TypedResults.InternalServerError();
            }
        }

        public virtual async Task<Results<Ok, NotFound, InternalServerError>> APIIncrementPostLike(Guid id)
        {
            try
            {
                var post = await _context.Set<Post>().FindAsync(id);
                if (post == null) return TypedResults.NotFound();

                await _eventHub.PublishPostLikeIncrementedAsync(new PostCounterChangedEvent { PostId = id });
                return TypedResults.Ok();
            }
            catch
            {
                return TypedResults.InternalServerError();
            }
        }

        public virtual async Task<Results<Ok, NotFound, InternalServerError>> APIIncrementPostDislike(Guid id)
        {
            try
            {
                var post = await _context.Set<Post>().FindAsync(id);
                if (post == null) return TypedResults.NotFound();

                await _eventHub.PublishPostDislikeIncrementedAsync(new PostCounterChangedEvent { PostId = id });
                return TypedResults.Ok();
            }
            catch
            {
                return TypedResults.InternalServerError();
            }
        }

        public virtual async Task<Results<Ok<List<CommentReadDTO>>, NotFound, InternalServerError>> GetAPIComment(Guid postId)
        {
            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                var comments = await _context.Set<Comment>().ToListAsync(cts.Token);
                var filtered = comments.Where(x => x.PostId == postId).ToList();
                var commentsDTO = filtered.Select(x => new CommentReadDTO(x)).ToList();
                return TypedResults.Ok(commentsDTO);
            }
            catch
            {
                return TypedResults.Ok(new List<CommentReadDTO>());
            }
        }

        public virtual async Task<Results<Created<CommentReadDTO>, NoContent, BadRequest, InternalServerError>> CreateAPIComment(CommentCreateDTO commentDTO)
        {
            try
            {
                var comment = CommentCreateDTO.GetComment(commentDTO);

                await _eventHub.PublishCommentCreatedAsync(new CommentCreatedEvent
                {
                    CommentId = comment.Id,
                    PostId = comment.PostId,
                    Commentaire = comment.Commentaire,
                    User = comment.User,
                    Created = comment.Created
                });

                // Envoyer commentaire pour modération
                if (!string.IsNullOrEmpty(comment.Commentaire))
                    await _serviceBus.SendContentTextToValidation(comment.Commentaire, comment.Id, comment.PostId);

                return TypedResults.Created($"/Comments/{comment.Id}", new CommentReadDTO(comment));
            }
            catch
            {
                return TypedResults.InternalServerError();
            }
        }

        public virtual async Task<Results<Ok, NotFound, InternalServerError>> APIIncrementCommentLike(Guid id)
        {
            try
            {
                var comment = await _context.Set<Comment>().FindAsync(id);
                if (comment == null) return TypedResults.NotFound();

                await _eventHub.PublishCommentLikeIncrementedAsync(new CommentCounterChangedEvent { CommentId = id, PostId = comment.PostId });
                return TypedResults.Ok();
            }
            catch
            {
                return TypedResults.InternalServerError();
            }
        }

        public virtual async Task<Results<Ok, NotFound, InternalServerError>> APIIncrementCommentDislike(Guid id)
        {
            try
            {
                var comment = await _context.Set<Comment>().FindAsync(id);
                if (comment == null) return TypedResults.NotFound();

                await _eventHub.PublishCommentDislikeIncrementedAsync(new CommentCounterChangedEvent { CommentId = id, PostId = comment.PostId });
                return TypedResults.Ok();
            }
            catch
            {
                return TypedResults.InternalServerError();
            }
        }
    }
}