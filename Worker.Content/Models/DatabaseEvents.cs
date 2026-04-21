using MVC.Models;

namespace MVC.Models
{
    /// <summary>
    /// Constant names for database event types.
    /// </summary>
    [Serializable]
    public static class DatabaseEventTypes
    {
        public const string PostCreated = "PostCreated";
        public const string CommentCreated = "CommentCreated";
        public const string PostLikeIncremented = "PostLikeIncremented";
        public const string PostDislikeIncremented = "PostDislikeIncremented";
        public const string CommentLikeIncremented = "CommentLikeIncremented";
        public const string CommentDislikeIncremented = "CommentDislikeIncremented";
        public const string PostContentModerated = "PostContentModerated";
        public const string CommentContentModerated = "CommentContentModerated";
    }

    /// <summary>
    /// Envelope used to wrap all database events.
    /// </summary>
    [Serializable]
    public class DatabaseEventEnvelope
    {
        public string EventType { get; set; } = string.Empty;
        public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;
        public object Payload { get; set; } = default!;
    }

    [Serializable]
    public class PostCreatedEvent
    {
        public Guid PostId { get; set; }
        public string Title { get; set; } = string.Empty;
        public Category Category { get; set; }
        public string User { get; set; } = string.Empty;
        public Guid BlobImage { get; set; }
        public string Url { get; set; } = string.Empty;
        public DateTime Created { get; set; }
    }

    [Serializable]
    public class CommentCreatedEvent
    {
        public Guid CommentId { get; set; }
        public Guid PostId { get; set; }
        public string Commentaire { get; set; } = string.Empty;
        public string User { get; set; } = string.Empty;
        public DateTime Created { get; set; }
    }

    [Serializable]
    public class PostCounterChangedEvent
    {
        public Guid PostId { get; set; }
    }

    [Serializable]
    public class CommentCounterChangedEvent
    {
        public Guid CommentId { get; set; }
        public Guid PostId { get; set; }
    }

    [Serializable]
    public class PostContentModeratedEvent
    {
        public Guid PostId { get; set; }
        public bool Approved { get; set; }
        public string? NewUrl { get; set; }
    }

    [Serializable]
    public class CommentContentModeratedEvent
    {
        public Guid CommentId { get; set; }
        public Guid PostId { get; set; }
        public bool Approved { get; set; }
    }
}

