using BellumGens.Api.Core.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace BellumGens.Api.Core.Providers
{
	public interface IOrderService
	{
		/// <summary>Prices a cart without touching stock.</summary>
		Task<QuoteResult> QuoteAsync(QuoteRequest request, CancellationToken cancellationToken = default);

		/// <summary>
		/// Validates, prices and saves an order, reserving stock: in AwaitingPayment when paid online, or Confirmed (and
		/// confirmed by email) when paid in cash on delivery. Throws <see cref="ShopValidationException"/>.
		/// </summary>
		Task<ShopOrder> CreateOrderAsync(CreateOrderRequest request, string userId, CancellationToken cancellationToken = default);

		/// <summary>
		/// Applies a payment state reported by the provider. Idempotent: states never regress. Marks the order paid
		/// and sends the confirmation email on the first Completed. Returns true when something changed.
		/// </summary>
		Task<bool> ApplyPaymentStatusAsync(Payment payment, PaymentStatus status, string eventType, string payload, CancellationToken cancellationToken = default);

		/// <summary>Cancels an unpaid order and releases its stock. No-op for any other status.</summary>
		Task CancelAsync(ShopOrder order, string reason, CancellationToken cancellationToken = default);

		/// <summary>
		/// Admin status change. Releases the stock of an order that is cancelled and takes it again for one that is reinstated,
		/// and emails the customer about the new status unless told not to. Throws <see cref="ShopValidationException"/> for
		/// a status the order cannot take.
		/// </summary>
		Task<ShopOrder> UpdateStatusAsync(ShopOrder order, OrderStatusUpdate update, CancellationToken cancellationToken = default);

		/// <summary>
		/// Admin edit of the customer's details, the tracking number, the admin note and the status, saved together. A status
		/// change follows the rules of <see cref="UpdateStatusAsync"/>; without a status the order keeps its current one.
		/// Throws <see cref="ShopValidationException"/>.
		/// </summary>
		Task<ShopOrder> UpdateAsync(ShopOrder order, OrderUpdate update, CancellationToken cancellationToken = default);

		/// <summary>
		/// Deletes an order with its items and payments. The stock of an order whose goods never left is released; a cancelled
		/// order released it already, and shipped, delivered or refunded goods are gone. Throws <see cref="ShopValidationException"/>
		/// for an order holding a completed online payment that was not refunded, since the refund is issued from that payment,
		/// and for an order awaiting payment whose payment is pending or authorised, since the customer may still be paying.
		/// </summary>
		Task DeleteAsync(ShopOrder order, CancellationToken cancellationToken = default);

		/// <summary>
		/// Whether an expired unpaid order must still wait for its payment: the provider reports it as pending or
		/// authorised and the grace period after the payment window has not run out.
		/// </summary>
		bool IsPaymentInProgress(ShopOrder order, PaymentStatus status, DateTimeOffset now);

		/// <summary>Marks a paid order refunded after the provider accepted the refund, and tells the customer.</summary>
		Task MarkRefundedAsync(ShopOrder order, CancellationToken cancellationToken = default);
	}

	public class ShopValidationException : Exception
	{
		public ShopValidationException(string problem)
			: this(new[] { problem }, null)
		{
		}

		public ShopValidationException(IEnumerable<string> problems, QuoteResult quote)
			: base(string.Join(" ", problems))
		{
			Problems = problems.ToList();
			Quote = quote;
		}

		public IReadOnlyList<string> Problems { get; }

		/// <summary>The quote that failed validation, when available, so the client can show per-line problems.</summary>
		public QuoteResult Quote { get; }

		public static ShopValidationException FromQuote(QuoteResult quote)
		{
			List<string> problems = quote.Lines
				.Where(l => l.Problem != null)
				.Select(l => $"{l.ProductName ?? "Product"}: {l.Problem}")
				.ToList();
			if (quote.PromoProblem != null)
			{
				problems.Add(quote.PromoProblem);
			}
			if (problems.Count == 0)
			{
				problems.Add("The order could not be validated.");
			}
			return new ShopValidationException(problems, quote);
		}
	}
}
