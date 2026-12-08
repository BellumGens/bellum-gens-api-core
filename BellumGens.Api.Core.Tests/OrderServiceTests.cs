using BellumGens.Api.Core.Models;
using BellumGens.Api.Core.Providers;
using Moq;

namespace BellumGens.Api.Core.Tests
{
	public class OrderServiceTests
	{
		private static CartLineRequest Line(Product product, int quantity = 1, ProductVariant? variant = null)
		{
			return new CartLineRequest { ProductId = product.Id, VariantId = variant?.Id, Quantity = quantity };
		}

		[Fact]
		public async Task Quote_AppliesPromoAndCourierShipping()
		{
			using var db = TestUtils.CreateInMemoryDbContext();
			var umbrella = TestUtils.CreateProduct("Umbrella", 15m);
			var pen = TestUtils.CreateProduct("Pen", 10m, type: ProductType.Pen);
			db.Products.AddRange(umbrella, pen);
			db.PromoCodes.Add(new Promo { Code = "SAVE10", Discount = 0.10m });
			await db.SaveChangesAsync(TestContext.Current.CancellationToken);
			var service = TestUtils.CreateOrderService(db);

			var quote = await service.QuoteAsync(new QuoteRequest
			{
				Lines = new List<CartLineRequest> { Line(umbrella, 2), Line(pen) },
				PromoCode = "save10"
			}, TestContext.Current.CancellationToken);

			Assert.True(quote.IsValid);
			Assert.Equal(40m, quote.Subtotal);
			Assert.True(quote.PromoApplied);
			Assert.Equal("SAVE10", quote.PromoCode);
			Assert.Equal(4m, quote.DiscountTotal);
			Assert.Equal(6m, quote.ShippingCost);
			Assert.False(quote.FreeShipping);
			Assert.Equal(42m, quote.Total);
		}

		[Fact]
		public async Task Quote_FreeShippingAtExactThreshold()
		{
			using var db = TestUtils.CreateInMemoryDbContext();
			var product = TestUtils.CreateProduct("Umbrella", 25m);
			db.Products.Add(product);
			await db.SaveChangesAsync(TestContext.Current.CancellationToken);
			var service = TestUtils.CreateOrderService(db);

			var quote = await service.QuoteAsync(new QuoteRequest { Lines = new List<CartLineRequest> { Line(product, 2) } }, TestContext.Current.CancellationToken);

			Assert.Equal(50m, quote.Subtotal);
			Assert.True(quote.FreeShipping);
			Assert.Equal(0m, quote.ShippingCost);
			Assert.Equal(50m, quote.Total);
		}

		[Fact]
		public async Task Quote_EventPickup_HasNoShipping()
		{
			using var db = TestUtils.CreateInMemoryDbContext();
			var product = TestUtils.CreateProduct("Umbrella", 15m);
			db.Products.Add(product);
			await db.SaveChangesAsync(TestContext.Current.CancellationToken);
			var service = TestUtils.CreateOrderService(db);

			var quote = await service.QuoteAsync(new QuoteRequest
			{
				Lines = new List<CartLineRequest> { Line(product) },
				DeliveryMethod = DeliveryMethod.EventPickup
			}, TestContext.Current.CancellationToken);

			Assert.Equal(0m, quote.ShippingCost);
			Assert.Equal(15m, quote.Total);
		}

		[Fact]
		public async Task Quote_ProductDiscountRoundsToCents()
		{
			using var db = TestUtils.CreateInMemoryDbContext();
			var product = TestUtils.CreateProduct("Pin", 19.99m, type: ProductType.Pin, discountPercentage: 15m);
			db.Products.Add(product);
			await db.SaveChangesAsync(TestContext.Current.CancellationToken);
			var service = TestUtils.CreateOrderService(db);

			var quote = await service.QuoteAsync(new QuoteRequest { Lines = new List<CartLineRequest> { Line(product, 3) } }, TestContext.Current.CancellationToken);

			Assert.Equal(16.99m, quote.Lines[0].UnitPrice);
			Assert.Equal(50.97m, quote.Lines[0].LineTotal);
			Assert.Equal(50.97m, quote.Subtotal);
		}

		[Theory]
		[InlineData("expired")]
		[InlineData("inactive")]
		[InlineData("used-up")]
		public async Task Quote_UnusablePromo_ReportsProblemAndDoesNotDiscount(string kind)
		{
			using var db = TestUtils.CreateInMemoryDbContext();
			var product = TestUtils.CreateProduct("Umbrella", 20m);
			db.Products.Add(product);
			var promo = new Promo { Code = "PROMO", Discount = 0.5m };
			switch (kind)
			{
				case "expired": promo.Expiration = DateTimeOffset.Now.AddDays(-1); break;
				case "inactive": promo.Active = false; break;
				case "used-up": promo.UsageLimit = 1; promo.TimesUsed = 1; break;
			}
			db.PromoCodes.Add(promo);
			await db.SaveChangesAsync(TestContext.Current.CancellationToken);
			var service = TestUtils.CreateOrderService(db);

			var quote = await service.QuoteAsync(new QuoteRequest { Lines = new List<CartLineRequest> { Line(product) }, PromoCode = "PROMO" }, TestContext.Current.CancellationToken);

			// A code the customer entered that does not apply blocks checkout until they remove it.
			Assert.False(quote.IsValid);
			Assert.False(quote.PromoApplied);
			Assert.Equal("shop.promoExpired", quote.PromoProblem?.Code);
			Assert.Equal(0m, quote.DiscountTotal);
		}

		[Fact]
		public async Task Quote_UnknownPromo_ReportsInvalid()
		{
			using var db = TestUtils.CreateInMemoryDbContext();
			var product = TestUtils.CreateProduct();
			db.Products.Add(product);
			await db.SaveChangesAsync(TestContext.Current.CancellationToken);
			var service = TestUtils.CreateOrderService(db);

			var quote = await service.QuoteAsync(new QuoteRequest { Lines = new List<CartLineRequest> { Line(product) }, PromoCode = "NOPE" }, TestContext.Current.CancellationToken);

			Assert.Equal("shop.promoInvalid", quote.PromoProblem?.Code);
		}

