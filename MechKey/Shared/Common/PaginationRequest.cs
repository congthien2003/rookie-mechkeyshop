namespace Shared.Common
{
    /// <summary>
    /// Input shared by every paged list query. Inherit from it to add filters or to change a default
    /// (set the property in the derived constructor).
    /// </summary>
    public abstract class PaginationRequest
    {
        /// <summary>1-based; anything lower is treated as the first page.</summary>
        public int PageNumber { get; init => field = Math.Max(1, value); } = 1;
        public int PageSize { get; init => field = Math.Max(1, value); } = 10;
        public bool Asc { get; init; } = true;
        public string Search { get; init; } = "";
    }
}
