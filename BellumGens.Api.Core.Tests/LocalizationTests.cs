using System.Collections;
using System.Globalization;
using System.Resources;
using System.Text.Json;
using System.Text.RegularExpressions;
using BellumGens.Api.Core.Localization;
using BellumGens.Api.Core.Models;
using BellumGens.Api.Core.Providers;
using Microsoft.AspNetCore.Http;

namespace BellumGens.Api.Core.Tests
{
	public partial class LocalizationTests
	{
		private static readonly ResourceManager _resources = new("BellumGens.Api.Core.Resources.ServerText", typeof(ServerText).Assembly);

		public static TheoryData<string> TranslatedLanguages => new(SupportedLanguages.Codes.Where(c => c != SupportedLanguages.Default));

		private static Dictionary<string, string> Texts(string language)
		{
			CultureInfo culture = language == SupportedLanguages.Default ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo(language);
			ResourceSet? set = _resources.GetResourceSet(culture, createIfNotExists: true, tryParents: false);
			Assert.NotNull(set);
			return set.Cast<DictionaryEntry>().ToDictionary(e => (string)e.Key, e => (string)e.Value!);
		}

		[GeneratedRegex(@"\{\d+\}")]
		private static partial Regex Placeholder();

		[GeneratedRegex(@"</?[a-z]+")]
		private static partial Regex Tag();

		private static string[] Sorted(Regex regex, string text) => regex.Matches(text).Select(m => m.Value).Order().ToArray();

		[Theory]
		[MemberData(nameof(TranslatedLanguages))]
		public void ServerText_TranslatesEveryTextKeepingItsPlaceholdersAndTags(string language)
		{
			Dictionary<string, string> english = Texts(SupportedLanguages.Default);
			Dictionary<string, string> translated = Texts(language);

			Assert.NotEmpty(english);
			Assert.Equal(english.Keys.Order(), translated.Keys.Order());
			foreach ((string key, string text) in english)
			{
				Assert.False(string.IsNullOrWhiteSpace(translated[key]), $"{language}: {key} is empty");
				Assert.True(Sorted(Placeholder(), text).SequenceEqual(Sorted(Placeholder(), translated[key])), $"{language}: {key} changes the placeholders");
				Assert.True(Sorted(Tag(), text).SequenceEqual(Sorted(Tag(), translated[key])), $"{language}: {key} changes the HTML tags");
			}
		}

		[Fact]
		public void ServerText_PicksTheLanguage_AndFallsBackToEnglish()
		{
			Assert.Equal("Време е за чекин", ServerText.Get("Push_Checkin", "bg"));
			Assert.Equal("Zeit zum Einchecken", ServerText.Get("Push_Checkin", "de-AT"));
			Assert.Equal("Time to check in", ServerText.Get("Push_Checkin", "es"));
			Assert.Equal("Time to check in", ServerText.Get("Push_Checkin", null!));
		}

		[Fact]
		public void ServerText_Format_EncodesValuesAsHtml()
		{
			string html = ServerText.Format("Shop_Greeting", "en", "<script>alert('x')</script>");

			Assert.Equal("Hello &lt;script&gt;alert(&#39;x&#39;)&lt;/script&gt;,", html);
			Assert.Equal("Order <1> has shipped", ServerText.FormatPlain("Shop_SubjectShipped", "en", "<1>"));
		}

		[Theory]
		[InlineData("de", "de")]
		[InlineData("de-AT", "de")]
		[InlineData("nb_NO", "nb")]
		[InlineData("NO", "nb")]
		[InlineData("nn", "nb")]
		[InlineData(" BG ", "bg")]
		[InlineData("es", "en")]
		[InlineData("", "en")]
		[InlineData(null, "en")]
		public void SupportedLanguages_Normalize(string? tag, string expected)
		{
			Assert.Equal(expected, SupportedLanguages.Normalize(tag!));
		}

