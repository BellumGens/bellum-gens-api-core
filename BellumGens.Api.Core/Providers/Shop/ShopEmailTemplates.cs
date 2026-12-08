using BellumGens.Api.Core.Localization;
using BellumGens.Api.Core.Models;
using System.Linq;
using System.Net;
using System.Text;

namespace BellumGens.Api.Core.Providers
{
	/// <summary>Customer emails for the shop, in the language the order was placed in (see <see cref="ServerText"/>).</summary>
	public static class ShopEmailTemplates
	{
		public static (string Subject, string Body) OrderConfirmation(ShopOrder order, ShopOptions options)
		{
			string lang = SupportedLanguages.Normalize(order.Language);
			bool cashOnDelivery = order.PaymentMethod == PaymentMethod.CashOnDelivery;
			string subject = ServerText.FormatPlain(cashOnDelivery ? "Shop_SubjectCashOnDelivery" : "Shop_SubjectPaid", lang, order.OrderNumber);

			StringBuilder body = new();
			body.Append(Greeting(order, lang));
			body.Append(cashOnDelivery
				? Paragraph("Shop_ReceivedCashOnDelivery", lang, order.OrderNumber, Money(order.Total, order.Currency))
				: Paragraph("Shop_ReceivedPaid", lang, order.OrderNumber));
			body.Append(Paragraph(order.DeliveryMethod == DeliveryMethod.EventPickup ? "Shop_EventPickup" : "Shop_CourierNotice", lang));
			AppendSummary(body, order, lang);
			if (order.DeliveryMethod == DeliveryMethod.Courier)
			{
				body.Append("<p><b>").Append(Text("Shop_ShippingAddress", lang)).Append("</b> ");
				body.Append(Encode($"{order.StreetAddress}, {order.PostalCode} {order.City}, {order.Country}".Replace("  ", " ")));
				body.Append("</p>");
			}
			AppendFooter(body, order, options, lang);
			return (subject, body.ToString());
		}

		public static (string Subject, string Body) OrderShipped(ShopOrder order, ShopOptions options)
		{
			string lang = SupportedLanguages.Normalize(order.Language);
			string subject = ServerText.FormatPlain("Shop_SubjectShipped", lang, order.OrderNumber);

			StringBuilder body = new();
			body.Append(Greeting(order, lang));
			body.Append(Paragraph("Shop_Shipped", lang, order.OrderNumber));
			if (!string.IsNullOrWhiteSpace(order.TrackingNumber))
			{
				body.Append(Paragraph("Shop_TrackingNumber", lang, order.TrackingNumber));
			}
			if (order.PaymentMethod == PaymentMethod.CashOnDelivery)
			{
				body.Append(Paragraph("Shop_CashOnDeliveryReminder", lang, Money(order.Total, order.Currency)));
			}
			AppendSummary(body, order, lang);
			AppendFooter(body, order, options, lang);
			return (subject, body.ToString());
		}

		private static string Greeting(ShopOrder order, string lang)
		{
			return Paragraph("Shop_Greeting", lang, $"{order.FirstName} {order.LastName}".Trim());
		}

		private static void AppendSummary(StringBuilder body, ShopOrder order, string lang)
		{
			body.Append("<p><b>").Append(Text("Shop_OrderDetails", lang)).Append("</b></p><ul>");
			foreach (OrderItem item in order.Items.OrderBy(i => i.Id))
			{
				string variant = string.IsNullOrEmpty(item.VariantName) ? "" : $" ({Encode(item.VariantName)})";
				body.Append($"<li>{item.Quantity} × {Encode(item.ProductName)}{variant} — {Money(item.LineTotal, order.Currency)}</li>");
			}
			body.Append("</ul>");
			body.Append("<p>").Append(Text("Shop_Subtotal", lang)).Append(' ').Append(Money(order.Subtotal, order.Currency)).Append("</p>");
			if (order.DiscountTotal > 0)
			{
				string promo = string.IsNullOrEmpty(order.PromoCode) ? "" : $" ({Encode(order.PromoCode)})";
				body.Append("<p>").Append(Text("Shop_Discount", lang)).Append(promo).Append(": -").Append(Money(order.DiscountTotal, order.Currency)).Append("</p>");
			}
			if (order.DeliveryMethod == DeliveryMethod.Courier)
			{
				body.Append(order.ShippingCost > 0
					? $"<p>{Text("Shop_Shipping", lang)} {Money(order.ShippingCost, order.Currency)}</p>"
					: $"<p>{Text("Shop_FreeShipping", lang)}</p>");
			}
			body.Append("<p><b>").Append(Text("Shop_Total", lang)).Append(' ').Append(Money(order.Total, order.Currency)).Append("</b></p>");
		}

		private static void AppendFooter(StringBuilder body, ShopOrder order, ShopOptions options, string lang)
		{
			string url = $"{options.StorefrontUrl?.TrimEnd('/')}/{lang}/shop/order/{order.Id}";
			body.Append($"<p><a href=\"{Encode(url)}\" target=\"_blank\">{Text("Shop_ViewOrder", lang)}</a></p>");
			body.Append(Paragraph("Shop_SignOff", lang));
		}

		/// <summary>A text whose placeholders are filled with HTML-encoded values.</summary>
		private static string Text(string key, string lang, params object[] args)
		{
			return args.Length == 0 ? ServerText.Get(key, lang) : ServerText.Format(key, lang, args);
		}

		private static string Paragraph(string key, string lang, params object[] args)
		{
			return $"<p>{Text(key, lang, args)}</p>";
		}

		private static string Money(decimal amount, string currency)
		{
			return $"{amount:0.00} {currency}";
		}

		private static string Encode(string value)
		{
			return WebUtility.HtmlEncode(value ?? string.Empty);
		}
	}
}
