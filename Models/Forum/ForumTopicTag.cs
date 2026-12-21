namespace ThuVienDienTuApi.Models.Forum
{
    public class ForumTopicTag
    {
        public string TopicId { get; set; }
        public ForumTopic Topic { get; set; }

        public string TagId { get; set; }
        public ForumTag Tag { get; set; }
    }
}
