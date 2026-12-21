public class PostDto
{
    public string Id { get; set; }

    public string Content { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    public bool IsEdited => UpdatedAt != null;

    public string UserId { get; set; }
    public string UserName { get; set; }
    public string? UserAvatar { get; set; }

    public string? ParentId { get; set; }

    public int LikeCount { get; set; }
    public int ReportCount { get; set; }

    public bool IsOwner { get; set; }

    public List<PostDto> Replies { get; set; } = new();
}