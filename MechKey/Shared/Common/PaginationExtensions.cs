namespace Shared.Common
{
    public static class PaginationExtensions
    {
        /// <summary>Takes the requested page. Order the query first, otherwise pages can overlap.</summary>
        public static IQueryable<T> Paginate<T>(this IQueryable<T> query, PaginationRequest request)
        {
            return query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize);
        }
    }
}