		[Fact]
		public async Task Quote_PromoBelowMinimumOrder_ReportsProblem()
		{
			using var db = TestUtils.CreateInMemoryDbContext();
			var product = TestUtils.CreateProduct("Umbrella", 20m);
			db.Products.Add(product);
			db.PromoCodes.Add(new Promo { Code = "BIG", Discount = 0.2m, MinimumOrderTotal = 100m });
			await db.SaveChangesAsync(TestContext.Current.CancellationToken);
			var service = TestUtils.CreateOrderService(db);

			var quote = await service.QuoteAsync(new QuoteRequest { Lines = new List<CartLineRequest> { Line(product) }, PromoCode = "BIG" }, TestContext.Current.CancellationToken);

			Assert.False(quote.PromoApplied);
			Assert.Equal("shop.promoMinimumOrder", quote.PromoProblem?.Code);
			Assert.Contains("minimum order", quote.PromoProblem!.Message);
		}

		[Fact]
		public async Task Quote_BrandRestrictedPromo_DiscountsOnlyMatchingLines()
		{
			using var db = TestUtils.CreateInMemoryDbContext();
			var eblJersey = TestUtils.CreateJersey("EBL Jersey", 30m, Brand.EBLeague);
			var bgUmbrella = TestUtils.CreateProduct("Umbrella", 20m, brand: Brand.BellumGens);
			db.Products.AddRange(eblJersey, bgUmbrella);
			db.PromoCodes.Add(new Promo { Code = "EBL", Discount = 0.5m, Brand = Brand.EBLeague });
			await db.SaveChangesAsync(TestContext.Current.CancellationToken);
			var service = TestUtils.CreateOrderService(db);
			var maleL = eblJersey.Variants.First(v => v.Cut == JerseyCut.Male);

			var quote = await service.QuoteAsync(new QuoteRequest
			{
				Lines = new List<CartLineRequest> { Line(eblJersey, 1, maleL), Line(bgUmbrella) },
				PromoCode = "EBL"
			}, TestContext.Current.CancellationToken);

			Assert.True(quote.PromoApplied);
			Assert.Equal(15m, quote.DiscountTotal);
			Assert.Equal(50m, quote.Subtotal);
			Assert.Equal(35m + 6m, quote.Total);
		}

		[Fact]
		public async Task Quote_ProductWithVariants_RequiresVariant()
		{
			using var db = TestUtils.CreateInMemoryDbContext();
			var jersey = TestUtils.CreateJersey();
			db.Products.Add(jersey);
			await db.SaveChangesAsync(TestContext.Current.CancellationToken);
			var service = TestUtils.CreateOrderService(db);

			var quote = await service.QuoteAsync(new QuoteRequest { Lines = new List<CartLineRequest> { Line(jersey) } }, TestContext.Current.CancellationToken);

			Assert.False(quote.IsValid);
			Assert.Equal("shop.optionRequired", quote.Lines[0].Problem?.Code);
		}

		[Fact]
		public async Task Quote_StockIsCheckedAcrossLinesForTheSameVariant()
		{
			using var db = TestUtils.CreateInMemoryDbContext();
			var jersey = TestUtils.CreateJersey();
			db.Products.Add(jersey);
			await db.SaveChangesAsync(TestContext.Current.CancellationToken);
			var service = TestUtils.CreateOrderService(db);
			var maleL = jersey.Variants.First(v => v.Cut == JerseyCut.Male);

			var quote = await service.QuoteAsync(new QuoteRequest
			{
				Lines = new List<CartLineRequest> { Line(jersey, 3, maleL), Line(jersey, 3, maleL) }
			}, TestContext.Current.CancellationToken);

			Assert.False(quote.IsValid);
			Assert.All(quote.Lines, l =>
			{
				Assert.Equal("shop.lowStock", l.Problem?.Code);
				Assert.Equal(5, l.Problem!.Params!["stock"]);
				Assert.Equal("Only 5 left in stock.", l.Problem.Message);
			});
		}

		[Fact]
		public async Task Quote_InactiveProduct_ReportsUnavailable()
		{
			using var db = TestUtils.CreateInMemoryDbContext();
			var product = TestUtils.CreateProduct(active: false);
			db.Products.Add(product);
			await db.SaveChangesAsync(TestContext.Current.CancellationToken);
			var service = TestUtils.CreateOrderService(db);

			var quote = await service.QuoteAsync(new QuoteRequest { Lines = new List<CartLineRequest> { Line(product) } }, TestContext.Current.CancellationToken);

			Assert.False(quote.IsValid);
			Assert.Equal("shop.productUnavailable", quote.Lines[0].Problem?.Code);
		}

		[Fact]
		public async Task Quote_QuantityAboveMaximum_ReportsProblem()
		{
			using var db = TestUtils.CreateInMemoryDbContext();
			var product = TestUtils.CreateProduct();
			db.Products.Add(product);
			await db.SaveChangesAsync(TestContext.Current.CancellationToken);
			var service = TestUtils.CreateOrderService(db, settings: s => s.MaxQuantityPerLine = 2);

			var quote = await service.QuoteAsync(new QuoteRequest { Lines = new List<CartLineRequest> { Line(product, 3) } }, TestContext.Current.CancellationToken);

			Assert.Equal("shop.quantityOutOfRange", quote.Lines[0].Problem?.Code);
			Assert.Equal(2, quote.Lines[0].Problem!.Params!["max"]);
		}

