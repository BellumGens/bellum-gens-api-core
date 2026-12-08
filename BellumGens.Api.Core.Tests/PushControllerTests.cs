using System.Threading.Tasks;
using BellumGens.Api.Controllers;
using BellumGens.Api.Core.Models;
using BellumGens.Api.Core.Providers;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace BellumGens.Api.Core.Tests
{
	public class PushControllerTests
	{
		[Fact]
		public async Task Subscribe_SavesPushSubscription()
		{
			var mockUserManager = TestUtils.CreateMockUserManager();
			var mockRoleManager = TestUtils.CreateMockRoleManager();
			var mockSignInManager = TestUtils.CreateMockSignInManager(mockUserManager);
			var emailService = TestUtils.CreateMockEmailService().Object;
			var mockLogger = TestUtils.CreateMockLogger<PushController>();

			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var userId = "user1";
			var user = new ApplicationUser { Id = userId, UserName = "testuser" };
			dbContext.Users.Add(user);
			dbContext.SaveChanges();

			mockUserManager.Setup(m => m.FindByIdAsync(userId)).ReturnsAsync(user);

			var controller = new PushController(
				mockUserManager.Object, mockRoleManager.Object,
				mockSignInManager.Object, emailService, dbContext, mockLogger.Object);
			TestUtils.SetupControllerContext(controller, TestUtils.CreateAuthenticatedUser(userId));

			var sub = new BellumGensPushSubscriptionViewModel
			{
				Endpoint = "https://push.example.com/test",
				Keys = new BellumGensPushSubscriptionViewModel.SubKeys
				{
					P256dh = "testP256dh",
					Auth = "testAuth"
				}
			};

			var result = await controller.Subscribe(sub);

			var okResult = Assert.IsType<OkObjectResult>(result);
			var savedSub = Assert.IsType<BellumGensPushSubscription>(okResult.Value);
			Assert.Equal("https://push.example.com/test", savedSub.Endpoint);
			Assert.Equal(userId, savedSub.UserId);
			Assert.Equal("testP256dh", savedSub.P256dh);
			Assert.Equal("testAuth", savedSub.Auth);
		}

		private static PushController CreateController(BellumGensDbContext dbContext)
		{
			var mockUserManager = TestUtils.CreateMockUserManager();
			var controller = new PushController(
				mockUserManager.Object, TestUtils.CreateMockRoleManager().Object, TestUtils.CreateMockSignInManager(mockUserManager).Object,
				TestUtils.CreateMockEmailService().Object, dbContext, TestUtils.CreateMockLogger<PushController>().Object);
			TestUtils.SetupControllerContext(controller, TestUtils.CreateUnauthenticatedUser());
			return controller;
		}

		private static BellumGensPushSubscriptionViewModel Subscription() => new()
		{
			Endpoint = "https://push.example.com/test",
			Keys = new BellumGensPushSubscriptionViewModel.SubKeys { P256dh = "testP256dh", Auth = "testAuth" }
		};

		[Fact]
		public async Task Subscribe_SavesTheLanguageOfTheApp()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();

			using (new TestUtils.UICultureScope("fr-FR"))
			{
				await CreateController(dbContext).Subscribe(Subscription());
			}

			Assert.Equal("fr", Assert.Single(dbContext.BellumGensPushSubscriptions).Language);
		}

		[Fact]
		public async Task Subscribe_KnownSubscription_TakesTheNewLanguage()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			dbContext.BellumGensPushSubscriptions.Add(new BellumGensPushSubscription
			{
				Endpoint = "https://push.example.com/test", P256dh = "testP256dh", Auth = "testAuth", UserId = "user1", Language = "en"
			});
			dbContext.SaveChanges();

			IActionResult result;
			using (new TestUtils.UICultureScope("nb-NO"))
			{
				result = await CreateController(dbContext).Subscribe(Subscription());
			}

			Assert.IsType<OkObjectResult>(result);
			var saved = Assert.Single(dbContext.BellumGensPushSubscriptions);
			Assert.Equal("nb", saved.Language);
			Assert.Equal("user1", saved.UserId);
		}
	}
}
