namespace ThuVienDienTuApi.Models.Search
{
    public class SearchFacetResponse
    {
        public List<SearchFacetItem> Categories { get; set; } = [];

        public List<SearchFacetItem> Subjects { get; set; } = [];

        public List<SearchFacetItem> Authors { get; set; } = [];

        public List<SearchFacetItem> Publishers { get; set; } = [];

        public List<SearchFacetItem> Languages { get; set; } = [];

        public List<SearchFacetItem> DocumentTypes { get; set; } = [];
    }
}