		[Fact]
		public async Task CreateOrder_ReservesStockAndSnapshotsLines()
		{
			using var db = TestUtils.CreateInMemoryDbContext();
			var jersey = TestUtils.CreateJersey("EBL Jersey", 30m);
			var umbrella = TestUtils.CreateProduct("Umbrella", 15m, stock: 3);
			db.Products.AddRange(jersey, umbrella);
			await db.SaveChangesAsync(TestContext.Current.CancellationToken);
			var service = TestUtils.CreateOrderService(db);
			var femaleM = jersey.Variants.First(v => v.Cut == JerseyCut.Female);

			var order = await service.CreateOrderAsync(TestUtils.CreateOrderRequest(Line(jersey, 1, femaleM), Line(umbrella, 2)), "user1", TestContext.Current.CancellationToken);

			Assert.Equal(OrderStatus.AwaitingPayment, order.Status);
			Assert.Equal("user1", order.UserId);
			Assert.Equal(60m, order.Subtotal);
			Assert.Equal(0m, order.ShippingCost);
			Assert.Equal(60m, order.Total);
			Assert.Equal("EUR", order.Currency);
			Assert.True(order.ExpiresOn > DateTimeOffset.Now.AddMinutes(50));
			Assert.Equal(2, order.Items.Count);
			var jerseyLine = order.Items.Single(i => i.ProductId == jersey.Id);
			Assert.Equal("EBL Jersey", jerseyLine.ProductName);
			Assert.Equal("Female / M", jerseyLine.VariantName);
			Assert.Equal(30m, jerseyLine.UnitPrice);
			Assert.Equal(0, femaleM.StockQuantity);
			Assert.Equal(1, umbrella.StockQuantity);
			Assert.StartsWith($"BG-{DateTime.Now.Year}-", order.OrderNumber);
			Assert.Single(db.ShopOrders);
		}

		[Fact]
		public async Task CreateOrder_UnusablePromo_Throws()
		{
			using var db = TestUtils.CreateInMemoryDbContext();
			var product = TestUtils.CreateProduct();
			db.Products.Add(product);
			await db.SaveChangesAsync(TestContext.Current.CancellationToken);
			var service = TestUtils.CreateOrderService(db);
			var request = TestUtils.CreateOrderRequest(Line(product));
			request.PromoCode = "MISSING";

			var exception = await Assert.ThrowsAsync<ShopValidationException>(() => service.CreateOrderAsync(request, null, TestContext.Current.CancellationToken));

			Assert.Contains(exception.Problems, p => p.Code == "shop.promoInvalid");
			Assert.Empty(db.ShopOrders);
		}

		[Fact]
		public async Task CreateOrder_SoldOut_ThrowsWithQuote()
		{
			using var db = TestUtils.CreateInMemoryDbContext();
			var product = TestUtils.CreateProduct(stock: 0);
			db.Products.Add(product);
			await db.SaveChangesAsync(TestContext.Current.CancellationToken);
			var service = TestUtils.CreateOrderService(db);

			var exception = await Assert.ThrowsAsync<ShopValidationException>(() => service.CreateOrderAsync(TestUtils.CreateOrderRequest(Line(product)), null, TestContext.Current.CancellationToken));

			Assert.NotNull(exception.Quote);
			Assert.Equal("shop.soldOut", exception.Quote!.Lines[0].Problem?.Code);
			Assert.Equal(0, product.StockQuantity);
		}

		[Fact]
		public async Task ApplyPaymentStatus_Completed_MarksPaidOnce_SendsOneEmail_DoesNotRecountPromo()
		{
			using var db = TestUtils.CreateInMemoryDbContext();
			var promo = new Promo { Code = "SAVE10", Discount = 0.1m };
			db.PromoCodes.Add(promo);
			var order = TestUtils.CreateShopOrder();
			order.PromoCode = "SAVE10";
			order.Items.Add(new OrderItem { ProductId = Guid.NewGuid(), ProductName = "Umbrella", UnitPrice = 30m, Quantity = 1, LineTotal = 30m });
			var payment = new Payment { OrderId = order.Id, ProviderOrderId = "rev_1", Amount = 36m };
			order.Payments.Add(payment);
			db.ShopOrders.Add(order);
			await db.SaveChangesAsync(TestContext.Current.CancellationToken);
			var email = TestUtils.CreateMockEmailSender();
			var service = TestUtils.CreateOrderService(db, email);

			bool first = await service.ApplyPaymentStatusAsync(payment, PaymentStatus.Completed, "ORDER_COMPLETED", "{}", TestContext.Current.CancellationToken);
			bool second = await service.ApplyPaymentStatusAsync(payment, PaymentStatus.Completed, "ORDER_COMPLETED", "{}", TestContext.Current.CancellationToken);

			Assert.True(first);
			Assert.False(second);
			Assert.Equal(OrderStatus.Paid, order.Status);
			Assert.NotNull(order.PaidOn);
			Assert.Equal(PaymentStatus.Completed, payment.Status);
			Assert.Equal("ORDER_COMPLETED", payment.LastEventType);
			Assert.Equal(0, promo.TimesUsed);
			email.Verify(m => m.SendEmailAsync("customer@example.com", It.Is<string>(s => s.Contains(order.OrderNumber)), It.Is<string>(b => b.Contains("Umbrella"))), Times.Once);
		}

