using Domain.Entity;

namespace Application.Interfaces.IServices
{
    public interface IProductSalesTracker
    {
        /// <summary>Updates the tracked products only; the calling handler saves them with its own changes.</summary>
        Task ProductIncreaseSellCount(IEnumerable<OrderItem> orders, CancellationToken cancellationToken = default);
    }
}
