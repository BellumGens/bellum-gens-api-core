using BellumGens.Api.Core.Localization;
using BellumGens.Api.Core.Models;
using BellumGens.Api.Core.Providers;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Threading.Tasks;

namespace BellumGens.Api.Controllers
{
	public class PushController : BaseController
	{
		public PushController(UserManager<ApplicationUser> userManager, RoleManager<IdentityRole> roleManager, SignInManager<ApplicationUser> signInManager, IEmailService sender, BellumGensDbContext context, ILogger<PushController> logger)
			: base(userManager, roleManager, signInManager, sender, context, logger)
		{
		}

		/// <summary>
		/// Saves the push subscription of the app, in the language of the app so the notifications are written in it.
		/// The app subscribes on every start, so a known subscription only takes the language, which changes when the
		/// user switches to the app of another language.
		/// </summary>
		[HttpPost]
		[Route("Subscribe")]
		public async Task<IActionResult> Subscribe(BellumGensPushSubscriptionViewModel sub)
		{
			string language = SupportedLanguages.Current;
			BellumGensPushSubscription existing = await _dbContext.BellumGensPushSubscriptions.FindAsync(sub.Keys.P256dh, sub.Keys.Auth);
			if (existing != null)
			{
				if (existing.Language != language)
				{
					existing.Language = language;
					await TrySaveAsync();
				}
				return Ok(existing);
			}

			BellumGensPushSubscription push = new()
			{
				Endpoint = sub.Endpoint,
				ExpirationTime = sub.ExpirationTime,
				UserId = (await GetAuthUser())?.Id,
				P256dh = sub.Keys.P256dh,
				Auth = sub.Keys.Auth,
				Language = language
			};
			_dbContext.BellumGensPushSubscriptions.Add(push);
			await TrySaveAsync();
			return Ok(push);
		}

		// A concurrent request of the same app may have saved the subscription first, which leaves it as that one saved it.
		private async Task TrySaveAsync()
		{
			try
			{
				await _dbContext.SaveChangesAsync();
			}
			catch (DbUpdateException e)
			{
				_logger.LogInformation(e, "The push subscription was saved by another request.");
			}
		}
	}
}