		[Fact]
		public async Task ApplyPaymentStatus_Failed_KeepsOrderAwaitingPayment()
		{
			using var db = TestUtils.CreateInMemoryDbContext();
			var order = TestUtils.CreateShopOrder();
			var payment = new Payment { OrderId = order.Id, ProviderOrderId = "rev_1", Amount = 36m };
			order.Payments.Add(payment);
			db.ShopOrders.Add(order);
			await db.SaveChangesAsync(TestContext.Current.CancellationToken);
			var email = TestUtils.CreateMockEmailSender();
			var service = TestUtils.CreateOrderService(db, email);

			await service.ApplyPaymentStatusAsync(payment, PaymentStatus.Failed, "ORDER_PAYMENT_DECLINED", null, TestContext.Current.CancellationToken);

			Assert.Equal(PaymentStatus.Failed, payment.Status);
			Assert.Equal(OrderStatus.AwaitingPayment, order.Status);
			email.Verify(m => m.SendEmailAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
		}

		[Fact]
		public async Task ApplyPaymentStatus_NeverRegressesACompletedPayment()
		{
			using var db = TestUtils.CreateInMemoryDbContext();
			var order = TestUtils.CreateShopOrder(OrderStatus.Paid);
			var payment = new Payment { OrderId = order.Id, ProviderOrderId = "rev_1", Amount = 36m, Status = PaymentStatus.Completed };
			order.Payments.Add(payment);
			db.ShopOrders.Add(order);
			await db.SaveChangesAsync(TestContext.Current.CancellationToken);
			var service = TestUtils.CreateOrderService(db);

			bool changed = await service.ApplyPaymentStatusAsync(payment, PaymentStatus.Failed, "ORDER_PAYMENT_FAILED", null, TestContext.Current.CancellationToken);

			Assert.False(changed);
			Assert.Equal(PaymentStatus.Completed, payment.Status);
			Assert.Equal(OrderStatus.Paid, order.Status);
		}

		[Fact]
		public async Task Cancel_ReleasesReservedStock()
		{
			using var db = TestUtils.CreateInMemoryDbContext();
			var jersey = TestUtils.CreateJersey();
			var umbrella = TestUtils.CreateProduct("Umbrella", 15m, stock: 2);
			db.Products.AddRange(jersey, umbrella);
			await db.SaveChangesAsync(TestContext.Current.CancellationToken);
			var service = TestUtils.CreateOrderService(db);
			var maleL = jersey.Variants.First(v => v.Cut == JerseyCut.Male);
			var order = await service.CreateOrderAsync(TestUtils.CreateOrderRequest(Line(jersey, 2, maleL), Line(umbrella, 2)), null, TestContext.Current.CancellationToken);
			Assert.Equal(3, maleL.StockQuantity);
			Assert.Equal(0, umbrella.StockQuantity);

			await service.CancelAsync(order, "Test", TestContext.Current.CancellationToken);

			Assert.Equal(OrderStatus.Cancelled, order.Status);
			Assert.Equal(5, maleL.StockQuantity);
			Assert.Equal(2, umbrella.StockQuantity);
		}

		[Fact]
		public async Task CreateOrder_WithPromo_ReservesUse_AndCancelReleasesIt()
		{
			using var db = TestUtils.CreateInMemoryDbContext();
			var product = TestUtils.CreateProduct();
			var promo = new Promo { Code = "SAVE10", Discount = 0.1m, UsageLimit = 5, TimesUsed = 2 };
			db.Products.Add(product);
			db.PromoCodes.Add(promo);
			await db.SaveChangesAsync(TestContext.Current.CancellationToken);
			var service = TestUtils.CreateOrderService(db);
			var request = TestUtils.CreateOrderRequest(Line(product));
			request.PromoCode = "save10";

			var order = await service.CreateOrderAsync(request, null, TestContext.Current.CancellationToken);
			Assert.Equal(3, promo.TimesUsed);

			await service.CancelAsync(order, "Test", TestContext.Current.CancellationToken);
			Assert.Equal(2, promo.TimesUsed);
		}

		[Fact]
		public async Task CreateOrder_PromoLimitTakenByUnpaidOrder_Throws()
		{
			using var db = TestUtils.CreateInMemoryDbContext();
			var product = TestUtils.CreateProduct();
			db.Products.Add(product);
			db.PromoCodes.Add(new Promo { Code = "ONCE", Discount = 0.1m, UsageLimit = 1 });
			await db.SaveChangesAsync(TestContext.Current.CancellationToken);
			var service = TestUtils.CreateOrderService(db);
			var request = TestUtils.CreateOrderRequest(Line(product));
			request.PromoCode = "ONCE";
			await service.CreateOrderAsync(request, null, TestContext.Current.CancellationToken);

			var exception = await Assert.ThrowsAsync<ShopValidationException>(() => service.CreateOrderAsync(request, null, TestContext.Current.CancellationToken));

			Assert.Contains(exception.Problems, p => p.Code == "shop.promoExpired");
			Assert.Single(db.ShopOrders);
		}

		[Fact]
		public async Task ApplyPaymentStatus_CompletedAfterCancel_ReinstatesWhenStockIsAvailable()
		{
			using var db = TestUtils.CreateInMemoryDbContext();
			var umbrella = TestUtils.CreateProduct("Umbrella", 15m, stock: 2);
			var promo = new Promo { Code = "SAVE10", Discount = 0.1m };
			db.Products.Add(umbrella);
			db.PromoCodes.Add(promo);
			await db.SaveChangesAsync(TestContext.Current.CancellationToken);
			var email = TestUtils.CreateMockEmailSender();
			var service = TestUtils.CreateOrderService(db, email);
			var request = TestUtils.CreateOrderRequest(Line(umbrella, 2));
			request.PromoCode = "SAVE10";
			var order = await service.CreateOrderAsync(request, null, TestContext.Current.CancellationToken);
			var payment = new Payment { OrderId = order.Id, ProviderOrderId = "rev_1", Amount = order.Total };
			order.Payments.Add(payment);
			await service.CancelAsync(order, "Payment window expired.", TestContext.Current.CancellationToken);
			Assert.Equal(2, umbrella.StockQuantity);
			Assert.Equal(0, promo.TimesUsed);

			bool changed = await service.ApplyPaymentStatusAsync(payment, PaymentStatus.Completed, "ORDER_COMPLETED", "{}", TestContext.Current.CancellationToken);

			Assert.True(changed);
			Assert.Equal(OrderStatus.Paid, order.Status);
			Assert.NotNull(order.PaidOn);
			Assert.Equal(0, umbrella.StockQuantity);
			Assert.Equal(1, promo.TimesUsed);
			email.Verify(m => m.SendEmailAsync(order.Email, It.IsAny<string>(), It.IsAny<string>()), Times.Once);
		}

		[Fact]
		public async Task ApplyPaymentStatus_CompletedAfterCancel_StaysCancelledWhenStockIsGone()
		{
			using var db = TestUtils.CreateInMemoryDbContext();
			var umbrella = TestUtils.CreateProduct("Umbrella", 15m, stock: 1);
			db.Products.Add(umbrella);
			await db.SaveChangesAsync(TestContext.Current.CancellationToken);
			var email = TestUtils.CreateMockEmailSender();
			var service = TestUtils.CreateOrderService(db, email);
			var order = await service.CreateOrderAsync(TestUtils.CreateOrderRequest(Line(umbrella)), null, TestContext.Current.CancellationToken);
			var payment = new Payment { OrderId = order.Id, ProviderOrderId = "rev_1", Amount = order.Total };
			order.Payments.Add(payment);
			await service.CancelAsync(order, "Payment window expired.", TestContext.Current.CancellationToken);
			umbrella.StockQuantity = 0;
			await db.SaveChangesAsync(TestContext.Current.CancellationToken);

			bool changed = await service.ApplyPaymentStatusAsync(payment, PaymentStatus.Completed, "ORDER_COMPLETED", "{}", TestContext.Current.CancellationToken);

			Assert.True(changed);
			Assert.Equal(OrderStatus.Cancelled, order.Status);
			Assert.Equal(PaymentStatus.Completed, payment.Status);
			Assert.Equal(0, umbrella.StockQuantity);
			email.Verify(m => m.SendEmailAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
		}

		[Fact]
		public async Task Cancel_IgnoresPaidOrders()
		{
			using var db = TestUtils.CreateInMemoryDbContext();
			var order = TestUtils.CreateShopOrder(OrderStatus.Paid);
			db.ShopOrders.Add(order);
			await db.SaveChangesAsync(TestContext.Current.CancellationToken);
			var service = TestUtils.CreateOrderService(db);

			await service.CancelAsync(order, "Test", TestContext.Current.CancellationToken);

			Assert.Equal(OrderStatus.Paid, order.Status);
		}

		[Fact]
		public async Task UpdateStatus_PaidToShipped_SetsShippedOnAndEmailsTracking()
		{
			using var db = TestUtils.CreateInMemoryDbContext();
			var order = TestUtils.CreateShopOrder(OrderStatus.Paid);
			order.Language = "en";
			db.ShopOrders.Add(order);
			await db.SaveChangesAsync(TestContext.Current.CancellationToken);
			var email = TestUtils.CreateMockEmailSender();
			var service = TestUtils.CreateOrderService(db, email);

			await service.UpdateStatusAsync(order, new OrderStatusUpdate { Status = OrderStatus.Shipped, TrackingNumber = "SPD123" }, TestContext.Current.CancellationToken);

			Assert.Equal(OrderStatus.Shipped, order.Status);
			Assert.NotNull(order.ShippedOn);
			Assert.Equal("SPD123", order.TrackingNumber);
			email.Verify(m => m.SendEmailAsync("customer@example.com", It.Is<string>(s => s.Contains("shipped")), It.Is<string>(b => b.Contains("SPD123"))), Times.Once);
		}

		[Theory]
		[InlineData(OrderStatus.AwaitingPayment, OrderStatus.Shipped)]
		[InlineData(OrderStatus.Paid, OrderStatus.Cancelled)]
		[InlineData(OrderStatus.Delivered, OrderStatus.Paid)]
		[InlineData(OrderStatus.Paid, OrderStatus.Refunded)]
		public async Task UpdateStatus_IllegalTransition_Throws(OrderStatus from, OrderStatus to)
		{
			using var db = TestUtils.CreateInMemoryDbContext();
			var order = TestUtils.CreateShopOrder(from);
			db.ShopOrders.Add(order);
			await db.SaveChangesAsync(TestContext.Current.CancellationToken);
			var service = TestUtils.CreateOrderService(db);

			await Assert.ThrowsAsync<ShopValidationException>(() => service.UpdateStatusAsync(order, new OrderStatusUpdate { Status = to }, TestContext.Current.CancellationToken));

			Assert.Equal(from, order.Status);
		}

		[Fact]
		public async Task UpdateStatus_AwaitingPaymentToCancelled_ReleasesStock()
		{
			using var db = TestUtils.CreateInMemoryDbContext();
			var umbrella = TestUtils.CreateProduct("Umbrella", 15m, stock: 1);
			db.Products.Add(umbrella);
			await db.SaveChangesAsync(TestContext.Current.CancellationToken);
			var service = TestUtils.CreateOrderService(db);
			var order = await service.CreateOrderAsync(TestUtils.CreateOrderRequest(Line(umbrella)), null, TestContext.Current.CancellationToken);
			Assert.Equal(0, umbrella.StockQuantity);

			await service.UpdateStatusAsync(order, new OrderStatusUpdate { Status = OrderStatus.Cancelled, Note = "Customer asked" }, TestContext.Current.CancellationToken);

			Assert.Equal(OrderStatus.Cancelled, order.Status);
			Assert.Equal("Customer asked", order.AdminNote);
			Assert.Equal(1, umbrella.StockQuantity);
		}

		[Fact]
		public void EmailTemplates_UseOrderLanguage()
		{
			var order = TestUtils.CreateShopOrder(OrderStatus.Paid);
			order.Items.Add(new OrderItem { ProductName = "Umbrella", Quantity = 2, UnitPrice = 15m, LineTotal = 30m });
			var options = TestUtils.CreateShopOptions().Value;

			order.Language = "bg";
			var bg = ShopEmailTemplates.OrderConfirmation(order, options);
			order.Language = "en";
			var en = ShopEmailTemplates.OrderConfirmation(order, options);

			Assert.Contains("Поръчка", bg.Subject);
			Assert.Contains("/bg/shop/order/", bg.Body);
			Assert.Contains("Order", en.Subject);
			Assert.Contains("/en/shop/order/", en.Body);
			Assert.Contains("2 × Umbrella", en.Body);
			Assert.Contains("36.00 EUR", en.Body);
		}

		[Fact]
		public async Task Quote_WithoutPromo_IsValid()
		{
			using var db = TestUtils.CreateInMemoryDbContext();
			var product = TestUtils.CreateProduct("Umbrella", 20m);
			db.Products.Add(product);
			await db.SaveChangesAsync(TestContext.Current.CancellationToken);
			var service = TestUtils.CreateOrderService(db);

			var quote = await service.QuoteAsync(new QuoteRequest { Lines = new List<CartLineRequest> { Line(product) } }, TestContext.Current.CancellationToken);

			Assert.True(quote.IsValid);
		}

		[Fact]
		public async Task CreateOrder_EventPickup_StoresNoAddress()
		{
			using var db = TestUtils.CreateInMemoryDbContext();
			var product = TestUtils.CreateProduct("Umbrella", 20m);
			db.Products.Add(product);
			await db.SaveChangesAsync(TestContext.Current.CancellationToken);
			var service = TestUtils.CreateOrderService(db);
			var request = TestUtils.CreateOrderRequest(Line(product));
			request.DeliveryMethod = DeliveryMethod.EventPickup;
			request.City = null;
			request.StreetAddress = "  typed by mistake  ";

			var order = await service.CreateOrderAsync(request, null, TestContext.Current.CancellationToken);

			Assert.Equal(DeliveryMethod.EventPickup, order.DeliveryMethod);
			Assert.Null(order.City);
			Assert.Null(order.StreetAddress);
			Assert.Null(order.PostalCode);
		}

		[Theory]
		[InlineData(DeliveryMethod.Courier, null, "bul. Vitosha 1", false)]
		[InlineData(DeliveryMethod.Courier, "Sofia", "  ", false)]
		[InlineData(DeliveryMethod.Courier, "Sofia", "bul. Vitosha 1", true)]
		[InlineData(DeliveryMethod.EventPickup, null, null, true)]
		public void CreateOrderRequest_RequiresAnAddressOnlyForCourierDelivery(DeliveryMethod method, string? city, string? street, bool valid)
		{
			var request = TestUtils.CreateOrderRequest(new CartLineRequest { ProductId = Guid.NewGuid() });
			request.DeliveryMethod = method;
			request.City = city;
			request.StreetAddress = street;
			var results = new List<System.ComponentModel.DataAnnotations.ValidationResult>();

			bool isValid = System.ComponentModel.DataAnnotations.Validator.TryValidateObject(
				request, new System.ComponentModel.DataAnnotations.ValidationContext(request), results, validateAllProperties: true);

			Assert.Equal(valid, isValid);
		}

		[Theory]
		[InlineData(PaymentStatus.Pending, -5, true)]
		[InlineData(PaymentStatus.Authorised, -14, true)]
		[InlineData(PaymentStatus.Pending, -16, false)]
		[InlineData(PaymentStatus.Failed, -5, false)]
		[InlineData(PaymentStatus.Cancelled, -5, false)]
		public void IsPaymentInProgress_HoldsAnExpiredOrderOnlyWhileTheProviderIsStillTakingThePayment(PaymentStatus status, int expiredMinutesAgo, bool expected)
		{
			using var db = TestUtils.CreateInMemoryDbContext();
			var service = TestUtils.CreateOrderService(db, configure: o => o.PendingPaymentGraceMinutes = 15);
			var now = DateTimeOffset.Now;
			var order = TestUtils.CreateShopOrder(expiresOn: now.AddMinutes(expiredMinutesAgo));

			Assert.Equal(expected, service.IsPaymentInProgress(order, status, now));
		}

		[Fact]
		public async Task ApplyPaymentStatus_CompletedOnACancelledOrderWhoseStockIsGone_LeavesANoteToRefundIt()
		{
			using var db = TestUtils.CreateInMemoryDbContext();
			var product = TestUtils.CreateProduct("Umbrella", 15m, stock: 0);
			db.Products.Add(product);
			var order = TestUtils.CreateShopOrder(OrderStatus.Cancelled);
			order.Items.Add(new OrderItem { ProductId = product.Id, ProductName = product.Name, UnitPrice = 15m, Quantity = 2, LineTotal = 30m });
			var payment = new Payment { OrderId = order.Id, ProviderOrderId = "rev_late", Amount = 36m, Status = PaymentStatus.Pending };
			order.Payments.Add(payment);
			db.ShopOrders.Add(order);
			await db.SaveChangesAsync(TestContext.Current.CancellationToken);
			var service = TestUtils.CreateOrderService(db);

			await service.ApplyPaymentStatusAsync(payment, PaymentStatus.Completed, "ORDER_COMPLETED", null, TestContext.Current.CancellationToken);

			Assert.Equal(OrderStatus.Cancelled, order.Status);
			Assert.Equal(PaymentStatus.Completed, payment.Status);
			Assert.Contains("Refund it", order.AdminNote);
		}

		[Fact]
		public async Task CreateOrder_CashOnDelivery_IsConfirmedReservesStockAndEmailsTheCustomer()
		{
			using var db = TestUtils.CreateInMemoryDbContext();
			var product = TestUtils.CreateProduct("Umbrella", 15m, stock: 3);
			db.Products.Add(product);
			await db.SaveChangesAsync(TestContext.Current.CancellationToken);
			var email = TestUtils.CreateMockEmailSender();
			var service = TestUtils.CreateOrderService(db, email);
			var request = TestUtils.CreateOrderRequest(Line(product, 2));
			request.PaymentMethod = PaymentMethod.CashOnDelivery;
			request.Language = "en";

			var order = await service.CreateOrderAsync(request, null, TestContext.Current.CancellationToken);

			Assert.Equal(OrderStatus.Confirmed, order.Status);
			Assert.Equal(PaymentMethod.CashOnDelivery, order.PaymentMethod);
			Assert.Null(order.PaidOn);
			Assert.Equal(1, product.StockQuantity);
			email.Verify(m => m.SendEmailAsync("customer@example.com", It.Is<string>(s => s.Contains("confirmed")), It.Is<string>(b => b.Contains("to the courier on delivery"))), Times.Once);
		}

		[Fact]
		public async Task CreateOrder_Revolut_DoesNotEmailBeforePayment()
		{
			using var db = TestUtils.CreateInMemoryDbContext();
			var product = TestUtils.CreateProduct("Umbrella", 15m);
			db.Products.Add(product);
			await db.SaveChangesAsync(TestContext.Current.CancellationToken);
			var email = TestUtils.CreateMockEmailSender();
			var service = TestUtils.CreateOrderService(db, email);

			var order = await service.CreateOrderAsync(TestUtils.CreateOrderRequest(Line(product)), null, TestContext.Current.CancellationToken);

			Assert.Equal(OrderStatus.AwaitingPayment, order.Status);
			Assert.Equal(PaymentMethod.Revolut, order.PaymentMethod);
			email.Verify(m => m.SendEmailAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
		}

		[Theory]
		[InlineData(OrderStatus.Confirmed)]
		[InlineData(OrderStatus.Shipped)]
		public async Task UpdateStatus_CashOnDeliveryDelivered_MarksPaid(OrderStatus from)
		{
			using var db = TestUtils.CreateInMemoryDbContext();
			var order = TestUtils.CreateShopOrder(from);
			order.PaymentMethod = PaymentMethod.CashOnDelivery;
			db.ShopOrders.Add(order);
			await db.SaveChangesAsync(TestContext.Current.CancellationToken);
			var service = TestUtils.CreateOrderService(db);

			await service.UpdateStatusAsync(order, new OrderStatusUpdate { Status = OrderStatus.Delivered }, TestContext.Current.CancellationToken);

			Assert.Equal(OrderStatus.Delivered, order.Status);
			Assert.NotNull(order.PaidOn);
		}

		[Fact]
		public async Task UpdateStatus_CashOnDeliveryConfirmedToShipped_EmailsTheAmountToPay()
		{
			using var db = TestUtils.CreateInMemoryDbContext();
			var order = TestUtils.CreateShopOrder(OrderStatus.Confirmed);
			order.PaymentMethod = PaymentMethod.CashOnDelivery;
			order.Language = "en";
			db.ShopOrders.Add(order);
			await db.SaveChangesAsync(TestContext.Current.CancellationToken);
			var email = TestUtils.CreateMockEmailSender();
			var service = TestUtils.CreateOrderService(db, email);

			await service.UpdateStatusAsync(order, new OrderStatusUpdate { Status = OrderStatus.Shipped, TrackingNumber = "SPD9" }, TestContext.Current.CancellationToken);

			Assert.Equal(OrderStatus.Shipped, order.Status);
			Assert.NotNull(order.ShippedOn);
			Assert.Null(order.PaidOn);
			email.Verify(m => m.SendEmailAsync("customer@example.com", It.Is<string>(s => s.Contains("shipped")), It.Is<string>(b => b.Contains("36.00 EUR</b> ready for the courier"))), Times.Once);
		}

		[Theory]
		[InlineData(OrderStatus.Confirmed)]
		[InlineData(OrderStatus.Shipped)]
		public async Task UpdateStatus_CashOnDeliveryCancelled_ReleasesStock(OrderStatus from)
		{
			using var db = TestUtils.CreateInMemoryDbContext();
			var umbrella = TestUtils.CreateProduct("Umbrella", 15m, stock: 0);
			db.Products.Add(umbrella);
			var order = TestUtils.CreateShopOrder(from);
			order.PaymentMethod = PaymentMethod.CashOnDelivery;
			order.Items.Add(new OrderItem { ProductId = umbrella.Id, ProductName = umbrella.Name, UnitPrice = 15m, Quantity = 2, LineTotal = 30m });
			db.ShopOrders.Add(order);
			await db.SaveChangesAsync(TestContext.Current.CancellationToken);
			var service = TestUtils.CreateOrderService(db);

			await service.UpdateStatusAsync(order, new OrderStatusUpdate { Status = OrderStatus.Cancelled }, TestContext.Current.CancellationToken);

			Assert.Equal(OrderStatus.Cancelled, order.Status);
			Assert.Equal(2, umbrella.StockQuantity);
		}

		[Fact]
		public async Task UpdateStatus_PaidOnlineShippedOrder_CannotBeCancelled()
		{
			using var db = TestUtils.CreateInMemoryDbContext();
			var order = TestUtils.CreateShopOrder(OrderStatus.Shipped);
			db.ShopOrders.Add(order);
			await db.SaveChangesAsync(TestContext.Current.CancellationToken);
			var service = TestUtils.CreateOrderService(db);

			await Assert.ThrowsAsync<ShopValidationException>(() => service.UpdateStatusAsync(order, new OrderStatusUpdate { Status = OrderStatus.Cancelled }, TestContext.Current.CancellationToken));

			Assert.Equal(OrderStatus.Shipped, order.Status);
		}

		[Fact]
		public async Task CreateOrder_ReplacingAnUnpaidOrder_ReleasesItsStockAndPromoForTheNewOne()
		{
			using var db = TestUtils.CreateInMemoryDbContext();
			// The last unit and the last use of the code: the new order only fits once the old one lets go of them.
			var umbrella = TestUtils.CreateProduct("Umbrella", 15m, stock: 1);
			var promo = new Promo { Code = "ONCE", Discount = 0.1m, UsageLimit = 1 };
			db.Products.Add(umbrella);
			db.PromoCodes.Add(promo);
			await db.SaveChangesAsync(TestContext.Current.CancellationToken);
			var service = TestUtils.CreateOrderService(db);
			var request = TestUtils.CreateOrderRequest(Line(umbrella));
			request.PromoCode = "ONCE";
			var first = await service.CreateOrderAsync(request, null, TestContext.Current.CancellationToken);

			request.PaymentMethod = PaymentMethod.CashOnDelivery;
			request.ReplacesOrderId = first.Id;
			request.Email = " CUSTOMER@example.com ";
			var second = await service.CreateOrderAsync(request, null, TestContext.Current.CancellationToken);

			Assert.Equal(OrderStatus.Cancelled, first.Status);
			Assert.Equal($"Replaced by order {second.OrderNumber}.", first.AdminNote);
			Assert.Equal(OrderStatus.Confirmed, second.Status);
			Assert.True(second.DiscountTotal > 0);
			Assert.Equal(0, umbrella.StockQuantity);
			Assert.Equal(1, promo.TimesUsed);
		}

		[Fact]
		public async Task CreateOrder_ReplacementThatFails_LeavesTheOldOrderHoldingItsStock()
		{
			using var db = TestUtils.CreateInMemoryDbContext();
			var umbrella = TestUtils.CreateProduct("Umbrella", 15m, stock: 1);
			db.Products.Add(umbrella);
			await db.SaveChangesAsync(TestContext.Current.CancellationToken);
			var service = TestUtils.CreateOrderService(db);
			var first = await service.CreateOrderAsync(TestUtils.CreateOrderRequest(Line(umbrella)), null, TestContext.Current.CancellationToken);
			var request = TestUtils.CreateOrderRequest(Line(umbrella, 2));
			request.ReplacesOrderId = first.Id;

			await Assert.ThrowsAsync<ShopValidationException>(() => service.CreateOrderAsync(request, null, TestContext.Current.CancellationToken));

			// Nothing was saved: the stored order still awaits payment and still holds the unit.
			db.ChangeTracker.Clear();
			Assert.Equal(OrderStatus.AwaitingPayment, db.ShopOrders.Single(o => o.Id == first.Id).Status);
			Assert.Equal(0, db.Products.Single(p => p.Id == umbrella.Id).StockQuantity);
			Assert.Single(db.ShopOrders);
		}

		[Theory]
		[InlineData("other-email")]
		[InlineData("paid")]
		[InlineData("payment-authorised")]
		public async Task CreateOrder_DoesNotReplaceAnOrderItShouldNotTouch(string kind)
		{
			using var db = TestUtils.CreateInMemoryDbContext();
			var umbrella = TestUtils.CreateProduct("Umbrella", 15m, stock: 2);
			db.Products.Add(umbrella);
			await db.SaveChangesAsync(TestContext.Current.CancellationToken);
			var service = TestUtils.CreateOrderService(db);
			var first = await service.CreateOrderAsync(TestUtils.CreateOrderRequest(Line(umbrella)), null, TestContext.Current.CancellationToken);
			var request = TestUtils.CreateOrderRequest(Line(umbrella));
			request.ReplacesOrderId = first.Id;
			var expected = OrderStatus.AwaitingPayment;
			switch (kind)
			{
				case "other-email":
					request.Email = "someone.else@example.com";
					break;
				case "paid":
					first.Status = OrderStatus.Paid;
					expected = OrderStatus.Paid;
					break;
				case "payment-authorised":
					first.Payments.Add(new Payment { OrderId = first.Id, ProviderOrderId = "rev_1", Amount = 21m, Status = PaymentStatus.Authorised });
					break;
			}
			await db.SaveChangesAsync(TestContext.Current.CancellationToken);

			await service.CreateOrderAsync(request, null, TestContext.Current.CancellationToken);

			Assert.Equal(expected, first.Status);
			Assert.Equal(0, umbrella.StockQuantity);
		}

		[Fact]
		public async Task CreateOrder_ReplacingAnUnknownOrder_PlacesTheOrder()
		{
			using var db = TestUtils.CreateInMemoryDbContext();
			var umbrella = TestUtils.CreateProduct("Umbrella", 15m, stock: 1);
			db.Products.Add(umbrella);
			await db.SaveChangesAsync(TestContext.Current.CancellationToken);
			var service = TestUtils.CreateOrderService(db);
			var request = TestUtils.CreateOrderRequest(Line(umbrella));
			request.ReplacesOrderId = Guid.NewGuid();

			var order = await service.CreateOrderAsync(request, null, TestContext.Current.CancellationToken);

			Assert.Equal(OrderStatus.AwaitingPayment, order.Status);
			Assert.Equal(0, umbrella.StockQuantity);
		}

		[Theory]
		[InlineData(DeliveryMethod.Courier, true)]
		[InlineData(DeliveryMethod.EventPickup, false)]
		public void CreateOrderRequest_CashOnDeliveryOnlyForCourierDelivery(DeliveryMethod method, bool valid)
		{
			var request = TestUtils.CreateOrderRequest(new CartLineRequest { ProductId = Guid.NewGuid() });
			request.DeliveryMethod = method;
			request.PaymentMethod = PaymentMethod.CashOnDelivery;
			var results = new List<System.ComponentModel.DataAnnotations.ValidationResult>();

			bool isValid = System.ComponentModel.DataAnnotations.Validator.TryValidateObject(
				request, new System.ComponentModel.DataAnnotations.ValidationContext(request), results, validateAllProperties: true);

			Assert.Equal(valid, isValid);
		}
	}
}
