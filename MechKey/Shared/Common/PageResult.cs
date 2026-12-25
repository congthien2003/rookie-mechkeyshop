namespace Shared.Common
{
    public class PagedResult<T>
    {
        public IEnumerable<T> Items { get; set; } = Enumerable.Empty<T>();
        public int TotalItems { get; set; }
        public int Page { get; set; }
        public int PageSize { get; set; }
        public int TotalPages { get; set; } = 0;

        public static PagedResult<T> Create(IEnumerable<T> items, int totalItems, PaginationRequest request)
        {
            return new PagedResult<T>
            {
                Items = items,
                TotalItems = totalItems,
                Page = request.PageNumber,
                PageSize = request.PageSize,
                TotalPages = (int)Math.Ceiling(totalItems / (double)request.PageSize)
            };
        }
    }
}
