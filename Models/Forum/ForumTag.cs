namespace ThuVienDienTuApi.Models.Forum
{
    public class ForumTag
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();

        public string Name { get; set; }

        public ICollection<ForumTopicTag> TopicTags { get; set; }
    }
}
