using BellumGens.Api.Core.Localization;
using BellumGens.Api.Core.Models;
using BellumGens.Api.Core.Providers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace BellumGens.Api.Controllers
{
	[Authorize]
	public class StrategyController : BaseController
	{
		private readonly IStorageService _fileService;
		private readonly INotificationService _notificationService;
		public StrategyController(IStorageService fileService,
									INotificationService notificationService,
									UserManager<ApplicationUser> userManager,
									RoleManager<IdentityRole> roleManager,
									SignInManager<ApplicationUser> signInManager,
									IEmailService sender,
									BellumGensDbContext context,
									ILogger<StrategyController> logger) : base(userManager, roleManager, signInManager, sender, context, logger)
		{
			_fileService = fileService;
			_notificationService = notificationService;
		}

		[Route("Strategies")]
		[AllowAnonymous]
		public async Task<IActionResult> GetStrategies(int page = 0)
		{
			List<CSGOStrategy> strategies = await _dbContext.CSGOStrategies
															.Include(s => s.Comments)
															.Include(s => s.Votes)
															.Include(s => s.User)
															.Where(s => s.Visible == true && (!string.IsNullOrEmpty(s.Url) || !string.IsNullOrEmpty(s.StratImage)))
															.OrderByDescending(s => s.LastUpdated).Skip(page * 25).Take(25).ToListAsync();
			return Ok(strategies.OrderByDescending(s => s.Rating));
		}

		[Route("teamstrats")]
		public async Task<IActionResult> GetTeamStrats(Guid teamId)
		{
			if (!await UserIsTeamMember(teamId))
			{
				return BadRequest(ApiMessages.TeamMemberRequired);
			}
			return Ok(await _dbContext.CSGOStrategies.Include(s => s.Comments).Include(s => s.Votes).Include(s => s.User).Where(s => s.TeamId == teamId).ToListAsync());
		}

		[Route("userstrats")]
		public async Task<IActionResult> GetUserStrats(string userId)
		{
			ApplicationUser user = await GetAuthUser();
			if (user.Id == userId)
			{
				var strategies = await _dbContext.CSGOStrategies.Include(s => s.User).Where(s => s.UserId == userId).OrderByDescending(s => s.LastUpdated).ToListAsync();
				return Ok(strategies);
			}
			return BadRequest(ApiMessages.SignInRequired);
		}

		[Route("Strat")]
		[AllowAnonymous]
		public async Task<IActionResult> GetStrat(string stratId)
		{
			CSGOStrategy strat = await ResolveStrategy(stratId);
			if (strat != null && !strat.Visible && strat.TeamId != null && strat.TeamId != Guid.Empty)
			{
				if (!await UserIsTeamMember(strat.TeamId.Value))
				{
					return BadRequest(ApiMessages.TeamEditorRequired);
				}
			}

			if (strat != null)
			{
				return Ok(strat);
			}
			return BadRequest(ApiMessages.StrategyNotFound);
		}

		[Route("Strategy")]
		[HttpPost]
		public async Task<IActionResult> SubmitStrategy(CSGOStrategy strategy)
		{
			if (strategy.TeamId != null && strategy.TeamId != Guid.Empty)
			{
				if (!await UserIsTeamEditor(strategy.TeamId.Value))
				{
					return BadRequest(ApiMessages.TeamEditorRequired);
				}
			}

			CSGOStrategy entity = null;

			if (strategy.Id != Guid.Empty)
			{
				entity = await UserCanEdit(strategy.Id);
				if (entity == null && await _dbContext.CSGOStrategies.AnyAsync(s => s.Id == strategy.Id))
				{
					return BadRequest(ApiMessages.StrategyCannotEdit);
				}
			}

			if (entity == null)
			{
				ApplicationUser user = await GetAuthUser();
				strategy.UserId = user.Id;
				strategy.UniqueCustomUrl(_dbContext);
				if (strategy.Id == Guid.Empty)
				{
					// Assign the key up front so the uploaded blob name matches the saved entity
					strategy.Id = Guid.NewGuid();
				}
				if (ImageRequiresUpload(strategy.StratImage))
				{
					try
					{
						strategy.StratImage = await _fileService.SaveImage(strategy.StratImage, strategy.Id.ToString());
					}
					catch (NotSupportedException)
					{
						return BadRequest(ApiMessages.ImageTypeNotSupported);
					}
					catch (Exception e)
					{
						_logger.LogError(e, "Uploading the image of strategy {StrategyId} failed.", strategy.Id);
						return BadRequest(ApiMessages.ImageUploadFailed);
					}
				}
				_dbContext.Attach(strategy).State = EntityState.Added;
			}
			else
			{
				if (string.IsNullOrEmpty(entity.UserId))
				{
					ApplicationUser user = await GetAuthUser();
					strategy.UserId = user.Id;
				}
				else
				{
					strategy.UserId = entity.UserId;
				}
				strategy.LastUpdated = DateTimeOffset.Now;
				if (ImageRequiresUpload(strategy.StratImage))
				{
					try
					{
						strategy.StratImage = await _fileService.SaveImage(strategy.StratImage, strategy.Id.ToString());
					}
					catch (NotSupportedException)
					{
						return BadRequest(ApiMessages.ImageTypeNotSupported);
					}
					catch (Exception e)
					{
						_logger.LogError(e, "Uploading the image of strategy {StrategyId} failed.", strategy.Id);
						return BadRequest(ApiMessages.ImageUploadFailed);
					}
				}
				_dbContext.Entry(entity).CurrentValues.SetValues(strategy);
			}

			try
			{
				await _dbContext.SaveChangesAsync();
			}
			catch (DbUpdateException e)
			{
				System.Diagnostics.Trace.TraceError("User Strategy submit error: " + e.Message);
				return BadRequest(ApiMessages.Generic);
			}
			return Ok(strategy);
		}

		[Route("Strat")]
		[HttpDelete]
		public async Task<IActionResult> DeleteStrategy(Guid id)
		{
			CSGOStrategy entity = await UserCanEdit(id);
			if (entity == null)
			{
				return BadRequest(ApiMessages.TeamEditorRequired);
			}

			if (entity.TeamId != null && entity.TeamId != Guid.Empty)
			{
				if (!await UserIsTeamEditor(entity.TeamId.Value))
				{
					return BadRequest(ApiMessages.StrategyDeleteRequiresEditor);
				}
			}

			_dbContext.CSGOStrategies.Remove(entity);

			try
			{
				await _dbContext.SaveChangesAsync();
			}
			catch (DbUpdateException e)
			{
				System.Diagnostics.Trace.TraceError("Delete user strategy error: " + e.Message);
				return BadRequest(ApiMessages.Generic);
			}
			return Ok("Ok");
		}

		[Route("Vote")]
		[HttpPost]
		public async Task<IActionResult> SubmitStrategyVote(VoteModel model)
		{
			ApplicationUser user = await GetAuthUser();

			StrategyVote vote = await _dbContext.StrategyVotes.FindAsync(model.id, user.Id);
			if (vote == null)
			{
				vote = new StrategyVote()
				{
					StratId = model.id,
					UserId = user.Id,
					Vote = model.direction
				};
				_dbContext.StrategyVotes.Add(vote);
			}
			else
			{
				if (vote.Vote == model.direction)
				{
					_dbContext.StrategyVotes.Remove(vote);
					vote = null;
				}
				else
				{
					vote.Vote = model.direction;
				}
			}

			try
			{
				await _dbContext.SaveChangesAsync();
			}
			catch (DbUpdateException e)
			{
				System.Diagnostics.Trace.TraceError("Vote user strategy error: " + e.Message);
				return BadRequest(ApiMessages.Generic);
			}
			return Ok(vote);
		}

		[Route("Comment")]
		[HttpPost]
		public async Task<IActionResult> SubmitStrategyComment(StrategyComment comment)
		{
			ApplicationUser user = await GetAuthUser();
			CSGOStrategy strat = null;

			comment.User = user;

			var entity = await _dbContext.StrategyComments.FindAsync(comment.Id);
			if (entity != null)
			{
				_dbContext.Entry(entity).CurrentValues.SetValues(comment);
			}
			else
			{
				_dbContext.StrategyComments.Add(comment);
				strat = await _dbContext.CSGOStrategies.FindAsync(comment.StratId);
			}

			try
			{
				await _dbContext.SaveChangesAsync();
			}
			catch (DbUpdateException e)
			{
				System.Diagnostics.Trace.TraceError("Comment user strategy error: " + e.Message);
				return BadRequest(ApiMessages.Generic);
			}

			if (strat != null && strat.UserId != user.Id)
			{
				List<BellumGensPushSubscription> subs = await _dbContext.BellumGensPushSubscriptions.Where(s => s.UserId == comment.Strategy.UserId).ToListAsync();
				await _notificationService.SendNotificationAsync(subs, comment);
			}
			return Ok(comment);
		}

		[Route("Comment")]
		[HttpDelete]
		public async Task<IActionResult> DeleteStrategyComment(Guid id)
		{
			ApplicationUser user = await GetAuthUser();

			var comment = await _dbContext.StrategyComments.FindAsync(id);
			if (comment == null || comment.UserId != user.Id)
			{
				return BadRequest(ApiMessages.CommentNotDeleted);
			}

			_dbContext.StrategyComments.Remove(comment);
			try
			{
				await _dbContext.SaveChangesAsync();
			}
			catch (DbUpdateException e)
			{
				System.Diagnostics.Trace.TraceError("Delete user strategy comment error: " + e.Message);
				return BadRequest(ApiMessages.Generic);
			}
			return Ok(comment);
		}


		private async Task<CSGOStrategy> UserCanEdit(Guid id)
		{
			ApplicationUser user = await GetAuthUser();
			CSGOStrategy strat = await _dbContext.CSGOStrategies.Include(s => s.Team).ThenInclude(t => t.Members).FirstOrDefaultAsync(s => s.Id == id);
			if (strat?.TeamId != null)
			{
				if (strat.Team.Members.Any(m => m.UserId == user.Id && (m.IsEditor || m.IsAdmin)))
				{
					return strat;
				}
			}
			else if (strat?.UserId == user.Id)
			{
				return strat;
			}
			return null;
		}

		/// <summary>
		/// An http(s) URL means the image is already stored; anything else non-empty
		/// (a data URI or raw base64 payload) still has to be uploaded.
		/// </summary>
		private static bool ImageRequiresUpload(string image)
		{
			if (string.IsNullOrEmpty(image))
			{
				return false;
			}
			return !(Uri.TryCreate(image, UriKind.Absolute, out Uri uri) &&
						(uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps));
		}

		private async Task<CSGOStrategy> ResolveStrategy(string stratId)
		{
#pragma warning disable CA1806 // Do not ignore method results
			Guid.TryParse(stratId, out Guid id);
#pragma warning restore CA1806 // Do not ignore method results
			// The user is included so the strategy serializes its owner (author)
			return await _dbContext.CSGOStrategies.Include(s => s.Comments).Include(s => s.Votes).Include(s => s.User).FirstOrDefaultAsync(s => s.CustomUrl == stratId || s.Id == id);
		}
	}
}