		[Fact]
		public void SupportedLanguages_Current_IsTheUiCultureOfTheRequest()
		{
			using (new TestUtils.UICultureScope("pl-PL"))
			{
				Assert.Equal("pl", SupportedLanguages.Current);
			}
		}

		[Fact]
		public void ApiProblemDetails_SerializesTheCodeParamsAndEnglishDetail()
		{
			ApiProblemDetails problem = new(ApiMessages.LowStock(3), StatusCodes.Status409Conflict)
			{
				Errors = new[] { ApiMessages.LineProblem(ApiMessages.SoldOut, "Jersey") }
			};

			using JsonDocument json = JsonDocument.Parse(JsonSerializer.Serialize(problem, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
			JsonElement root = json.RootElement;

			Assert.Equal(409, root.GetProperty("status").GetInt32());
			Assert.Equal("shop.lowStock", root.GetProperty("code").GetString());
			Assert.Equal(3, root.GetProperty("params").GetProperty("stock").GetInt32());
			Assert.Equal("Only 3 left in stock.", root.GetProperty("detail").GetString());
			JsonElement error = Assert.Single(root.GetProperty("errors").EnumerateArray());
			Assert.Equal("shop.soldOut", error.GetProperty("code").GetString());
			Assert.Equal("Jersey", error.GetProperty("params").GetProperty("product").GetString());
			Assert.Equal("Jersey: Sold out.", error.GetProperty("message").GetString());
		}

		[Fact]
		public void ApiMessage_LeavesOutEmptyParams()
		{
			using JsonDocument json = JsonDocument.Parse(JsonSerializer.Serialize(ApiMessages.Subscribed, new JsonSerializerOptions(JsonSerializerDefaults.Web)));

			Assert.Equal("account.subscribed", json.RootElement.GetProperty("code").GetString());
			Assert.Equal("Subscribed successfully!", json.RootElement.GetProperty("message").GetString());
			Assert.False(json.RootElement.TryGetProperty("params", out _));
		}

		[Fact]
		public void ApiIdentityErrorDescriber_KeepsTheParametersOfTheError()
		{
			ApiMessage message = ApiIdentityErrorDescriber.ToApiMessage(new ApiIdentityErrorDescriber().PasswordTooShort(8));

			Assert.Equal("identity.PasswordTooShort", message.Code);
			Assert.Equal(8, message.Params!["length"]);
			Assert.Contains("8", message.Message);
		}

		[Fact]
		public void ShopEmails_AreWrittenInTheOrderLanguage()
		{
			ShopOrder order = TestUtils.CreateShopOrder(OrderStatus.Shipped);
			order.Items.Add(new OrderItem { ProductName = "Umbrella", Quantity = 1, UnitPrice = 15m, LineTotal = 15m });
			order.TrackingNumber = "TRACK-1";
			ShopOptions options = TestUtils.CreateShopOptions().Value;

			order.Language = "de";
			(string subject, string body) = ShopEmailTemplates.OrderShipped(order, options);

			Assert.Equal($"Bestellung {order.OrderNumber} wurde versendet", subject);
			Assert.Contains("Sendungsnummer: <b>TRACK-1</b>", body);
			Assert.Contains("/de/shop/order/", body);

			order.Language = "es";
			(subject, body) = ShopEmailTemplates.OrderShipped(order, options);

			Assert.Equal($"Order {order.OrderNumber} has shipped", subject);
			Assert.Contains("/en/shop/order/", body);
		}

		[Fact]
		public void PushNotification_IsWrittenInTheSubscriptionLanguage()
		{
			TeamInvite invite = new() { TeamId = Guid.NewGuid(), Team = new CSGOTeam { TeamName = "Bellum Gens" } };

			BellumGensNotificationWrapper wrapper = new(invite, "bg");

			Assert.Equal("Поканен си да се присъединиш към отбора Bellum Gens", wrapper.Notification.Title);
			Assert.Equal("bg", wrapper.Notification.Lang);
			Assert.Equal("Виж отбора", Assert.Single(wrapper.Notification.Actions).Title);
		}
	}
}
